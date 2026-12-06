using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

public enum WarAim { Legacy, Protect, Conquer, Plunder }

public static class FactionStrategy
{
    // A stable seasonal draw shared by the faction's towns, including after loading a save.
    public static WarAim Aim(Faction faction)
    {
        Temperament t = Temperament.Of(faction);
        float protect = t.trade / t.war;
        float conquer = t.expansion;
        float plunder = t.war / t.trade;
        int season = Find.TickManager.TicksGame / (15 * GenDate.TicksPerDay);
        Rand.PushState(Gen.HashCombineInt(faction.loadID, season));
        try
        {
            float draw = Rand.Value * (protect + conquer + plunder);
            if (draw < protect) return WarAim.Protect;
            return draw < protect + conquer ? WarAim.Conquer : WarAim.Plunder;
        }
        finally { Rand.PopState(); }
    }

    public static bool Threatens(Faction enemy, Faction us)
    {
        return Find.WorldObjects.AllWorldObjects.OfType<Band>().Any(b =>
            b.Faction == enemy && (b.mission == BandMission.War || b.mission == BandMission.Raid)
            && b.target?.Faction is Faction victim && (victim == us ||
                CivUtility.World.HasTreaty(us, victim, t => t.defensive)));
    }

    public static float Priority(Community origin, Community target, WarAim aim)
    {
        float distance = Find.WorldGrid.ApproxDistanceInTiles(origin.Tile, target.Tile);
        float value = aim == WarAim.Conquer ? LandCapacity.BaseCapacity(target.Tile)
            : aim == WarAim.Plunder ? Mathf.Sqrt(Mathf.Max(0f, target.Wealth)) : 1f;
        return value / (1f + distance);
    }
}
