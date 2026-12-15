using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

public enum SettlementRank
{
    Town,
    Regional,
    Capital
}

/// <summary>
/// What a settlement's rank changes. Regional cities sit between a town and a capital: they gather a region that
/// lies beyond the capital's reach, and send its surplus on to the capital.
/// </summary>
public class RankProfile
{
    /// <summary>Highest development level; each level houses 8 more people.</summary>
    public int maxLevel;

    /// <summary>Towns of the faction within this many tiles send it surplus goods, and people when they can spare them.</summary>
    public float pullRange;

    /// <summary>How much bigger than a town its founding generation is, in a new world.</summary>
    public float foundingScale;

    /// <summary>Pack animals it tries to keep, counting those lent to the faction's caravan.</summary>
    public int packAnimals;

    private static readonly RankProfile Town = new RankProfile { maxLevel = 3, pullRange = 0f, foundingScale = 1f, packAnimals = 2 };
    private static readonly RankProfile Regional = new RankProfile { maxLevel = 4, pullRange = 25f, foundingScale = 1.5f, packAnimals = 4 };
    private static readonly RankProfile Capital = new RankProfile { maxLevel = 6, pullRange = 40f, foundingScale = 2f, packAnimals = 6 };

    public static RankProfile For(SettlementRank rank)
    {
        switch (rank)
        {
            case SettlementRank.Capital:
                return Capital;
            case SettlementRank.Regional:
                return Regional;
            default:
                return Town;
        }
    }
}

/// <summary>
/// A capital grows past what its own land feeds because the faction's towns feed it: they send
/// spare food and raw materials with real porters, and people when they have more than they need.
/// Its workshops turn those materials into goods far more efficiently than a village can.
/// </summary>
public partial class Community
{
    private const float TributeIntervalDays = 10f;
    private const float RegionalToCapitalRange = 100f;
    private const float TributeFoodKeptDays = 15f;
    private const float TributeFoodExtraDays = 15f;
    private const float CapitalFullFoodDays = 40f;
    private const int TributePorters = 2;
    private const float MinTributeValue = 60f;
    private const float DriftCooldownDays = 15f;
    private const float DriftChancePerDay = 0.1f;
    private const float CapitalFullShare = 0.9f;
    private const float TownKeepsShare = 0.75f;
    private const int TownKeepsAtLeast = 6;
    private const float WorkshopPeoplePerStep = 25f;
    private const float MaxWorkshopScale = 3f;

    public SettlementRank rank;

    /// <summary>Founded to become a regional city: it already pulls its region's tribute and people while it grows.</summary>
    public bool plannedSeat;

    private float importedToday;
    private float avgImported;
    private int lastTributeTick = -999999;
    private int lastDriftTick = -999999;

    public RankProfile Profile => RankProfile.For(rank);

    public bool IsCapital => rank == SettlementRank.Capital;

    public bool IsRegional => rank == SettlementRank.Regional;

    /// <summary>A capital or a regional city: a place others send tribute and people to.</summary>
    public bool IsSeat => rank != SettlementRank.Town;

    /// <summary>A seat, or a settlement growing into one.</summary>
    public bool Pulls => IsSeat || plannedSeat;

    /// <summary>How far towns send it tribute and people, grown with the planet.</summary>
    public float PullRange => (plannedSeat && !IsSeat ? RankProfile.For(SettlementRank.Regional).pullRange : Profile.pullRange) * WorldScale.Factor;

    private int MaxLevel => Profile.maxLevel;

    /// <summary>People that food sent in from elsewhere keeps fed, on top of what the land gives.</summary>
    private int ImportedCapacity => Mathf.FloorToInt(avgImported / AdultNutritionPerDay);

    public float FoodImportedPerDay => avgImported;

    /// <summary>A crowd shares out the work: specialists, proper tools, nobody doing everything at once.</summary>
    private float WorkshopScale => Mathf.Clamp(1f + Population / WorkshopPeoplePerStep, 1f, MaxWorkshopScale);

    public void NoteImport(float nutrition)
    {
        importedToday += nutrition;
    }

    private void AverageImports()
    {
        avgImported = Mathf.Lerp(avgImported, importedToday, 0.1f);
        importedToday = 0f;
    }

    /// <summary>
    /// Where this place sends its tribute and young people: a town to the nearest capital or regional city in reach,
    /// a regional city to its capital.
    /// </summary>
    private bool ServesSeat(out Community seat)
    {
        seat = null;
        if (IsHamlet || IsCapital)
        {
            return false;
        }
        if (IsRegional)
        {
            seat = Capitals.Of(Faction);
            return seat != null && seat.seeded && Find.WorldGrid.ApproxDistanceInTiles(Tile, seat.Tile) <= RegionalToCapitalRange * WorldScale.Factor;
        }
        Community nearest = null;
        float best = float.MaxValue;
        foreach (Community other in CivUtility.Communities)
        {
            if (other == this || !other.Pulls || !other.seeded || other.Faction != Faction)
            {
                continue;
            }
            float distance = Find.WorldGrid.ApproxDistanceInTiles(Tile, other.Tile);
            if (distance <= other.PullRange && distance < best)
            {
                nearest = other;
                best = distance;
            }
        }
        seat = nearest;
        return seat != null;
    }

    /// <summary>Raw materials, plus the cloth and components a capital's workshops build armour and guns from.</summary>
    private IEnumerable<ThingDef> TributeGoods => stock.items.Keys
        .Where(d => EconomyDefs.IsRaw(d) || d == ThingDefOf.Cloth || d == ThingDefOf.ComponentIndustrial || d == ThingDefOf.ComponentSpacer)
        .ToList();

    /// <summary>Raw materials this place can send away and still build what it is building.</summary>
    private float SpareRaw(ThingDef def)
    {
        float kept = level < MaxLevel ? BuildCost * 0.5f : 0f;
        if (def == WallMaterial)
        {
            kept += WallCellsLeft * MaterialPerWallCell;
        }
        return Mathf.Max(0f, stock.Count(def) - kept);
    }

    private void SendTribute()
    {
        if (!CooledDown(lastTributeTick, TributeIntervalDays) || Laborers.Count() <= TributePorters + 2 || !ServesSeat(out Community capital))
        {
            return;
        }
        float spareFood = SpareFoodFor(capital);
        float rawValue = TributeGoods.Sum(d => SpareRaw(d) * d.BaseMarketValue);
        if (spareFood < AdultNutritionPerDay * 3f && rawValue < MinTributeValue)
        {
            return;
        }
        List<Pawn> porters = TakeAdults(TributePorters);
        if (porters.Count == 0)
        {
            return;
        }
        lastTributeTick = Find.TickManager.TicksGame;
        CivUtility.TributesSent++;
        WorldStats.Add(Faction, WorldStats.TributesSent);
        Band band = Band.Depart(BandMission.Tribute, porters, this, capital.parent, 0f);
        LoadTribute(band, capital, spareFood, band.FreeCapacity);
        DecisionLog.Record(this, "dispatch", "Tribute", band, band.food);
    }

    private float SpareFoodFor(Community capital)
    {
        return capital != null && capital.FoodDays < CapitalFullFoodDays ? Mathf.Max(0f, food - DailyNeed * Mathf.Max(TributeFoodKeptDays, ReserveFoodDays)) : 0f;
    }

    /// <summary>What a passing faction caravan picks up for the capital.</summary>
    public void HandSurplusTo(Band band)
    {
        var capital = Capitals.Of(Faction);
        LoadTribute(band, capital, SpareFoodFor(capital), band.FreeCapacity);
    }

    /// <summary>Food first, then workshop requests and the most valuable remaining raw materials.</summary>
    private void LoadTribute(Band band, Community destination, float spareFood, float capacity)
    {
        ThingDef staple = Land.StapleFood;
        float nutritionEach = staple.GetStatValueAbstract(StatDefOf.Nutrition);
        float massEach = staple.GetStatValueAbstract(StatDefOf.Mass);
        if (spareFood > 0f && nutritionEach > 0f && massEach > 0f)
        {
            float units = Mathf.Min(spareFood * 0.5f / nutritionEach, capacity * 0.5f / massEach);
            if (units >= 1f)
            {
                band.food += TakeFood(units * nutritionEach);
                band.foodDef = staple;
                capacity -= units * massEach;
            }
        }
        LoadWorkshopInputs(band, destination, ref capacity);
        foreach (ThingDef def in TributeGoods.OrderByDescending(d => d.BaseMarketValue / Mathf.Max(d.GetStatValueAbstract(StatDefOf.Mass), 0.01f)))
        {
            if (capacity <= 0f)
            {
                break;
            }
            float mass = Mathf.Max(def.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
            float units = Mathf.Floor(Mathf.Min(SpareRaw(def), capacity / mass));
            if (units >= 1f)
            {
                band.cargo.Add(def, stock.Take(def, units));
                capacity -= units * mass;
            }
        }
    }

    /// <summary>Young people leave a full town for the capital, while it has room. A town never empties itself to feed it.</summary>
    private void DriftToCapital()
    {
        if (IsRegional || !CooledDown(lastDriftTick, DriftCooldownDays) || !ServesSeat(out Community capital) || !Rand.Chance(DriftChancePerDay)
            || capital.Population >= capital.Capacity * CapitalFullShare)
        {
            return;
        }
        int keep = Mathf.Max(TownKeepsAtLeast, Mathf.CeilToInt(Capacity * TownKeepsShare));
        int spare = Population - keep;
        if (spare < 1)
        {
            return;
        }
        List<Pawn> leaving = TakeAdults(Mathf.Min(spare, 2));
        if (leaving.Count == 0)
        {
            return;
        }
        lastDriftTick = Find.TickManager.TicksGame;
        CivUtility.DriftersSent += leaving.Count;
        Band.Depart(BandMission.Migrate, leaving, this, capital.parent, TakeFood(leaving.Count * AdultNutritionPerDay * 5f));
    }

    /// <summary>A capital at the start of the world already has its walls: a palisade all the way round.</summary>
    public void FortifyAsFounded()
    {
        if (policy.walls == WallPlan.None)
        {
            policy.walls = WallPlan.Palisade;
        }
        palisadeCells = Mathf.Max(palisadeCells, WallCellsNeeded);
    }

    private void ExposeRank()
    {
        Scribe_Values.Look(ref rank, "rank");
        Scribe_Values.Look(ref plannedSeat, "plannedSeat");
        Scribe_Values.Look(ref importedToday, "importedToday");
        Scribe_Values.Look(ref avgImported, "avgImported");
        Scribe_Values.Look(ref lastTributeTick, "lastTributeTick", -999999);
        Scribe_Values.Look(ref lastDriftTick, "lastDriftTick", -999999);
    }
}

/// <summary>Every AI faction keeps one capital. When it falls, the faction feels it and moves the seat elsewhere.</summary>
public static class Capitals
{
    public static Community Of(Faction faction)
    {
        foreach (Community community in CivUtility.Communities)
        {
            if (community.IsCapital && community.Faction == faction)
            {
                return community;
            }
        }
        return null;
    }

    /// <summary>The biggest place becomes the capital; in a new world, before anyone lives there, the best land.</summary>
    public static void EnsureAll()
    {
        var world = CivUtility.World;
        foreach (var group in CivUtility.Communities.Where(c => !c.IsHamlet).GroupBy(c => c.Faction).ToList())
        {
            if (group.Any(c => c.IsCapital))
            {
                continue;
            }
            Community chosen = group.OrderByDescending(c => c.Population * 10 + LandCapacity.BaseCapacity(c.Tile)).First();
            chosen.rank = SettlementRank.Capital;
            string id = group.Key.GetUniqueLoadID();
            if (!world.capitalsFounded.Contains(id))
            {
                world.capitalsFounded.Add(id);
                chosen.FortifyAsFounded();
            }
            else
            {
                world.Chronicle("RimCiv.Chronicle.NewCapital".Translate(chosen.parent.Label, group.Key.Name));
            }
        }
        // In a new world the regional cities are named before anyone is born, so they start bigger.
        foreach (var group in CivUtility.Communities.Where(c => !c.IsHamlet).GroupBy(c => c.Faction).ToList())
        {
            if (group.Any(c => !c.seeded))
            {
                Regionals.Ensure(group.ToList());
            }
        }
    }

    public static void Daily()
    {
        EnsureAll();
        foreach (var group in CivUtility.Communities.Where(c => !c.IsHamlet).GroupBy(c => c.Faction).ToList())
        {
            Regionals.Ensure(group.ToList());
        }
        foreach (Community capital in CivUtility.Communities.Where(c => c.IsCapital).ToList())
        {
            capital.FormCaravanIfNeeded();
        }
    }

    public static void Lost(Community capital)
    {
        var world = CivUtility.World;
        world.Chronicle("RimCiv.Chronicle.CapitalFell".Translate(capital.parent.Label, capital.Faction.Name));
        Faction enemy = world.pressure.EnemiesOf(capital.Faction).FirstOrDefault() ?? capital.Faction;
        // Losing the seat weighs as much as two towns.
        world.pressure.Record(capital.Faction, enemy, 0, true);
        world.pressure.Record(capital.Faction, enemy, 0, true);
    }
}

/// <summary>
/// Regional cities: where a faction's towns lie beyond the capital's reach, the town with the most neighbours becomes
/// the seat of that region, one for about every six towns. A new one is named as the faction grows; a lost one is
/// replaced by the same rule.
/// </summary>
public static class Regionals
{
    /// <summary>
    /// Towns beyond every seat's reach, with none of them fit to lead, are left on their own. The faction asks for a
    /// new settlement on good land among them, to grow into their regional city.
    /// </summary>
    private static void RequestSeat(List<Community> all, Community capital, List<Community> regionals, float reach)
    {
        Faction faction = capital.Faction;
        var requests = CivUtility.World.seatRequests;
        string id = faction.GetUniqueLoadID();
        int now = Find.TickManager.TicksGame;
        if (requests.ContainsKey(id) && CivUtility.World.seatRequestSince.TryGetValue(id, out int since) && now - since > SeatRequestDays * GenDate.TicksPerDay)
        {
            requests.Remove(id);
            CivUtility.World.seatRequestFailed[id] = now;
        }
        if (requests.ContainsKey(id) || all.Any(c => c.plannedSeat) || Find.WorldObjects.AllWorldObjects.OfType<Band>().Any(b => b.Faction == faction && b.foundsSeat)
            || (CivUtility.World.seatRequestFailed.TryGetValue(id, out int failed) && Find.TickManager.TicksGame - failed < SeatRetryDays * GenDate.TicksPerDay))
        {
            return;
        }
        var orphans = all.Where(c => !c.Pulls && !all.Any(seat => seat.Pulls && Find.WorldGrid.ApproxDistanceInTiles(c.Tile, seat.Tile) <= seat.PullRange)).ToList();
        var heart = orphans
            .Select(c => (town: c, near: orphans.Count(o => o != c && Find.WorldGrid.ApproxDistanceInTiles(o.Tile, c.Tile) <= reach)))
            .Where(x => x.near + 1 >= MinOrphans)
            .OrderByDescending(x => x.near)
            .FirstOrDefault();
        if (heart.town != null)
        {
            requests[id] = heart.town.Tile.tileId;
            CivUtility.World.seatRequestSince[id] = now;
        }
    }

    private const int TownsPerRegional = 6;
    private const int MinRegionalLand = 12;
    private const int DemoteBelow = 5;
    private const int PromoteAt = 10;
    private const int MinOrphans = 2;
    private const float SeatRetryDays = 30f;
    private const float SeatRequestDays = 60f;
    private const int MinNeighbours = 2;
    private const float SpacingOfReach = 1.5f;

    public static void Ensure(List<Community> all)
    {
        Community capital = all.FirstOrDefault(c => c.IsCapital);
        if (capital == null)
        {
            return;
        }
        // A regional city that dwindled to a handful of people is a village again; another place takes its role.
        foreach (Community fallen in all.Where(c => c.IsRegional && c.seeded && c.Population < DemoteBelow).ToList())
        {
            fallen.rank = SettlementRank.Town;
            CivUtility.World.Chronicle("RimCiv.Chronicle.RegionalLost".Translate(fallen.parent.Label, fallen.Faction.Name));
        }
        var regionals = all.Where(c => c.IsRegional).ToList();
        int wanted = all.Count / TownsPerRegional;
        float reach = RankProfile.For(SettlementRank.Regional).pullRange * WorldScale.Factor;
        while (regionals.Count < wanted)
        {
            var candidate = all
                .Where(c => !c.IsSeat && LandCapacity.BaseCapacity(c.Tile) >= MinRegionalLand && (!c.seeded || c.Population >= PromoteAt)
                            && Find.WorldGrid.ApproxDistanceInTiles(c.Tile, capital.Tile) > capital.PullRange
                            && regionals.All(r => Find.WorldGrid.ApproxDistanceInTiles(c.Tile, r.Tile) > reach * SpacingOfReach))
                .Select(c => (town: c, neighbours: all.Count(o => o != c && !o.IsSeat && Find.WorldGrid.ApproxDistanceInTiles(o.Tile, c.Tile) <= reach)))
                .Where(x => x.neighbours >= MinNeighbours)
                .OrderByDescending(x => (x.town.plannedSeat ? 1000 : 0) + x.neighbours * 10 + x.town.Population * 2 + LandCapacity.BaseCapacity(x.town.Tile))
                .FirstOrDefault();
            if (candidate.town == null)
            {
                break;
            }
            Promote(candidate.town);
            regionals.Add(candidate.town);
        }
        // A seat founded on purpose takes up its role once it has grown, whatever the count.
        foreach (Community grown in all.Where(c => c.plannedSeat && !c.IsSeat && c.Population >= PromoteAt && LandCapacity.BaseCapacity(c.Tile) >= MinRegionalLand).ToList())
        {
            Promote(grown);
        }
        RequestSeat(all, capital, regionals, reach);
    }

    private static void Promote(Community town)
    {
        town.rank = SettlementRank.Regional;
        town.plannedSeat = false;
        if (town.seeded)
        {
            CivUtility.World.Chronicle("RimCiv.Chronicle.NewRegional".Translate(town.parent.Label, town.Faction.Name));
        }
    }
}
