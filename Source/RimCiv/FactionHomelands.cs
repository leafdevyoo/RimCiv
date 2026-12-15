using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// When a new world is made, most of a faction's settlements go near the ones it already has, so a
/// faction holds a homeland with borders against its neighbours instead of being scattered across the
/// planet. A few still go wherever the game would have put them: distant outposts, easy to cut off.
/// The first settlement of each faction is placed by the game as usual.
/// </summary>
[HarmonyPatch(typeof(TileFinder), nameof(TileFinder.RandomSettlementTileFor), new[] { typeof(PlanetLayer), typeof(Faction), typeof(bool), typeof(Predicate<PlanetTile>) })]
public static class Patch_FactionHomelands
{
    private const float OutpostChance = 0.25f;
    private const int MinGap = 10;
    private const int MaxGap = 24;
    private const float MinDistanceToAnySettlement = 5f;

    public static int Clustered;
    public static int Scattered;

    public static void Postfix(PlanetLayer layer, Faction faction, bool mustBeAutoChoosable, Predicate<PlanetTile> extraValidator, ref PlanetTile __result)
    {
        World world = Current.CreatingWorld;
        if (!RimCivMod.Settings.factionHomelands || world == null || faction == null || faction.IsPlayer || !__result.Valid)
        {
            return;
        }
        // Ground routes and territory only apply on the surface. Leave Odyssey's
        // space settlements to the game; tile IDs are local to a planet layer.
        if (layer != world.grid.Surface || __result.Layer != layer)
        {
            return;
        }
        // An empire of titles holds outposts across the planet, as in the base game.
        if (!faction.def.royalTitleTags.NullOrEmpty())
        {
            Scattered++;
            return;
        }
        float scale = WorldScale.For(world.info.planetCoverage);
        int minGap = Mathf.RoundToInt(MinGap * scale);
        int maxGap = Mathf.RoundToInt(MaxGap * scale);
        var all = world.worldObjects.Settlements.Where(s => s.Tile.Layer == layer).ToList();
        List<PlanetTile> own = all.Where(s => s.Faction == faction).Select(s => s.Tile).ToList();
        if (own.Count == 0 || Rand.Chance(OutpostChance))
        {
            Scattered++;
            return;
        }
        PlanetTile anchor = own.RandomElement();
        bool Fits(PlanetTile tile)
        {
            BiomeDef biome = world.grid[tile].PrimaryBiome;
            return biome.canBuildBase && (!mustBeAutoChoosable || biome.canAutoChoose) && biome.settlementSelectionWeight > 0f
                   && TileFinder.IsValidTileForNewSettlement(tile, null, false) && (extraValidator == null || extraValidator(tile))
                   && !all.Any(s => world.grid.ApproxDistanceInTiles(tile, s.Tile) < MinDistanceToAnySettlement)
                   && own.All(o => world.grid.ApproxDistanceInTiles(tile, o) >= minGap);
        }
        if (TileFinder.TryFindPassableTileWithTraversalDistance(anchor, minGap, maxGap, out PlanetTile near, Fits, tileFinderMode: TileFinderMode.Random))
        {
            __result = near;
            Clustered++;
        }
        else
        {
            Scattered++;
        }
    }
}
