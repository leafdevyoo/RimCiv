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
    Frontier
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

    public static ExpansionGoal GoalOf(Faction faction)
    {
        List<Community> own = CivUtility.Communities.Where(c => c.Faction == faction && c.seeded).ToList();
        if (own.Count == 0)
        {
            return ExpansionGoal.Land;
        }
        if (own.Average(c => c.FoodDays) < LowFoodDays)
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
        ExpansionGoal wanted = GoalOf(parent.Faction);
        goal = wanted;
        PlanetTile best = PlanetTile.Invalid;
        float bestScore = float.MinValue;
        int found = 0;
        PlanetTile root = parent.Tile;
        root.Layer.Filler.FloodFill(root, (PlanetTile x) => !Find.World.Impassable(x), (PlanetTile tile, int travel) =>
        {
            if (travel > MaxTravelTiles)
            {
                return false;
            }
            // A sample is plenty to find a good site, and looking at every tile stalls the game.
            if (travel >= MinTravelTiles && Rand.Chance(SampledShare) && !Find.World.Impassable(tile) && CivUtility.IsGoodSite(tile) && CanLiveUntilHarvest(tile, settlers))
            {
                found++;
                float score = Score(tile, travel, parent.Faction, settlers, wanted) + Rand.Value * 0.3f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = tile;
                }
            }
            return false;
        });
        site = best;
        candidates = found;
        return best.Valid;
    }

    private static float WildFoodPerDay(TileProfile land)
    {
        return land.wildlifeRegrowPerDay * land.nutritionPerBody + land.forageCapPerDay + land.fishPerDay;
    }

    /// <summary>Settlers carry food for a while. They need game enough to live on, or a crop in before it runs out.</summary>
    private static bool CanLiveUntilHarvest(PlanetTile tile, int settlers)
    {
        TileProfile land = TileProfile.Get(tile);
        bool wildFeedsThem = WildFoodPerDay(land) >= settlers * Community.AdultNutritionPerDay;
        bool cropInTime = land.HasCrop && land.cropGrowDays + ClearingDays <= CarriedFoodDays;
        return wildFeedsThem || cropInTime;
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
            if (which(settlement))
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
        return score;
    }
}
