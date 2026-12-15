using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// Animals are real pawns, caught from the land's own wild herds and bred at the pace their race breeds
/// at in the game. They take work: every head needs tending, taming a wild one takes days of effort,
/// and that labour comes out of the same budget as the fields, the mines and the workshops. Grazers
/// feed themselves in the growing season; in winter they eat from the stores. Extra heads are slaughtered
/// for meat.
/// </summary>
public partial class Community
{
    private const float TendTicksPerAnimal = 300f;
    private const float TameTicksBase = 3000f;
    private const float TameChancePerDay = 0.15f;
    private const float HerdPerLaborer = 0.5f;
    private const float UntendedLossChance = 0.1f;
    private const float RecoveryShareOfGestation = 1f;

    public int PackAnimals => livestock.Count(a => !a.Dead && a.RaceProps.packAnimal);

    private int HerdLimit => Mathf.Max(2, Mathf.FloorToInt(Laborers.Count() * (role == TownRole.Pasture ? PastureHerdPerLaborer : HerdPerLaborer)));

    private static bool Adult(Pawn animal) => animal.ageTracker.CurLifeStage?.reproductive ?? false;

    private static float NutritionPerDay(Pawn animal)
    {
        float stage = animal.ageTracker.CurLifeStage?.hungerRateFactor ?? 1f;
        return AdultNutritionPerDay * animal.RaceProps.baseHungerRate * animal.BodySize * stage;
    }

    private void Herd(TileProfile land, ref float ticks)
    {
        if (IsHamlet)
        {
            return;
        }
        livestock.RemoveAll(a => a == null || a.Dead || a.Destroyed);
        float needed = livestock.Count * TendTicksPerAnimal;
        bool tended = ticks >= needed;
        ticks -= Mathf.Min(ticks, needed);
        FeedHerd(land);
        if (tended)
        {
            Breed();
        }
        else if (livestock.Count > 0 && Rand.Chance(UntendedLossChance))
        {
            // Nobody to watch them: one wanders off.
            Pawn lost = livestock.RandomElement();
            livestock.Remove(lost);
            Find.WorldPawns.PassToWorld(lost, PawnDiscardDecideMode.Discard);
        }
        Tame(land, ref ticks);
        Cull(livestock.Count - HerdLimit);
    }

    private void FeedHerd(TileProfile land)
    {
        bool pasture = land.TemperatureNow > 0f && land.biome.plantDensity > 0.1f;
        float fromStores = livestock.Where(a => !pasture || !a.RaceProps.Eats(FoodTypeFlags.Plant)).Sum(NutritionPerDay);
        if (fromStores <= food)
        {
            food -= fromStores;
            return;
        }
        // Not enough to go round: the herd is thinned before the people go hungry.
        food = 0f;
        Cull(Mathf.Max(1, livestock.Count / 4));
    }

    private void Breed()
    {
        if (livestock.Count >= HerdLimit)
        {
            return;
        }
        foreach (var species in livestock.Where(Adult).GroupBy(a => a.def).ToList())
        {
            if (!species.Any(a => a.gender == Gender.Male))
            {
                continue;
            }
            float days = BreedingDays(species.Key);
            if (days <= 0f)
            {
                continue;
            }
            foreach (Pawn mother in species.Where(a => a.gender == Gender.Female).ToList())
            {
                if (livestock.Count >= HerdLimit || !Rand.Chance(1f / days))
                {
                    continue;
                }
                Pawn young = GenerateAnimal(mother.kindDef, newborn: true, Gender.None);
                if (young != null)
                {
                    livestock.Add(young);
                    CivUtility.AnimalsBorn++;
                    WorldStats.Add(Faction, WorldStats.AnimalsBorn);
                }
            }
        }
    }

    /// <summary>Days between young for one mother: pregnancy or laying, then about as long again to recover.</summary>
    private static float BreedingDays(ThingDef race)
    {
        var eggs = race.GetCompProperties<CompProperties_EggLayer>();
        float cycle = eggs != null ? eggs.eggLayIntervalDays : race.race.gestationPeriodDays;
        return cycle <= 0f ? 0f : cycle * (1f + RecoveryShareOfGestation);
    }

    /// <summary>Catches a pack animal from the land's wild herds, the missing sex first, until there are enough.</summary>
    private void Tame(TileProfile land, ref float ticks)
    {
        bool pasture = role == TownRole.Pasture;
        if ((!pasture && PackAnimals >= Profile.packAnimals) || wildlife < 1f || livestock.Count >= HerdLimit || !Rand.Chance(pasture ? PastureTameChance : TameChancePerDay))
        {
            return;
        }
        // A pasture raises any grazing herd beast for meat and leather; anyone else only wants pack animals.
        var kinds = land.biome.AllWildAnimals.Where(k => (k.RaceProps.packAnimal || (pasture && k.RaceProps.herdAnimal && k.RaceProps.Eats(FoodTypeFlags.Plant)))
                                                          && land.biome.CommonalityOfAnimal(k) > 0f).ToList();
        if (!kinds.TryRandomElementByWeight(k => land.biome.CommonalityOfAnimal(k), out PawnKindDef kind))
        {
            return;
        }
        float wildness = kind.race.GetStatValueAbstract(StatDefOf.Wildness);
        float cost = TameTicksBase / Mathf.Max(0.1f, 1f - wildness);
        if (ticks < cost)
        {
            return;
        }
        var same = livestock.Where(a => a.kindDef == kind).ToList();
        Gender wanted = !same.Any(a => a.gender == Gender.Male) ? Gender.Male : !same.Any(a => a.gender == Gender.Female) ? Gender.Female : Gender.None;
        Pawn animal = GenerateAnimal(kind, newborn: false, wanted);
        if (animal == null)
        {
            return;
        }
        ticks -= cost;
        wildlife -= 1f;
        livestock.Add(animal);
        CivUtility.AnimalsTamed++;
        WorldStats.Add(Faction, WorldStats.AnimalsTamed);
    }

    private Pawn GenerateAnimal(PawnKindDef kind, bool newborn, Gender gender)
    {
        try
        {
            var request = new PawnGenerationRequest(kind, Faction, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true,
                fixedGender: gender == Gender.None ? null : gender, fixedBiologicalAge: newborn ? 0f : null, fixedChronologicalAge: newborn ? 0f : null);
            return PawnGenerator.GeneratePawn(request);
        }
        catch (System.Exception ex)
        {
            Log.WarningOnce($"[RimCiv] Could not raise a {kind.defName}: {ex.Message}", kind.shortHash ^ 0x4E7D);
            return null;
        }
    }

    /// <summary>Slaughters for meat: other animals before pack animals, spare males first, the oldest first.</summary>
    private void Cull(int count)
    {
        for (int i = 0; i < count && livestock.Count > 0; i++)
        {
            Pawn animal = livestock
                .OrderBy(a => a.RaceProps.packAnimal ? 1 : 0)
                .ThenBy(a => a.gender == Gender.Male && livestock.Count(o => o.def == a.def && o.gender == Gender.Male) > 1 ? 0 : 1)
                .ThenByDescending(a => a.ageTracker.AgeBiologicalYearsFloat)
                .First();
            livestock.Remove(animal);
            ThingDef meat = animal.RaceProps.meatDef;
            if (meat != null)
            {
                food += animal.GetStatValue(StatDefOf.MeatAmount) * meat.GetStatValueAbstract(StatDefOf.Nutrition);
            }
            // The hide goes to the workshop: tribal clothes and armour need leather.
            ThingDef leather = animal.RaceProps.leatherDef;
            if (leather != null)
            {
                stock.Add(leather, Mathf.Floor(animal.GetStatValue(StatDefOf.LeatherAmount)));
            }
            Find.WorldPawns.PassToWorld(animal, PawnDiscardDecideMode.Discard);
            CivUtility.AnimalsSlaughtered++;
            WorldStats.Add(Faction, WorldStats.AnimalsSlaughtered);
        }
    }

    /// <summary>Adult pack animals the caravan can take, leaving one of each sex of every kind at home.</summary>
    private IEnumerable<Pawn> SparePackAnimals()
    {
        foreach (var species in livestock.Where(a => a.RaceProps.packAnimal && Adult(a)).GroupBy(a => a.def))
        {
            foreach (var sex in species.GroupBy(a => a.gender))
            {
                foreach (Pawn animal in sex.Skip(1))
                {
                    yield return animal;
                }
            }
        }
    }
}
