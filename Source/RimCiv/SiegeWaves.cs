using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace RimCiv;

/// <summary>
/// A big settlement doesn't put everyone on the field at once. At most <see cref="maxOnField"/> people
/// fight at a time, attackers included; the rest of the defenders wait inside and come out in waves as
/// the line thins, the way Mount &amp; Blade does it. Nobody is created: every wave is real residents.
/// </summary>
public static class SiegeWaves
{
    private const int MinWave = 5;

    public static int maxOnField = 40;

    public static bool CanFight(Pawn pawn) => pawn.ageTracker.AgeBiologicalYears >= 13;

    /// <summary>Those who can fight, the ones who will actually swing a weapon first.</summary>
    public static List<Pawn> Reserves(Community community)
    {
        return community.residents.Where(CanFight).OrderBy(p => p.WorkTagIsDisabled(WorkTags.Violent) ? 1 : 0).ToList();
    }

    /// <summary>The first wave fills the field up to the limit, after counting the attackers outside.</summary>
    public static int FirstWaveSize(PlanetTile tile)
    {
        int attackers = Find.WorldObjects.Caravans.Where(c => c.Tile == tile && c.IsPlayerControlled).Sum(c => c.PawnsListForReading.Count(p => p.RaceProps.Humanlike));
        return Mathf.Max(Mathf.Min(MinWave * 2, maxOnField), maxOnField - attackers);
    }

    public static int OnField(Map map, Faction faction)
    {
        return map.mapPawns.SpawnedPawnsInFaction(faction).Count(p => p.RaceProps.Humanlike && !p.Downed);
    }

    public static int PlayerOnField(Map map)
    {
        return map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).Count(p => p.RaceProps.Humanlike && !p.Downed);
    }

    /// <summary>The settlement on this map whose people are fighting the player, if any.</summary>
    public static Community Defending(Map map)
    {
        Community community = map.Parent?.GetComponent<Community>();
        return community != null && community.Active && !community.IsHamlet && community.Faction.HostileTo(Faction.OfPlayer) ? community : null;
    }

    /// <summary>Sends out the next wave, as many as there is room for. Returns how many came out.</summary>
    public static int SendWave(Community community, Map map)
    {
        int room = maxOnField - OnField(map, community.Faction) - PlayerOnField(map);
        List<Pawn> wave = Reserves(community).Take(Mathf.Max(room, MinWave)).ToList();
        if (wave.Count == 0)
        {
            return 0;
        }
        Lord lord = map.lordManager.lords.FirstOrDefault(l => l.faction == community.Faction && l.LordJob is LordJob_DefendBase)
                    ?? LordMaker.MakeNewLord(community.Faction, new LordJob_DefendBase(community.Faction, map.Center, 25000, false), map);
        int sent = 0;
        foreach (Pawn pawn in wave)
        {
            // From inside the settlement if there is room, or through a gate at the edge.
            if (!CellFinder.TryFindRandomCellNear(map.Center, map, 20, c => c.Standable(map) && !c.Fogged(map), out IntVec3 cell)
                && !CellFinder.TryFindRandomCellNear(map.Center, map, 30, c => c.Standable(map), out cell)
                && !CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map), map, CellFinder.EdgeRoadChance_Neutral, out cell))
            {
                continue;
            }
            community.residents.Remove(pawn);
            CivUtility.World.MarkAway(pawn, community.parent);
            GenSpawn.Spawn(pawn, cell, map);
            lord.AddPawn(pawn);
            sent++;
        }
        if (sent > 0)
        {
            Messages.Message("RimCiv.Siege.Wave".Translate(sent, community.parent.Label, Reserves(community).Count), new TargetInfo(map.Center, map), MessageTypeDefOf.ThreatSmall);
        }
        return sent;
    }
}

/// <summary>Watches a battle at a settlement and sends the next wave once the defenders on the field are down to half.</summary>
public class MapComponent_SiegeWaves : MapComponent
{
    private const int CheckTicks = 250;
    private const int WaveGapTicks = 1250;

    private int lastWaveTick = -999999;

    public MapComponent_SiegeWaves(Map map) : base(map)
    {
    }

    public override void MapComponentTick()
    {
        int now = Find.TickManager.TicksGame;
        if (now % CheckTicks != 0 || now - lastWaveTick < WaveGapTicks)
        {
            return;
        }
        Community community = SiegeWaves.Defending(map);
        if (community == null || SiegeWaves.PlayerOnField(map) == 0)
        {
            return;
        }
        int slots = SiegeWaves.maxOnField - SiegeWaves.PlayerOnField(map);
        if (SiegeWaves.OnField(map, community.Faction) * 2 > slots)
        {
            return;
        }
        if (SiegeWaves.SendWave(community, map) > 0)
        {
            lastWaveTick = now;
        }
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref lastWaveTick, "lastWaveTick", -999999);
    }
}

/// <summary>Beating the defenders on the field isn't victory while more are still inside.</summary>
[HarmonyPatch(typeof(SettlementDefeatUtility), nameof(SettlementDefeatUtility.CheckDefeated))]
public static class Patch_SiegeNotOver
{
    public static bool Prefix(Settlement factionBase)
    {
        Map map = factionBase.Map;
        Community community = map == null ? null : SiegeWaves.Defending(map);
        if (community == null || !SiegeWaves.Reserves(community).Any() || !SettlementDefeatUtility.IsDefeated(map, factionBase.Faction))
        {
            return true;
        }
        return SiegeWaves.SendWave(community, map) == 0;
    }
}
