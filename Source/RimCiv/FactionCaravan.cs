using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// A faction's standing caravan: a few people from the capital who live on the road. They take the
/// capital's weapons and medicine round the towns, pick up what the towns can spare, trade with friendly
/// neighbours, and bring the load home. They are the first to be armed, since everything rides with them.
/// </summary>
public partial class Band
{
    private const int CircuitMaxStops = 6;
    private const float CircuitRange = 40f;
    private const int CaravanRestDays = 3;
    private const float FullShare = 0.85f;
    private const float SettleChance = 0.1f;
    private const float TownEmptyShare = 0.6f;
    private const float MedicinePerPerson = 0.5f;

    private List<WorldObject> stops = new List<WorldObject>();
    private int stopIndex;

    public float CarryCapacity => pawns.Sum(p => MassUtility.Capacity(p)) + livestock.Where(a => !a.Dead && a.RaceProps.packAnimal).Sum(a => MassUtility.Capacity(a));

    public float LoadMass
    {
        get
        {
            float mass = cargo.items.Sum(i => i.Key.GetStatValueAbstract(StatDefOf.Mass) * i.Value);
            if (foodDef != null && food > 0f)
            {
                mass += food / Mathf.Max(foodDef.GetStatValueAbstract(StatDefOf.Nutrition), 0.01f) * foodDef.GetStatValueAbstract(StatDefOf.Mass);
            }
            return mass;
        }
    }

    public float FreeCapacity => Mathf.Max(0f, CarryCapacity - LoadMass);

    public int CircuitStopCount => stops.Count;

    private void ExposeCircuit()
    {
        Scribe_Collections.Look(ref stops, "stops", LookMode.Reference);
        Scribe_Values.Look(ref stopIndex, "stopIndex");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            stops ??= new List<WorldObject>();
            stops.RemoveAll(s => s == null);
        }
    }

    private static bool TradesWith(Faction faction, Faction other)
    {
        return other != null && other != faction && !faction.HostileTo(other) && CivUtility.World.HasTreaty(faction, other, t => t.tradeRoute || t.defensive);
    }

    /// <summary>Places a capital's caravan can serve: the faction's towns and friendly neighbours within reach.</summary>
    public static List<Community> CircuitCandidates(Community capital)
    {
        return CivUtility.Communities
            .Where(c => c != capital && c.seeded && !c.IsHamlet && (c.Faction == capital.Faction || TradesWith(capital.Faction, c.Faction))
                        && Find.WorldGrid.ApproxDistanceInTiles(capital.Tile, c.Tile) <= CircuitRange * WorldScale.Factor)
            .ToList();
    }

    /// <summary>The next round: the faction's towns near the capital and friendly neighbours, each time to the nearest one left.</summary>
    public void PlanCircuit()
    {
        Community capital = Capitals.Of(Faction);
        if (capital == null)
        {
            GoHome();
            return;
        }
        home = capital.parent;
        stops.Clear();
        stopIndex = 0;
        if (Tile != capital.Tile)
        {
            target = home;
            SetDestination(home.Tile);
            return;
        }
        List<Community> candidates = CircuitCandidates(capital);
        var route = new List<Community>();
        PlanetTile at = capital.Tile;
        while (route.Count < CircuitMaxStops && candidates.Count > 0)
        {
            Community next = candidates.MinBy(c => Find.WorldGrid.ApproxDistanceInTiles(at, c.Tile));
            route.Add(next);
            candidates.Remove(next);
            at = next.Tile;
        }
        if (route.Count == 0)
        {
            // Nowhere to go: the crew goes back to ordinary life at the capital.
            capital.AddResidents(pawns);
            capital.livestock.AddRange(livestock);
            cargo.MoveAllTo(capital.stock);
            pawns = new List<Pawn>();
            livestock = new List<Pawn>();
            Destroy();
            return;
        }
        stops.AddRange(route.Select(c => c.parent));
        capital.LoadOutbound(this, route.Where(c => c.Faction == Faction));
        GoToStop();
    }

    private void GoToStop()
    {
        target = stopIndex < stops.Count ? stops[stopIndex] : home;
        SetDestination(target.Tile);
        if (target != home)
        {
            CivUtility.World.traffic.Note(home, target);
        }
    }

    private void SkipStop()
    {
        if (target == home || home == null || !home.Spawned)
        {
            PlanCircuit();
            return;
        }
        stopIndex++;
        GoToStop();
    }

    private void ArriveOnCircuit()
    {
        if (target == home)
        {
            ReturnToCapital();
            return;
        }
        Community stop = target?.GetComponent<Community>();
        if (stop != null && stop.Active && !Faction.HostileTo(stop.Faction))
        {
            CivUtility.CaravanStops++;
            WorldStats.Add(Faction, WorldStats.CaravanStops);
            if (stop.Faction == Faction)
            {
                ServeTown(stop);
            }
            else
            {
                stop.BarterWith(cargo, Faction);
            }
        }
        stopIndex++;
        if (FreeCapacity < CarryCapacity * (1f - FullShare))
        {
            stopIndex = stops.Count;
        }
        GoToStop();
    }

    /// <summary>Leaves what the town lacks, takes what it can spare.</summary>
    private void ServeTown(Community town)
    {
        Arms.Equip(cargo, pawns);
        foreach (var (kind, needed) in Community.Shortages(town, Arms.Best(cargo)))
        {
            float left = needed;
            foreach (ThingDef def in cargo.items.Keys.Where(kind).OrderByDescending(d => d.BaseMarketValue).ToList())
            {
                if (left <= 0f)
                {
                    break;
                }
                float given = cargo.Take(def, Mathf.Min(left, def.IsMedicine ? cargo.Count(def) : Mathf.Floor(cargo.Count(def))));
                town.stock.Add(def, given);
                left -= given;
                CivUtility.CaravanGoodsDelivered += given * def.BaseMarketValue;
                WorldStats.Add(Faction, WorldStats.CaravanGoods, given * def.BaseMarketValue);
            }
        }
        Arms.Equip(town.stock, town.residents);
        town.HandSurplusTo(this);
        // Merchants by trade, but not forbidden to stay where they are needed.
        if (pawns.Count > 3 && town.Population < town.Capacity * TownEmptyShare && Rand.Chance(SettleChance))
        {
            Pawn settler = pawns.RandomElement();
            pawns.Remove(settler);
            town.AddResidents(new[] { settler });
        }
    }

    private void ReturnToCapital()
    {
        Community capital = home?.GetComponent<Community>();
        if (capital == null || !capital.Active)
        {
            PlanCircuit();
            return;
        }
        capital.food += food;
        capital.NoteImport(food);
        food = 0f;
        cargo.MoveAllTo(capital.stock);
        // A capital worn down by war or hunger needs its people home more than it needs a caravan.
        if (!capital.CanSpareCaravan(Community.CaravanDisbandBelow))
        {
            capital.AddResidents(pawns);
            capital.livestock.AddRange(livestock);
            pawns = new List<Pawn>();
            livestock = new List<Pawn>();
            Destroy();
            return;
        }
        // The crew picks first from the armoury: everything the faction trades rides with them.
        Arms.Equip(capital.stock, pawns);
        capital.RefitCaravan(this);
        workTicksLeft = CaravanRestDays * GenDate.TicksPerDay;
    }
}

/// <summary>The capital raises the caravan, keeps its crew and pack animals topped up, and loads it for the road.</summary>
public partial class Community
{
    private const float CaravanCooldownDays = 15f;
    private const int HomeHandsKept = 5;
    private const float OutboundShare = 0.5f;
    private const int SpareWeaponsCarried = 2;

    private const int CaravanFormAt = 15;
    public const int CaravanDisbandBelow = 10;
    private const int PeoplePerCrewMember = 5;

    private int lastCaravanTick = -999999;

    /// <summary>Never more than one in five of the capital's people.</summary>
    private int CaravanCrewWanted => Mathf.Min(Mathf.Clamp(2 + Population / 15, 3, 5), Population / PeoplePerCrewMember);

    public bool CanSpareCaravan(int atLeast) => Population >= atLeast;

    public Band Caravan => Find.WorldObjects.AllWorldObjects.OfType<Band>().FirstOrDefault(b => b.mission == BandMission.Caravan && b.Faction == Faction);

    public void FormCaravanIfNeeded()
    {
        if (!IsCapital || !seeded || !CanSpareCaravan(CaravanFormAt) || !CooledDown(lastCaravanTick, CaravanCooldownDays)
            || Laborers.Count() < CaravanCrewWanted + HomeHandsKept || Caravan != null || Band.CircuitCandidates(this).Count == 0)
        {
            return;
        }
        List<Pawn> crew = TakeAdults(CaravanCrewWanted, fightersOnly: true);
        if (crew.Count < 2)
        {
            AddResidents(crew);
            return;
        }
        lastCaravanTick = Find.TickManager.TicksGame;
        Band band = Band.Depart(BandMission.Caravan, crew, this, parent, 0f);
        Arms.Equip(stock, band.pawns);
        RefitCaravan(band);
        band.PlanCircuit();
    }

    /// <summary>Replaces crew who died or settled, and lends pack animals, keeping a breeding pair at home.</summary>
    public void RefitCaravan(Band band)
    {
        int missing = CaravanCrewWanted - band.pawns.Count;
        if (missing > 0 && CanSpareCaravan(CaravanFormAt) && Laborers.Count() >= missing + HomeHandsKept)
        {
            List<Pawn> recruits = TakeAdults(missing, fightersOnly: true);
            Arms.Equip(stock, recruits);
            band.pawns.AddRange(recruits);
        }
        int packWanted = Profile.packAnimals - band.livestock.Count(a => a.RaceProps.packAnimal);
        foreach (Pawn animal in SparePackAnimals().Take(Mathf.Max(0, packWanted)).ToList())
        {
            livestock.Remove(animal);
            band.livestock.Add(animal);
        }
    }

    private static float InStore(Community town, System.Func<ThingDef, bool> kind) => town.stock.items.Where(i => kind(i.Key)).Sum(i => i.Value);

    /// <summary>
    /// What a town is short of: weapons for the unarmed and for anyone with one far worse than those on offer,
    /// armour for its fighters, medicine at half a dose a head.
    /// </summary>
    public static IEnumerable<(System.Func<ThingDef, bool> kind, float needed)> Shortages(Community town, float weaponOnOffer)
    {
        yield return (Arms.IsArm, Mathf.Max(0f, Arms.Outclassed(town.residents, weaponOnOffer) - InStore(town, Arms.IsArm)));
        yield return (Workshop.IsArmor, Mathf.Max(0f, Arms.Unarmored(town.residents) - InStore(town, Workshop.IsArmor)));
        yield return (d => d.IsMedicine, Mathf.Max(0f, town.Population * 0.5f - InStore(town, d => d.IsMedicine)));
    }

    /// <summary>
    /// What the towns on the route are short of, plus a couple of spare weapons, out of what the capital
    /// doesn't need itself and the caravan can carry.
    /// </summary>
    public void LoadOutbound(Band band, IEnumerable<Community> towns)
    {
        var served = towns.ToList();
        float onOffer = Arms.Best(stock);
        var wants = new List<(System.Func<ThingDef, bool> kind, float wanted, float kept)>();
        for (int i = 0; i < 3; i++)
        {
            float wanted = served.Sum(t => Shortages(t, onOffer).ElementAt(i).needed);
            System.Func<ThingDef, bool> kind = Shortages(this, onOffer).ElementAt(i).kind;
            wants.Add((kind, wanted + (i == 0 ? SpareWeaponsCarried : 0f), i == 2 ? Population * 0.5f : 0f));
        }
        float capacity = band.FreeCapacity;
        foreach (var (kind, wanted, kept) in wants)
        {
            float left = wanted;
            foreach (ThingDef def in stock.items.Keys.Where(kind).OrderByDescending(d => d.BaseMarketValue).ToList())
            {
                float mass = Mathf.Max(def.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
                float spare = kept > 0f ? stock.Count(def) - kept : stock.Count(def) * OutboundShare;
                float units = Mathf.Floor(Mathf.Min(Mathf.Min(left, spare), capacity / mass));
                if (units < 1f)
                {
                    continue;
                }
                band.cargo.Add(def, stock.Take(def, units));
                capacity -= units * mass;
                left -= units;
            }
        }
    }

    private void ExposeCaravan()
    {
        Scribe_Values.Look(ref lastCaravanTick, "lastCaravanTick", -999999);
    }
}
