using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

public enum WallPlan
{
    None,
    Palisade,
    Stone
}

/// <summary>
/// Walls are built a stretch at a time from materials in store. A bigger place has more wall to
/// raise, so growing leaves gaps until the work catches up.
/// </summary>
public partial class Community
{
    private const float MaterialPerWallCell = 5f;
    private const float PalisadeTicksPerCell = 200f;
    private const float StoneTicksPerCell = 1000f;
    private const float PalisadeStrength = 0.25f;
    private const float StoneStrength = 0.6f;
    private const float WallLabourShare = 0.4f;
    private const float CellsLostPerAttacker = 2f;

    private float palisadeCells;
    private float stoneCells;

    public float WallCellsNeeded => 40f + Housing * 4f;

    public float WallBonus => 1f + Mathf.Max(palisadeCells / WallCellsNeeded * PalisadeStrength, stoneCells / WallCellsNeeded * StoneStrength);

    private ThingDef WallMaterial => policy.walls == WallPlan.Palisade ? ThingDefOf.WoodLog : policy.walls == WallPlan.Stone ? Land.stone : null;

    private float WallCellsBuilt => policy.walls == WallPlan.Stone ? stoneCells : palisadeCells;

    private float WallCellsLeft => WallMaterial == null ? 0f : Mathf.Max(0f, WallCellsNeeded - WallCellsBuilt);

    /// <summary>How much of the planned wall stands, for the player to read.</summary>
    public float WallProgress => policy.walls == WallPlan.None ? 0f : Mathf.Clamp01(WallCellsBuilt / WallCellsNeeded);

    public bool CanBuildStoneWall => Land.stone != null;

    private void BuildWalls(ref float ticks, float labourShare = WallLabourShare)
    {
        ThingDef material = WallMaterial;
        if (material == null || ticks <= 0f || WallCellsLeft <= 0f)
        {
            return;
        }
        float ticksPerCell = policy.walls == WallPlan.Stone ? StoneTicksPerCell : PalisadeTicksPerCell;
        float cells = Mathf.Min(WallCellsLeft, Mathf.Min(ticks * labourShare / ticksPerCell, stock.Count(material) / MaterialPerWallCell));
        if (cells <= 0f)
        {
            return;
        }
        stock.Take(material, cells * MaterialPerWallCell);
        ticks -= cells * ticksPerCell;
        if (policy.walls == WallPlan.Stone)
        {
            stoneCells += cells;
        }
        else
        {
            palisadeCells += cells;
        }
    }

    /// <summary>Fighting tears down part of the wall.</summary>
    public void DamageWalls(int attackers)
    {
        palisadeCells = Mathf.Max(0f, palisadeCells - attackers * CellsLostPerAttacker);
        stoneCells = Mathf.Max(0f, stoneCells - attackers * CellsLostPerAttacker);
    }

    private void ChooseAiWalls()
    {
        if (level >= 1 && policy.walls == WallPlan.None)
        {
            policy.walls = WallPlan.Palisade;
        }
        else if (level >= 2 && CanBuildStoneWall && policy.walls == WallPlan.Palisade)
        {
            policy.walls = WallPlan.Stone;
        }
    }

    public void FinishWallsForTest()
    {
        palisadeCells = WallCellsNeeded;
    }

    private void ExposeWalls()
    {
        Scribe_Values.Look(ref palisadeCells, "palisadeCells");
        Scribe_Values.Look(ref stoneCells, "stoneCells");
    }
}
