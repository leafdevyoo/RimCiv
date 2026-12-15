using System.Linq;
using RimWorld;
using Verse;
using UnityEngine;

namespace RimCiv;

public partial class Community
{
    private const float PeakArrivalChance = 0.018f;
    private float immigrationProsperity;
    private int lastLocalConflict = -1;

    private void ExposeImmigration()
    {
        Scribe_Values.Look(ref immigrationProsperity, "immigrationProsperity");
        Scribe_Values.Look(ref lastLocalConflict, "lastLocalConflict", -1);
    }

    internal static void DailyImmigration()
    {
        var settings = RimCivMod.Settings;
        if (settings.immigrationRate <= 0f) return;

        // Reserve room for internal migrants first. Build the index only once per world day.
        var incoming = Find.WorldObjects.AllWorldObjects.OfType<Band>()
            .Where(b => b.mission == BandMission.Migrate && b.target != null)
            .ToLookup(b => b.target, b => b.pawns.Count);
        foreach (Community town in CivUtility.Communities)
        {
            if (!town.seeded || town.Population == 0 || (town.IsHamlet && !settings.hamletImmigration)) continue;
            town.TryImmigration(incoming[town.parent].Sum(), settings.immigrationRate);
        }
    }

    private void TryImmigration(int incoming, float rate)
    {
        int now = Find.TickManager.TicksGame;
        if (PlayerIsThere || CivUtility.World.recentClashes.Any(c => c.tile.Valid && c.tile.Layer == Tile.Layer
            && Find.WorldGrid.ApproxDistanceInTiles(Tile, c.tile) <= 5f))
            lastLocalConflict = now;

        float peaceDays = lastLocalConflict < 0 ? 30f : (now - lastLocalConflict) / (float)GenDate.TicksPerDay;
        int capacity = Capacity;
        int projected = Population + incoming + 1;
        float days = food / (DailyNeed + (incoming + 1) * AdultNutritionPerDay);
        float reserve = ReserveFoodDays;
        if (peaceDays < 5f || hungryDays > 0 || projected > capacity || days < reserve || wellbeing < 0.45f)
        {
            immigrationProsperity *= 0.65f;
            return;
        }

        WorldStats.Add(Faction, WorldStats.Eligible);
        float quality = 0.30f * Mathf.Clamp01(peaceDays / 30f)
            + 0.25f * Mathf.Clamp01(days / (reserve * 1.5f))
            + 0.20f * wellbeing
            + 0.15f * Mathf.Clamp01(Wealth / projected / 150f)
            + 0.10f * Mathf.Clamp01((capacity - projected + 1) / 4f);
        immigrationProsperity = Mathf.Lerp(immigrationProsperity, quality,
            quality > immigrationProsperity ? 0.06f : 0.25f);

        if (!Rand.Chance(PeakArrivalChance * rate * immigrationProsperity * quality)
            || !CivUtility.World.CanHaveMorePeople) return;

        Pawn adult = PopulationFactory.GenerateImmigrant(Faction);
        if (adult == null) return;
        residents.Add(adult);
        immigrationProsperity *= 0.2f;
        WorldStats.Add(Faction, WorldStats.Immigrants);
        SelfTest.ReportImmigrant(this, adult);
        if (IsHamlet)
            Messages.Message("RimCiv.Immigrant".Translate(adult.LabelShort, parent.Label), parent, MessageTypeDefOf.PositiveEvent);
    }
}
