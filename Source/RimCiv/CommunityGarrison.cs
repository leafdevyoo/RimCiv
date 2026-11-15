using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// Residents set aside as soldiers. They guard instead of working, so every soldier is food the
/// hamlet has to grow with fewer hands, and medicine has to reach them from somewhere: no land makes it.
/// </summary>
public partial class Community
{
    /// <summary>Camp fever and training injuries: one unit of medicine per 20 soldier-days.</summary>
    public const float MedicinePerSoldierDay = 0.05f;
    private const float UntreatedDailyDeathChance = 0.001f;
    private const float SoldierPower = 1.5f;
    private const float WoundSavedChance = 0.4f;
    private const float EvacuationFoodMassShare = 0.5f;

    private HashSet<int> garrison = new HashSet<int>();

    public bool IsSoldier(Pawn pawn) => garrison.Contains(pawn.thingIDNumber);

    public IEnumerable<Pawn> Soldiers => residents.Where(IsSoldier);

    public int SoldierCount => residents.Count(IsSoldier);

    public IEnumerable<Pawn> Laborers => Workers.Where(p => !IsSoldier(p));

    public float MedicineCount => stock.items.Where(i => i.Key.IsMedicine).Sum(i => i.Value);

    public float MedicineDays
    {
        get
        {
            int soldiers = SoldierCount;
            return soldiers > 0 ? MedicineCount / (soldiers * MedicinePerSoldierDay) : 0f;
        }
    }

    public float BattlePower(Pawn pawn) => IsSoldier(pawn) ? SoldierPower : 1f;

    public void SetGarrison(IEnumerable<Pawn> soldiers)
    {
        garrison = new HashSet<int>(soldiers.Select(p => p.thingIDNumber));
    }

    public void Station(IEnumerable<Pawn> soldiers)
    {
        foreach (Pawn pawn in soldiers)
        {
            residents.Add(pawn);
            garrison.Add(pawn.thingIDNumber);
        }
    }

    public List<Pawn> TakeSoldiers()
    {
        List<Pawn> soldiers = Soldiers.Where(IsWorker).ToList();
        foreach (Pawn pawn in soldiers)
        {
            residents.Remove(pawn);
            garrison.Remove(pawn.thingIDNumber);
        }
        return soldiers;
    }

    private void UseGarrisonMedicine()
    {
        garrison.RemoveWhere(id => !residents.Any(p => p.thingIDNumber == id));
        float wanted = garrison.Count * MedicinePerSoldierDay;
        foreach (ThingDef def in MedicineWeakestFirst.ToList())
        {
            wanted -= stock.Take(def, wanted);
        }
    }

    private IEnumerable<ThingDef> MedicineWeakestFirst => stock.items.Keys.Where(d => d.IsMedicine).OrderBy(d => d.GetStatValueAbstract(StatDefOf.MedicalPotency));

    /// <summary>Spends the best medicine on someone struck down. Returns whether it saved them.</summary>
    public bool TryTreatWound()
    {
        ThingDef best = MedicineWeakestFirst.LastOrDefault();
        if (best == null || stock.Take(best, 1f) <= 0f)
        {
            return false;
        }
        return Rand.Chance(WoundSavedChance * best.GetStatValueAbstract(StatDefOf.MedicalPotency));
    }

    /// <summary>Whoever leaves carries real food and medicine, as far as they can lift it. The rest stays behind.</summary>
    public void PackFor(Caravan caravan)
    {
        float capacity = caravan.PawnsListForReading.Sum(p => MassUtility.Capacity(p));
        ThingDef staple = Land.StapleFood;
        float nutrition = staple.GetStatValueAbstract(StatDefOf.Nutrition);
        float mass = Mathf.Max(staple.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
        if (nutrition > 0f)
        {
            int units = Mathf.FloorToInt(Mathf.Min(food / nutrition, capacity * EvacuationFoodMassShare / mass));
            food -= units * nutrition;
            capacity -= units * mass;
            GiveTo(caravan, staple, units);
        }
        foreach (ThingDef def in MedicineWeakestFirst.Reverse().ToList())
        {
            float each = Mathf.Max(def.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
            int units = Mathf.FloorToInt(Mathf.Min(stock.Count(def), capacity / each));
            stock.Take(def, units);
            capacity -= units * each;
            GiveTo(caravan, def, units);
        }
    }

    private static void GiveTo(Caravan caravan, ThingDef def, int count)
    {
        while (count > 0)
        {
            Thing thing = ThingMaker.MakeThing(def);
            thing.stackCount = Mathf.Min(count, def.stackLimit);
            count -= thing.stackCount;
            CaravanInventoryUtility.GiveThing(caravan, thing);
        }
    }

    private void ExposeGarrison()
    {
        Scribe_Collections.Look(ref garrison, "garrison", LookMode.Value);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            garrison ??= new HashSet<int>();
        }
    }
}
