using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

public enum ExpansionGoal
{
    Land,
    Food,
    Ore,
    Frontier,
    Corridor
}

/// <summary>
/// Where a faction settles next. It looks at what it lacks, then scores every site its settlers
/// could reach by the same land data the settlement will live on.
/// </summary>
public static class ExpansionPlan
{
    private const int MinTravelTiles = 6;
    private const int MaxTravelTiles = 25;
    private const float SampledShare = 0.25f;
    private const float CarriedFoodDays = 20f;
    private const float ClearingDays = 4f;
    private const float LowFoodDays = 15f;
    private const float OreValuePerSettlement = 2000f;
    private const float FrontierDistance = 12f;
    private const float DangerDistance = 8f;
    private const float SupportDistance = 15f;

    internal static float Provisions(int settlers) => settlers * Community.AdultNutritionPerDay * CarriedFoodDays;

    public static ExpansionGoal GoalOf(Faction faction)
    {
        List<Community> own = CivUtility.Communities.Where(c => c.Faction == faction && c.seeded).ToList();
        if (own.Count == 0)
        {
            return ExpansionGoal.Land;
        }
        // Weight reserves by real nutrition needs; an empty little outpost must not count as a capital.
        float need = own.Sum(c => c.DailyNeed);
        if (need > 0f && own.Sum(c => c.food) / need < LowFoodDays)
        {
            return ExpansionGoal.Food;
        }
        if (own.Sum(c => OreValueLeft(c.Tile)) < OreValuePerSettlement * own.Count)
        {
            return ExpansionGoal.Ore;
        }
        int threatened = own.Count(c => NearestSettlement(c.Tile, s => s.Faction != null && s.Faction.HostileTo(faction)) < FrontierDistance);
        return threatened * 2 > own.Count ? ExpansionGoal.Frontier : ExpansionGoal.Land;
    }

    public static bool TryChoose(Community parent, int settlers, out PlanetTile site, out ExpansionGoal goal, out int candidates)
    {
        return TryChoose(parent, settlers, out site, out goal, out candidates, out _);
    }

    public static bool TryChoose(Community parent, int settlers, out PlanetTile site, out ExpansionGoal goal, out int candidates, out WorldObject partner)
    {
        partner = null;
        var shortlist = new List<(PlanetTile tile, float score)>();
        ExpansionGoal wanted = GoalOf(parent.Faction);
        goal = wanted;
        if (!parent.CanFoundWith(settlers))
        {
            site = PlanetTile.Invalid;
            candidates = 0;
            return false;
        }
        PlanetTile best = PlanetTile.Invalid;
        float bestScore = float.MinValue;
        int found = 0;
        PlanetTile root = parent.Tile;
        var queue = new Queue<(PlanetTile tile, int travel)>();
        var visited = new HashSet<PlanetTile> { root };
        var neighbors = new List<PlanetTile>();
        queue.Enqueue((root, 0));
        while (queue.Count > 0)
        {
            var (tile, travel) = queue.Dequeue();
            if (travel >= MinTravelTiles && Rand.Chance(SampledShare) && CivUtility.IsGoodSite(tile) && CanSupportSite(parent, tile, settlers, travel))
            {
                found++;
                float score = Score(tile, travel, parent.Faction, settlers, wanted) + Rand.Value * 0.3f;
                shortlist.Add((tile, score));
                if (score > bestScore)
                {
                    bestScore = score;
                    best = tile;
                }
            }
            if (travel == MaxTravelTiles) continue;
            neighbors.Clear();
            Find.WorldGrid.GetTileNeighbors(tile, neighbors);
            foreach (PlanetTile neighbor in neighbors)
            {
                if (visited.Add(neighbor) && !Find.World.Impassable(neighbor))
                    queue.Enqueue((neighbor, travel + 1));
            }
        }
        if (RimCivMod.Settings.factionRoads && RoadBuilding.DirtRoad != null)
        {
            foreach (Community other in CivUtility.Communities.Where(c => c != parent && c.seeded && c.Faction == parent.Faction
                && !c.IsHamlet && Find.WorldGrid.ApproxDistanceInTiles(root, c.Tile) <= MaxTravelTiles * 2)
                .OrderByDescending(c => c.IsSeat).ThenBy(c => Find.WorldGrid.ApproxDistanceInTiles(root, c.Tile)).Take(2))
            {
                var direct = RoadBuilding.Route(root, other.Tile);
                if (direct == null) continue;
                float current = CorridorTravel.Days(direct, false);
                int trips = CivUtility.World.traffic.RoutesFrom(parent.parent)
                    .Where(r => r.other == other.parent).Sum(r => r.trips);
                foreach (var choice in shortlist
                    .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(root, c.tile) + Find.WorldGrid.ApproxDistanceInTiles(c.tile, other.Tile))
                    .ThenByDescending(c => c.score).Take(4))
                {
                    var first = RoadBuilding.Route(root, choice.tile);
                    var second = RoadBuilding.Route(choice.tile, other.Tile);
                    if (first == null || second == null || first.Take(first.Count - 1).Intersect(second).Any()) continue;
                    float saved = current - CorridorTravel.Days(first, true) - CorridorTravel.Days(second, true);
                    // Forecast two porters per trip over four months, allowing one new supply delivery per month.
                    float savedWorkerDays = saved * 2f * (trips + 1) * 4f;
                    float work = CorridorTravel.ConstructionWorkerDays(first) + CorridorTravel.ConstructionWorkerDays(second);
                    if (savedWorkerDays <= work || saved <= 0f) continue;
                    float value = choice.score + saved * (1f - work / savedWorkerDays);
                    if (value <= bestScore) continue;
                    bestScore = value;
                    best = choice.tile;
                    partner = other.parent;
                    goal = ExpansionGoal.Corridor;
                }
            }
        }
        site = best;
        candidates = found;
        return best.Valid;
    }

    private static float WildFoodPerDay(TileProfile land)
    {
        return land.wildlifeRegrowPerDay * land.nutritionPerBody + land.forageCapPerDay + land.fishPerDay;
    }

    /// <summary>Settlers carry food for a while. They need game enough to live on, or a crop in before it runs out.</summary>
    internal static bool CanSupport(Community parent, PlanetTile tile, int settlers, int travelTiles = -1)
    {
        return parent.CanFoundWith(settlers) && CanSupportSite(parent, tile, settlers, travelTiles);
    }

    // The BFS checks the source once before examining candidate sites.
    private static bool CanSupportSite(Community parent, PlanetTile tile, int settlers, int travelTiles)
    {
        TileProfile land = TileProfile.Get(tile);
        bool wildFeedsThem = WildFoodPerDay(land) >= settlers * Community.AdultNutritionPerDay;
        // Reuse the BFS distance during the site search; regional seats need a separate distance check.
        if (travelTiles < 0)
        {
            if (!Find.WorldReachability.CanReach(parent.Tile, tile)) return false;
            travelTiles = Find.WorldGrid.TraversalDistanceBetween(parent.Tile, tile);
        }
        if (travelTiles < 0) return false;
        float packedDays = CarriedFoodDays - Band.EstimatedTravelDays(travelTiles);
        if (packedDays <= 0f) return false;
        bool cropInTime = land.HasCrop && land.canSow[land.CurrentTwelfth]
            && land.cropGrowDays + ClearingDays <= packedDays;
        if (LandCapacity.Capacity(tile) >= settlers && (wildFeedsThem || cropInTime))
        {
            return true;
        }
        // Use the same dispatch interval, food share and range as the relief caravans.
        float dailyNeed = settlers * Community.AdultNutritionPerDay;
        float remainingStores = parent.food - Provisions(settlers);
        float remainingNeed = Mathf.Max(Community.AdultNutritionPerDay, parent.DailyNeed - settlers * Community.ChildNutritionPerDay);
        float deficit = Mathf.Max(0f, dailyNeed - WildFoodPerDay(land));
        return parent.Laborers.Count() >= settlers + 6 && packedDays >= 10f
            && remainingStores >= remainingNeed * 30f
            && remainingStores * 0.3f >= deficit * (10f + CivUtility.World.FoodRisk(parent.Faction, tile))
            && Find.WorldGrid.ApproxDistanceInTiles(parent.Tile, tile) < 35f;
    }

    private static float OreValueLeft(PlanetTile tile)
    {
        return TileProfile.Get(tile).ores.Sum(o => Mathf.Max(0f, o.reserve - CivUtility.World.Mined(tile, o.thing)) * o.thing.BaseMarketValue);
    }

    private static float NearestSettlement(PlanetTile tile, System.Func<Settlement, bool> which)
    {
        float nearest = float.MaxValue;
        foreach (Settlement settlement in Find.WorldObjects.Settlements)
        {
            if (settlement.Tile.Layer == tile.Layer && which(settlement))
            {
                nearest = Mathf.Min(nearest, Find.WorldGrid.ApproxDistanceInTiles(tile, settlement.Tile));
            }
        }
        return nearest;
    }

    private static float Score(PlanetTile tile, int travel, Faction faction, int settlers, ExpansionGoal goal)
    {
        TileProfile land = TileProfile.Get(tile);
        float capacity = Mathf.Clamp01(land.capacity / 40f);
        float wild = Mathf.Clamp01(WildFoodPerDay(land) / (settlers * Community.AdultNutritionPerDay));
        float ore = Mathf.Clamp01(OreValueLeft(tile) / 5000f);
        float enemy = NearestSettlement(tile, s => s.Faction != null && s.Faction.HostileTo(faction));
        float friend = NearestSettlement(tile, s => s.Faction == faction);

        float score = capacity * (goal == ExpansionGoal.Land ? 4.5f : 3f);
        score += wild * (goal == ExpansionGoal.Food ? 3f : 1.5f);
        score += capacity * (goal == ExpansionGoal.Food ? 2f : 0f);
        score += ore * (goal == ExpansionGoal.Ore ? 5f : 1f);
        score += friend < SupportDistance ? 1f : 0f;
        score -= travel / (float)MaxTravelTiles * 0.5f;
        if (goal == ExpansionGoal.Frontier)
        {
            // A frontier post wants to stand between the faction and its enemy, not next door to them.
            score += enemy >= DangerDistance && enemy < FrontierDistance * 1.5f ? 2f : 0f;
        }
        if (enemy < DangerDistance)
        {
            score -= 2f;
        }
        return score - CivUtility.World.FoodRisk(faction, tile);
    }
}
