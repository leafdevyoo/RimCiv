using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

internal static class CorridorTravel
{
    internal static float ConstructionWorkerDays(List<PlanetTile> path)
    {
        float work = 0f;
        for (int i = 1; i < path.Count; i++)
        {
            if (!RoadBuilding.AtLeast(path[i - 1], path[i], RoadBuilding.DirtRoad))
                work += RoadBuilding.WorkFor(RoadBuilding.DirtRoad, path[i]);
        }
        return work / RoadBuilding.WorkTicksPerDay;
    }

    internal static float Days(List<PlanetTile> path, bool improved)
    {
        float ticks = 0f;
        for (int i = 1; i < path.Count; i++)
        {
            float multiplier = Find.WorldGrid.GetRoadMovementDifficultyMultiplier(path[i - 1], path[i]);
            if (improved) multiplier = Mathf.Min(multiplier, RoadBuilding.DirtRoad.movementCostMultiplier);
            float difficulty = WorldPathGrid.CalculatedMovementDifficultyAt(path[i], false);
            ticks += Mathf.Clamp(Band.TicksPerTile * difficulty * multiplier, 1f, GenDate.TicksPerDay);
        }
        return ticks / GenDate.TicksPerDay;
    }
}
