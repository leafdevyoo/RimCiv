using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// People and animals taken from the player are held in a real place: they can be seen in the
/// Army tab, bought back, or freed by attacking the settlement.
/// </summary>
public partial class Community
{
    private const float MinRansom = 100f;

    public List<Pawn> captives = new List<Pawn>();
    public List<Pawn> livestock = new List<Pawn>();

    public static int RansomFor(Pawn captive) => Mathf.RoundToInt(Mathf.Max(captive.MarketValue, MinRansom));

    public void TakeCaptive(Pawn pawn)
    {
        captives.Add(pawn);
        Find.LetterStack.ReceiveLetter("RimCiv.Letter.Captive".Translate(pawn.LabelShort),
            "RimCiv.Letter.CaptiveDesc".Translate(pawn.LabelShort, parent.Label, Faction.NameColored, RansomFor(pawn)), LetterDefOf.NegativeEvent, parent);
    }

    // Off-map captives are held outside WorldPawns. Once an animal or pawn is
    // discarded, their social memories can still point at the unsavable object.
    private void UpdateCaptiveMemories()
    {
        foreach (Pawn captive in captives)
        {
            var memories = captive.needs?.mood?.thoughts?.memories;
            if (memories == null) continue;
            for (int i = memories.Memories.Count - 1; i >= 0; i--)
            {
                var memory = memories.Memories[i];
                if (memory is Thought_MemorySocial && memory.otherPawn?.Discarded == true)
                    memories.RemoveMemory(memory);
            }
        }
    }

    /// <summary>Once the ransom has been paid, the captive walks home under escort.</summary>
    public void Ransom(Pawn captive, Map home)
    {
        captives.Remove(captive);
        Release(captive, home);
    }

    private void Release(Pawn captive, Map home)
    {
        captive.guest?.SetGuestStatus(null);
        Band.Depart(BandMission.Freed, new List<Pawn> { captive }, this, home.Parent, 0f);
    }

    /// <summary>Whoever holds this place when it's attacked, the player's people are there to be found.</summary>
    private void FreeOnto(Map map)
    {
        foreach (Pawn captive in captives)
        {
            captive.guest?.SetGuestStatus(null);
            GenSpawn.Spawn(captive, CellFinder.RandomClosewalkCellNear(map.Center, map, 12), map);
        }
        foreach (Pawn animal in livestock)
        {
            GenSpawn.Spawn(animal, CellFinder.RandomClosewalkCellNear(map.Center, map, 12), map);
            animal.SetFaction(Faction.OfPlayer);
        }
        if (captives.Count > 0)
        {
            Find.LetterStack.ReceiveLetter("RimCiv.Letter.CaptivesFound".Translate(), "RimCiv.Letter.CaptivesFoundDesc".Translate(parent.Label, captives.Count), LetterDefOf.PositiveEvent, new LookTargets(captives));
        }
        captives.Clear();
        livestock.Clear();
    }

    /// <summary>The place is gone: captives go to the next settlement of the faction, or are let go.</summary>
    public void HandOverCaptives()
    {
        Community next = CivUtility.Communities.Where(c => c != this && c.Faction == Faction && !c.IsHamlet)
            .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile)).FirstOrDefault();
        Map home = CivUtility.NearestPlayerHome(Tile);
        foreach (Pawn captive in captives)
        {
            if (next != null)
            {
                next.captives.Add(captive);
            }
            else if (home != null)
            {
                Release(captive, home);
            }
            else
            {
                Find.WorldPawns.PassToWorld(captive);
            }
        }
        foreach (Pawn animal in livestock)
        {
            if (next != null)
            {
                next.livestock.Add(animal);
            }
            else
            {
                Find.WorldPawns.PassToWorld(animal);
            }
        }
        captives.Clear();
        livestock.Clear();
    }

    private void ExposeCaptives()
    {
        Scribe_Collections.Look(ref captives, "captives", LookMode.Deep);
        Scribe_Collections.Look(ref livestock, "livestock", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            captives ??= new List<Pawn>();
            livestock ??= new List<Pawn>();
            captives.RemoveAll(p => p == null);
            livestock.RemoveAll(p => p == null);
        }
    }
}
