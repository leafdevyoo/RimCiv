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

    // Risk rises after real losses; aggressive temperaments take more chances, never a free army.
    internal static float Caution(float warTemperament, float recentRisk)
    {
        return Mathf.Clamp(1.15f / Mathf.Sqrt(Mathf.Max(0.25f, warTemperament)), 1f, 1.6f)
            + 0.5f * Mathf.Clamp01(recentRisk);
    }

    internal static bool CanWin(float attackingPower, Community target, float caution)
    {
        float walls = target.WallBonus;
        float defenders = target.Workers.Sum(p => BandBattle.Power(p) * target.BattlePower(p));
        // The existing off-map resolver applies walls on both sides and a 25% defence advantage.
        // Count known allied relief already at the target, just as Band.DefendingSide does.
        defenders += Find.WorldObjects.AllWorldObjects.OfType<Band>()
            .Where(b => b.mission == BandMission.Aid && b.target == target.parent && b.Tile == target.Tile)
            .SelectMany(b => b.pawns).Sum(p => BandBattle.Power(p) * target.BattlePower(p));
        return attackingPower > 0f && attackingPower >= defenders * walls * walls * 1.25f * caution;
    }

    public static float Priority(Community origin, Community target, WarAim aim)
    {
        float distance = Find.WorldGrid.ApproxDistanceInTiles(origin.Tile, target.Tile);
        float value = aim == WarAim.Conquer ? LandCapacity.BaseCapacity(target.Tile)
            : aim == WarAim.Plunder ? Mathf.Sqrt(Mathf.Max(0f, target.Wealth)) : 1f;
        return value / (1f + distance);
    }
}
