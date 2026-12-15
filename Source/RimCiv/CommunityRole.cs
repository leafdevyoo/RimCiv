using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

public enum TownRole
{
    Common,
    Granary,
    Pasture,
    Mine,
    Lumber
}

/// <summary>
/// What a town lives for. Granaries farm far beyond their needs, pastures raise herds for meat and leather, mines
/// and lumber camps put nearly everyone on ore or timber and eat what the granaries send. A specialised town that
/// runs low on food goes back to feeding itself until it recovers, so depending on others is a weakness, never a famine.
/// </summary>
public partial class Community
{
    private const float SafetyFoodDays = 10f;
    private const float GranarySowing = 2f;
    private const float SpecialistSowing = 0.4f;
    private const float SpecialistFoodPressure = 0.3f;
    private const float PastureHerdPerLaborer = 1.5f;
    private const float PastureTameChance = 0.3f;
    private const float FeedRange = 30f;
    private const float FeedIntervalDays = 10f;
    private const float FeedTargetDays = 25f;
    private const int FeedPorters = 2;

    public TownRole role;

    private int roleSinceTick = -999999;
    private int lastFeedTick = -999999;
    private WorldObject supplyRouteTarget;
    private int lastRouteTick = -999999;

    public bool IsFeeder => role is TownRole.Granary or TownRole.Pasture;

    public bool IsSpecialist => role is TownRole.Mine or TownRole.Lumber;

    /// <summary>A specialist that still has food relies on deliveries; one that doesn't feeds itself.</summary>
    private bool LivingOnDeliveries => IsSpecialist && FoodDays >= SafetyFoodDays;

    public WorldObject SupplyRouteTarget => supplyRouteTarget;

    public void SetRole(TownRole next)
    {
        if (next != role)
        {
            role = next;
            roleSinceTick = Find.TickManager.TicksGame;
        }
    }

    public float RoleHeldDays => (Find.TickManager.TicksGame - Mathf.Max(roleSinceTick, 0)) / (float)GenDate.TicksPerDay;

    private float RoleSowing => role == TownRole.Granary ? GranarySowing : LivingOnDeliveries ? SpecialistSowing : 1f;

    private float RoleArableShare => role == TownRole.Granary ? 0.06f : 0.03f;

    /// <summary>Shares of the gathering hours for timber, stone and ore.</summary>
    private (float wood, float stone, float ore, float goal) RoleGathering
    {
        get
        {
            switch (role)
            {
                case TownRole.Mine:
                    return (0.15f, 0.15f, 0.9f, 6f);
                case TownRole.Lumber:
                    return (0.9f, 0.1f, 0.1f, 6f);
                case TownRole.Granary:
                case TownRole.Pasture:
                    return (0.3f, 0.3f, 0.3f, 1f);
                default:
                    return (0.5f, 0.5f, 0.5f, 1f);
            }
        }
    }

    /// <summary>
    /// A granary or pasture sends food to the faction's mines and lumber camps nearby, with real porters, and the
    /// porters come back with ore and timber of about the same value.
    /// </summary>
    private void FeedSpecialists()
    {
        if (!IsFeeder || !CooledDown(lastFeedTick, FeedIntervalDays) || Laborers.Count() < FeedPorters + 3)
        {
            return;
        }
        float spare = food - DailyNeed * ReserveFoodDays;
        Community hungry = CivUtility.Communities
            .Where(c => c != this && c.Faction == Faction && c.IsSpecialist && c.FoodDays < FeedTargetDays
                        && Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile) <= FeedRange * WorldScale.Factor && !CivUtility.Communities.Any(o => o.SupplyBound == c))
            .OrderBy(c => c.FoodDays)
            .FirstOrDefault();
        if (hungry == null || spare < hungry.DailyNeed * 5f)
        {
            return;
        }
        List<Pawn> porters = TakeAdults(FeedPorters);
        if (porters.Count == 0)
        {
            return;
        }
        lastFeedTick = Find.TickManager.TicksGame;
        Band band = Band.Depart(BandMission.Supply, porters, this, hungry.parent, 0f);
        ThingDef staple = Land.StapleFood;
        float nutritionEach = Mathf.Max(staple.GetStatValueAbstract(StatDefOf.Nutrition), 0.01f);
        float units = Mathf.Min(spare * 0.6f / nutritionEach, band.FreeCapacity * 0.9f / Mathf.Max(staple.GetStatValueAbstract(StatDefOf.Mass), 0.01f));
        band.food = TakeFood(units * nutritionEach);
        band.foodDef = staple;
        band.tradeGood = staple;
        DecisionLog.Record(this, "dispatch", "Specialist", band, band.food);
        WorldStats.Add(Faction, WorldStats.SupplyFoodSent, band.food);
        CivUtility.SupplyFoodSent += band.food;
    }

    /// <summary>The community a supply band from here is walking to right now, if any.</summary>
    private Community SupplyBound => Find.WorldObjects.AllWorldObjects.OfType<Band>()
        .FirstOrDefault(b => b.mission == BandMission.Supply && b.home == parent)?.target?.GetComponent<Community>();

    /// <summary>What a specialist pays the porters who brought its food: its own ore or timber, by value.</summary>
    public void PayForFood(Band porters, float foodValue)
    {
        float owed = foodValue;
        float capacity = porters.FreeCapacity;
        foreach (ThingDef def in TributeGoods.OrderByDescending(d => d.BaseMarketValue / Mathf.Max(d.GetStatValueAbstract(StatDefOf.Mass), 0.01f)).ToList())
        {
            if (owed <= 0f || capacity <= 0f)
            {
                break;
            }
            float mass = Mathf.Max(def.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
            float units = Mathf.Floor(Mathf.Min(SpareRaw(def), Mathf.Min(owed / Mathf.Max(def.BaseMarketValue, 0.01f), capacity / mass)));
            if (units >= 1f)
            {
                porters.cargo.Add(def, stock.Take(def, units));
                owed -= units * def.BaseMarketValue;
                capacity -= units * mass;
            }
        }
        WorldStats.Add(porters.Faction, WorldStats.SupplyGoodsBack, foodValue - Mathf.Max(owed, 0f));
    }

    /// <summary>The player's standing order to one of their hamlets: send spare food to another place every few days.</summary>
    public void SetSupplyRoute(WorldObject target)
    {
        supplyRouteTarget = target;
        lastRouteTick = -999999;
    }

    private void RunSupplyRoute()
    {
        if (supplyRouteTarget == null)
        {
            return;
        }
        if (!supplyRouteTarget.Spawned)
        {
            supplyRouteTarget = null;
            return;
        }
        float keep = Mathf.Max(policy.reserveFoodDays, ReserveFoodDays);
        float spare = food - DailyNeed * keep;
        if (!CooledDown(lastRouteTick, FeedIntervalDays) || spare < DailyNeed * 3f || Laborers.Count() <= FeedPorters)
        {
            return;
        }
        List<Pawn> porters = TakeAdults(FeedPorters);
        if (porters.Count == 0)
        {
            return;
        }
        lastRouteTick = Find.TickManager.TicksGame;
        CivUtility.RouteSends++;
        BandMission mission = supplyRouteTarget is Hamlet ? BandMission.Supply : BandMission.Convoy;
        Band band = Band.Depart(mission, porters, this, supplyRouteTarget, 0f);
        ThingDef staple = Land.StapleFood;
        float nutritionEach = Mathf.Max(staple.GetStatValueAbstract(StatDefOf.Nutrition), 0.01f);
        float units = Mathf.Min(spare / nutritionEach, band.FreeCapacity * 0.9f / Mathf.Max(staple.GetStatValueAbstract(StatDefOf.Mass), 0.01f));
        band.food = TakeFood(units * nutritionEach);
        band.foodDef = staple;
        if (mission == BandMission.Supply) DecisionLog.Record(this, "dispatch", "Hamlet", band, band.food);
        CivUtility.SupplyFoodSent += band.food;
    }

    private void ExposeRole()
    {
        Scribe_References.Look(ref corridorStart, "corridorStart");
        Scribe_References.Look(ref corridorEnd, "corridorEnd");
        Scribe_Values.Look(ref role, "role");
        Scribe_Values.Look(ref roleSinceTick, "roleSinceTick", -999999);
        Scribe_Values.Look(ref lastFeedTick, "lastFeedTick", -999999);
        Scribe_References.Look(ref supplyRouteTarget, "supplyRouteTarget");
        Scribe_Values.Look(ref lastRouteTick, "lastRouteTick", -999999);
    }
}

/// <summary>
/// Every month each faction looks at its towns. What it lacks comes first: food below the winter stores makes
/// granaries, too little ore for the capital's workshops makes mines, too little timber makes lumber camps. Beyond
/// that, each town takes the role its land is best at. Mines and lumber camps need a granary or pasture within
/// reach to feed them, and a town keeps its role unless a new one is clearly better and it has held it a while.
/// </summary>
public static class FactionRoles
{
    private const int ReviewEveryDays = 30;
    private const float ClearAdvantage = 0.6f;
    private const float SwitchMargin = 1.3f;
    private const float MinDaysInRole = 30f;
    private const float MaxSpecialistShare = 0.5f;
    private const float FeedRange = 30f;
    private const float MaxFeederShare = 0.25f;
    private const float MinOreForMine = 1500f;

    public static void Daily()
    {
        int day = Find.TickManager.TicksGame / GenDate.TicksPerDay;
        foreach (var group in CivUtility.Communities.Where(c => !c.IsHamlet && c.seeded).GroupBy(c => c.Faction).ToList())
        {
            // Spread the reviews: each faction on its own day of the month, and straight away the first time.
            string id = group.Key.GetUniqueLoadID();
            var reviewed = CivUtility.World.rolesReviewed;
            if ((day + group.Key.loadID) % ReviewEveryDays == 0 || !reviewed.Contains(id))
            {
                Review(group.Key, group.ToList());
                if (!reviewed.Contains(id))
                {
                    reviewed.Add(id);
                }
            }
        }
    }

    private static float Herdable(TileProfile land) =>
        land.biome.plantDensity >= 0.3f && land.biome.AllWildAnimals.Any(k => (k.RaceProps.herdAnimal || k.RaceProps.packAnimal) && k.RaceProps.Eats(FoodTypeFlags.Plant) && land.biome.CommonalityOfAnimal(k) > 0f)
            ? land.biome.plantDensity
            : 0f;

    /// <summary>Ore left in the ground by value. Stone doesn't count: a quarry of cheap blocks isn't worth a mine.</summary>
    private static float OreValue(Community town)
    {
        float value = town.Land.ores.Sum(o => Mathf.Max(0f, o.reserve - CivUtility.World.Mined(town.Tile, o.thing)) * o.thing.BaseMarketValue);
        return value >= MinOreForMine ? value : 0f;
    }

    /// <summary>How good each town's land is for each role, as a share of the best in the faction.</summary>
    private static Dictionary<(Community, TownRole), float> Scores(List<Community> towns)
    {
        var raw = new Dictionary<(Community, TownRole), float>();
        foreach (Community town in towns)
        {
            TileProfile land = town.Land;
            raw[(town, TownRole.Granary)] = land.HasCrop ? land.capacity / (float)Mathf.Max(town.Population, 1) : 0f;
            raw[(town, TownRole.Pasture)] = Herdable(land) * land.wildlifeMax;
            raw[(town, TownRole.Mine)] = OreValue(town);
            raw[(town, TownRole.Lumber)] = land.treesMax;
        }
        var scores = new Dictionary<(Community, TownRole), float>();
        foreach (TownRole role in new[] { TownRole.Granary, TownRole.Pasture, TownRole.Mine, TownRole.Lumber })
        {
            float best = towns.Max(t => raw[(t, role)]);
            foreach (Community town in towns)
            {
                scores[(town, role)] = best > 0f ? raw[(town, role)] / best : 0f;
            }
        }
        return scores;
    }

    public static void Review(Faction faction, List<Community> all)
    {
        Community capital = Capitals.Of(faction);
        var towns = all.Where(c => !c.IsSeat).ToList();
        if (towns.Count == 0)
        {
            return;
        }
        // What the faction lacks weighs on the choice.
        // A small surplus in a hamlet cannot offset a capital's missing winter stores.
        bool foodShort = all.Sum(c => c.food) < all.Sum(c => c.DailyNeed * c.ReserveFoodDays);
        float people = Mathf.Max(all.Sum(c => c.Population), 1);
        bool oreShort = all.Sum(c => c.stock.items.Where(i => !TechGoods.IsManufactured(i.Key) && i.Key != ThingDefOf.WoodLog && i.Key != ThingDefOf.Silver).Sum(i => i.Key.BaseMarketValue * i.Value)) < people * 30f;
        bool woodShort = all.Sum(c => c.stock.Count(ThingDefOf.WoodLog)) < people * 20f;
        var weight = new Dictionary<TownRole, float>
        {
            [TownRole.Granary] = foodShort ? 1.6f : 1f,
            [TownRole.Pasture] = foodShort ? 1.3f : 1f,
            [TownRole.Mine] = oreShort ? 1.5f : 1f,
            [TownRole.Lumber] = woodShort ? 1.5f : 1f
        };
        var scores = Scores(towns);
        int maxSpecialists = Mathf.CeilToInt(towns.Count * MaxSpecialistShare);
        int maxFeeders = Mathf.Max(1, Mathf.CeilToInt(towns.Count * MaxFeederShare));
        var feeders = new List<Community>();
        var plan = new Dictionary<Community, TownRole>();
        // Feeders first, so the mines and camps can check they will be fed.
        foreach (Community town in towns.OrderByDescending(t => Mathf.Max(scores[(t, TownRole.Granary)] * weight[TownRole.Granary], scores[(t, TownRole.Pasture)] * weight[TownRole.Pasture])))
        {
            TownRole best = Best(town, scores, weight, new[] { TownRole.Granary, TownRole.Pasture, TownRole.Mine, TownRole.Lumber });
            // Only the best farmland feeds others; the rest farm for themselves, or work ore and timber if they can.
            if (best is TownRole.Granary or TownRole.Pasture && feeders.Count >= maxFeeders)
            {
                best = Best(town, scores, weight, new[] { TownRole.Mine, TownRole.Lumber });
            }
            plan[town] = best;
            if (best is TownRole.Granary or TownRole.Pasture)
            {
                feeders.Add(town);
            }
        }
        int specialists = 0;
        foreach (Community town in towns.OrderByDescending(t => Mathf.Max(scores[(t, TownRole.Mine)], scores[(t, TownRole.Lumber)])))
        {
            TownRole wanted = plan[town];
            if (wanted is TownRole.Mine or TownRole.Lumber)
            {
                bool fed = feeders.Any(f => Find.WorldGrid.ApproxDistanceInTiles(f.Tile, town.Tile) <= FeedRange * WorldScale.Factor);
                if (!fed || specialists >= maxSpecialists)
                {
                    wanted = TownRole.Common;
                }
                else
                {
                    specialists++;
                }
            }
            // Changing costs fields, herds and work: only for a clearly better role, after a while in the old one.
            if (wanted != town.role && town.role != TownRole.Common && town.RoleHeldDays < MinDaysInRole)
            {
                continue;
            }
            float now = town.role == TownRole.Common ? 0f : scores[(town, town.role)] * weight[town.role];
            float next = wanted == TownRole.Common ? 0f : scores[(town, wanted)] * weight[wanted];
            if (wanted == TownRole.Common || next >= now * SwitchMargin || town.role == TownRole.Common)
            {
                town.SetRole(wanted);
            }
        }
        capital?.SetRole(TownRole.Common);
        foreach (Community seat in all.Where(c => c.IsRegional))
        {
            seat.SetRole(TownRole.Common);
        }
    }

    private static TownRole Best(Community town, Dictionary<(Community, TownRole), float> scores, Dictionary<TownRole, float> weight, TownRole[] roles)
    {
        TownRole best = TownRole.Common;
        float bestScore = ClearAdvantage;
        foreach (TownRole role in roles)
        {
            float score = scores[(town, role)] * weight[role];
            if (score > bestScore)
            {
                best = role;
                bestScore = score;
            }
        }
        return best;
    }
}
