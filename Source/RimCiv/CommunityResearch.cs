using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// How a faction moves up the eras: its capital researches the same tree the player does. The next era costs
/// what its research projects cost, read from the defs (modded research included), with the same surcharge the
/// player pays for technology above their own. Points come from real residents' research speed, at the game's
/// rate per tick of work, and the hours come out of the capital's day like any other job. Regional cities add their
/// own, smaller share.
/// </summary>
public static class Research
{
    /// <summary>A player uses an era long before finishing its tree, and mods add many side projects; half the cost is the era's core.</summary>
    private const float ShareOfTreeNeeded = 0.5f;

    private static readonly Dictionary<TechLevel, float> costs = new Dictionary<TechLevel, float>();

    /// <summary>The highest era research can reach: Industrial, or Spacer if every faction may get there.</summary>
    public static TechLevel Ceiling => RimCivMod.Settings.spacerForAll ? TechLevel.Spacer : TechLevel.Industrial;

    /// <summary>The capital level a faction needs before it can research towards an era: a workshop, then a library.</summary>
    public static int LevelNeeded(TechLevel next)
    {
        switch (next)
        {
            case TechLevel.Industrial:
                return 3;
            case TechLevel.Spacer:
                return 5;
            default:
                return 0;
        }
    }

    /// <summary>Research points to leave an era for the next, or infinity where the climb stops.</summary>
    public static float CostToLeave(TechLevel era)
    {
        if (era >= Ceiling)
        {
            return float.MaxValue;
        }
        if (!costs.TryGetValue(era, out float cost))
        {
            TechLevel next = era + 1;
            cost = DefDatabase<ResearchProjectDef>.AllDefsListForReading
                .Where(p => p.techLevel == next && p.knowledgeCategory == null)
                .Sum(p => p.baseCost * p.CostFactor(era)) * ShareOfTreeNeeded;
            costs[era] = cost > 0f ? cost : float.MaxValue;
            cost = costs[era];
        }
        return cost;
    }
}

public partial class Community
{
    private const float CapitalResearchShare = 0.15f;
    private const float RegionalResearchShare = 0.1f;

    public float ResearchToday;

    private bool Researching
    {
        get
        {
            if (!IsSeat)
            {
                return false;
            }
            TechLevel era = CivUtility.World.TechOf(Faction);
            return era < Research.Ceiling && level >= Research.LevelNeeded(era + 1);
        }
    }

    private int ResearcherCount(int workers) => Mathf.Clamp(Mathf.CeilToInt(workers * (IsCapital ? CapitalResearchShare : RegionalResearchShare)), 1, workers);

    /// <summary>The best minds among the workers spend their day at the bench.</summary>
    private void DoResearch(float ticks, List<Pawn> workers)
    {
        ResearchToday = 0f;
        if (ticks <= 0f || workers.Count == 0)
        {
            return;
        }
        int researchers = ResearcherCount(workers.Count);
        float speed = workers.Select(p => p.GetStatValue(StatDefOf.ResearchSpeed)).OrderByDescending(s => s).Take(researchers).DefaultIfEmpty(0f).Average();
        ResearchToday = ticks * speed * ResearchManager.ResearchPointsPerWorkTick * RimCivMod.Settings.researchSpeed;
        CivUtility.World.AddLearning(Faction, ResearchToday);
    }
}
