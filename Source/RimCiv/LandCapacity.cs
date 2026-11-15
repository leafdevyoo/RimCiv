using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>How many people a tile holds once its neighbours have taken their share.</summary>
public static class LandCapacity
{
    public const float CrowdingRadius = 8f;
    public const float CrowdingShare = 0.25f;

    /// <summary>People this land feeds with nobody else around.</summary>
    public static int BaseCapacity(PlanetTile tile)
    {
        return Mathf.Max(1, Mathf.RoundToInt(TileProfile.Get(tile).capacity * RimCivMod.Settings.capacityScale));
    }

    /// <summary>
    /// The land a settlement can count on while the world's founding generation is still being made: its own land,
    /// less what the neighbours within reach take, counting the ones not yet populated at the size they are about to be.
    /// </summary>
    public static float FoundingRoom(Community self, float shareOfLand)
    {
        float room = BaseCapacity(self.parent.Tile);
        foreach (Community other in CivUtility.Communities)
        {
            if (other != self && Find.WorldGrid.ApproxDistanceInTiles(self.parent.Tile, other.parent.Tile) <= CrowdingRadius)
            {
                float people = other.seeded ? other.Population : BaseCapacity(other.parent.Tile) * shareOfLand;
                room -= people * CrowdingShare;
            }
        }
        return Mathf.Max(1f, room);
    }

    /// <summary>
    /// Capacity after sharing the land with nearby communities. Every neighbour's people
    /// take a share of the same fields and game, so clustering lowers everyone's limit.
    /// </summary>
    public static int Capacity(PlanetTile tile, Community self = null)
    {
        float capacity = BaseCapacity(tile);
        foreach (Community other in CivUtility.Communities)
        {
            if (other != self && Find.WorldGrid.ApproxDistanceInTiles(tile, other.parent.Tile) <= CrowdingRadius)
            {
                capacity -= other.Population * CrowdingShare;
            }
        }
        return Mathf.Max(1, Mathf.RoundToInt(capacity));
    }
}
