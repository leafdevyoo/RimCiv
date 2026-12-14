using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>One side of a battle, and the lists its dead have to leave.</summary>
public class BattleSide
{
    public readonly List<Pawn> fighters;
    public readonly List<List<Pawn>> homes;
    public Func<Pawn, float> powerFactor = _ => 1f;

    /// <summary>Whether someone struck down survives. They stop fighting either way.</summary>
    public Func<bool> savedFromWound = () => false;

    public BattleSide(List<Pawn> fighters, params List<Pawn>[] homes)
    {
        this.fighters = fighters;
        this.homes = homes.Length > 0 ? homes.ToList() : new List<List<Pawn>> { fighters };
    }
}

/// <summary>Resolves a fight no player is watching. Casualties are real deaths of the pawns involved.</summary>
public static class BandBattle
{
    private const int MaxRounds = 6;
    private const float HitChance = 0.14f;
    private const float BreakAtShare = 0.5f;

    /// <param name="attackersWon">Whether the defending side broke first.</param>
    public static void Resolve(BattleSide attackers, BattleSide defenders, out bool attackersWon)
    {
        int startAttackers = attackers.fighters.Count;
        int startDefenders = defenders.fighters.Count;
        for (int round = 0; round < MaxRounds && attackers.fighters.Count > 0 && defenders.fighters.Count > 0; round++)
        {
            float attackerPower = attackers.fighters.Sum(p => Power(p) * attackers.powerFactor(p));
            float defenderPower = defenders.fighters.Sum(p => Power(p) * defenders.powerFactor(p)) * 1.25f;
            Strike(attackerPower, defenders);
            Strike(defenderPower, attackers);
            if (attackers.fighters.Count < startAttackers * BreakAtShare || defenders.fighters.Count < startDefenders * BreakAtShare)
            {
                break;
            }
        }
        float attackerShare = startAttackers > 0 ? (float)attackers.fighters.Count / startAttackers : 0f;
        float defenderShare = startDefenders > 0 ? (float)defenders.fighters.Count / startDefenders : 0f;
        attackersWon = attackers.fighters.Count > 0 && attackerShare >= defenderShare;
    }

    internal static float Power(Pawn pawn)
    {
        int shooting = pawn.skills?.GetSkill(SkillDefOf.Shooting)?.Level ?? 0;
        int melee = pawn.skills?.GetSkill(SkillDefOf.Melee)?.Level ?? 0;
        float armed = pawn.equipment?.Primary != null ? 1f : 0.3f;
        // Armour turns some of the hits that would have dropped them.
        float armor = 1f + 0.5f * Mathf.Clamp01(pawn.GetStatValue(StatDefOf.ArmorRating_Sharp));
        return (0.5f + Mathf.Max(shooting, melee) * 0.1f) * armed * armor * CivUtility.World.TechPower(pawn.Faction);
    }

    private static void Strike(float power, BattleSide side)
    {
        int casualties = 0;
        int attempts = Mathf.CeilToInt(power);
        for (int i = 0; i < attempts; i++)
        {
            if (Rand.Chance(HitChance))
            {
                casualties++;
            }
        }
        for (int i = 0; i < casualties && side.fighters.Count > 0; i++)
        {
            Pawn victim = side.fighters.RandomElement();
            side.fighters.Remove(victim);
            if (side.savedFromWound())
            {
                continue;
            }
            foreach (List<Pawn> home in side.homes)
            {
                home.Remove(victim);
            }
            WorldStats.Add(victim.Faction, WorldStats.BattleDeaths);
            CivUtility.KillOffscreen(victim);
        }
    }
}
