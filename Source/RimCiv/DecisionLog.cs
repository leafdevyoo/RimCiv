using System;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using Verse;

namespace RimCiv;

// Owned by one loaded world. No saved state, no additional random rolls, one write per day or save.
internal sealed class DecisionLog
{
    private const string Header = "session,tick,day,event,result,faction,townId,town,population,workers,food,need,foodDays,reserveDays,hungryDays,needsRelief,bandId,originId,origin,destinationId,destination,nutrition,projectedPeople,capacity,projectedDays,chance";
    private readonly StringBuilder pending = new StringBuilder();
    private readonly string session = Guid.NewGuid().ToString("N").Substring(0, 12);
    private bool failed;

    internal static string Quote(string text) => "\"" + (text ?? "").Replace("\"", "\"\"").Replace("\n", " ").Replace("\r", " ") + "\"";

    internal static float EdibleNutrition(Stockpile stock)
    {
        if (!RimCivMod.Settings.recordStats) return 0f;
        try
        {
            return stock.items.Where(i => i.Key.IsNutritionGivingIngestible && i.Key.ingestible.HumanEdible && !i.Key.IsDrug)
                .Sum(i => i.Value * i.Key.GetStatValueAbstract(StatDefOf.Nutrition));
        }
        catch (Exception ex) { CivUtility.World.Decisions.Fail(ex); return 0f; }
    }

    internal static Snapshot? Capture(Community town)
    {
        if (!RimCivMod.Settings.recordStats || CivUtility.World.Decisions.failed) return null;
        try { return new Snapshot(town); }
        catch (Exception ex) { CivUtility.World.Decisions.Fail(ex); return null; }
    }

    internal readonly struct Snapshot
    {
        private readonly int people, workers, hungry;
        private readonly float food, need, days, reserve;

        public Snapshot(Community town)
        {
            people = town.Population;
            workers = town.Workers.Count();
            hungry = town.hungryDays;
            food = town.food;
            need = town.DailyNeed;
            days = need > 0f ? food / need : 0f;
            reserve = town.ReserveFoodDays;
        }

        public override string ToString() => FormattableString.Invariant(
            $"{people},{workers},{food:0.###},{need:0.###},{days:0.###},{reserve:0.###},{hungry},{(days < Community.ReliefDays ? 1 : 0)}");
    }

    internal static void Record(Community town, string action, string result, Band band = null,
        float? amount = null, Snapshot? before = null, int? projected = null, int? capacity = null,
        float? days = null, float? chance = null)
    {
        if (!RimCivMod.Settings.recordStats) return;
        DecisionLog log = CivUtility.World.Decisions;
        if (log.failed) return;
        try
        {
            int tick = Find.TickManager.TicksGame;
            var origin = band?.home;
            var dest = band?.target;
            string row = FormattableString.Invariant(
                $"{log.session},{tick},{tick / GenDate.TicksPerDay},{action},{Quote(result)},{Quote(town.Faction?.Name)},{town.parent.ID},{Quote(town.parent.Label)},{before ?? new Snapshot(town)},{band?.ID},{origin?.ID},{Quote(origin?.Label)},{dest?.ID},{Quote(dest?.Label)},{amount:0.#####},{projected},{capacity},{days:0.###},{chance:0.########}");
            log.pending.AppendLine(row);
        }
        catch (Exception ex) { log.Fail(ex); }
    }

    internal void Flush()
    {
        if (pending.Length == 0) return;
        try
        {
            if (!RimCivMod.Settings.recordStats) return;
            string folder = Path.GetDirectoryName(WorldStats.FilePath);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "decisions-" + GenText.SanitizeFilename(Find.World.info.seedString ?? "world") + ".csv");
            if (!File.Exists(path)) pending.Insert(0, Header + Environment.NewLine);
            File.AppendAllText(path, pending.ToString());
        }
        catch (Exception ex) { Fail(ex); }
        finally { pending.Clear(); }
    }

    private void Fail(Exception ex)
    {
        pending.Clear();
        failed = true;
        Log.Warning("[RimCiv] Decision log disabled until reload: " + ex.Message);
    }
}
