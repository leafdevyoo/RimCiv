using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>Lists the actual people in a community or band; each row opens their info card.</summary>
public class WITab_Residents : WITab
{
    private const float RowHeight = 26f;
    private Vector2 scroll;

    public WITab_Residents()
    {
        size = new Vector2(380f, 460f);
        labelKey = "RimCiv.Tab.Residents";
    }

    private List<Pawn> People
    {
        get
        {
            if (SelObject is Band band)
            {
                return band.pawns;
            }
            return SelObject?.GetComponent<Community>()?.residents;
        }
    }

    public override bool IsVisible => !People.NullOrEmpty();

    protected override void FillTab()
    {
        List<Pawn> people = People;
        if (people == null)
        {
            return;
        }
        Rect outRect = new Rect(0f, 0f, size.x, size.y).ContractedBy(10f);
        var viewRect = new Rect(0f, 0f, outRect.width - 16f, people.Count * RowHeight);
        Widgets.BeginScrollView(outRect, ref scroll, viewRect);
        Text.Font = GameFont.Small;
        for (int i = 0; i < people.Count; i++)
        {
            Pawn pawn = people[i];
            var row = new Rect(0f, i * RowHeight, viewRect.width, RowHeight - 2f);
            if (Mouse.IsOver(row))
            {
                Widgets.DrawHighlight(row);
            }
            string job = pawn.ageTracker.Adult ? pawn.KindLabel : "RimCiv.Tab.Child".Translate().ToString();
            Widgets.Label(row, $"{pawn.Name?.ToStringShort ?? pawn.LabelShort}, {pawn.ageTracker.AgeBiologicalYears} ({job})");
            if (Widgets.ButtonInvisible(row))
            {
                Find.WindowStack.Add(new Dialog_InfoCard(pawn));
            }
        }
        Widgets.EndScrollView();
    }
}

/// <summary>Everyone the player has out in the world at a glance: how long they can hold and who is coming.</summary>
public class MainTabWindow_Army : MainTabWindow
{
    private const float RowHeight = 28f;
    private const float LowFoodDays = 5f;
    private const float LowMedicineDays = 10f;
    private static readonly float[] Columns = { 0f, 300f, 390f, 480f, 590f };

    private Vector2 scroll;

    public override Vector2 RequestedTabSize => new Vector2(860f, 560f);

    private static IEnumerable<Band> Threats => Find.WorldObjects.AllWorldObjects.OfType<Band>()
        .Where(b => b.mission == BandMission.War && b.target is Hamlet && b.target.Faction == Faction.OfPlayer);

    public override void DoWindowContents(Rect inRect)
    {
        List<Band> threats = Threats.OrderBy(b => b.DaysToArrive).ToList();
        List<Community> hamlets = CivUtility.Communities.Where(c => c.IsHamlet && c.Faction == Faction.OfPlayer).ToList();
        List<Caravan> caravans = Find.WorldObjects.Caravans.Where(c => c.IsPlayerControlled).ToList();

        var outRect = new Rect(inRect.x, inRect.y, inRect.width, inRect.height);
        var captives = CivUtility.World.AllCaptives.ToList();
        var viewRect = new Rect(0f, 0f, outRect.width - 16f, (threats.Count + hamlets.Count + caravans.Count + captives.Count + 9) * RowHeight);
        Widgets.BeginScrollView(outRect, ref scroll, viewRect);
        float y = 0f;
        Heading("RimCiv.Army.Threats".Translate(), ref y, viewRect.width);
        if (threats.Count == 0)
        {
            Widgets.Label(new Rect(0f, y, viewRect.width, RowHeight), "RimCiv.Army.NoThreats".Translate());
            y += RowHeight;
        }
        foreach (Band band in threats)
        {
            string line = "RimCiv.Army.ThreatLine".Translate(band.Faction.Name, band.pawns.Count, band.target.Label, band.DaysToArrive.ToString("0"));
            Row(band, new[] { line }, ref y, viewRect.width, ColorLibrary.RedReadable);
        }
        y += RowHeight / 2f;
        Heading("RimCiv.Army.Groups".Translate(), ref y, viewRect.width);
        Cells(new[] { "", "RimCiv.Army.People".Translate().ToString(), "RimCiv.Army.Fighters".Translate().ToString(), "RimCiv.Army.Food".Translate().ToString(), "RimCiv.Army.Medicine".Translate().ToString() }, y);
        y += RowHeight;
        foreach (Community hamlet in hamlets)
        {
            bool low = hamlet.FoodDays < LowFoodDays || (hamlet.SoldierCount > 0 && hamlet.MedicineDays < LowMedicineDays);
            string medicine = hamlet.SoldierCount > 0
                ? "RimCiv.Army.MedicineDays".Translate(hamlet.MedicineCount.ToString("0"), hamlet.MedicineDays.ToString("0")).ToString()
                : hamlet.MedicineCount.ToString("0");
            Row(hamlet.parent, new[] { hamlet.parent.LabelCap, hamlet.Population.ToString(), hamlet.SoldierCount.ToString(), hamlet.FoodDays.ToString("0"), medicine }, ref y, viewRect.width, low ? ColorLibrary.RedReadable : Color.white);
        }
        foreach (Caravan caravan in caravans)
        {
            float foodDays = caravan.DaysWorthOfFood.days;
            int fighters = caravan.PawnsListForReading.Count(p => p.RaceProps.Humanlike && !p.Downed && !p.WorkTagIsDisabled(WorkTags.Violent));
            int medicine = CaravanInventoryUtility.AllInventoryItems(caravan).Where(t => t.def.IsMedicine).Sum(t => t.stackCount);
            string food = foodDays >= 600f ? "∞" : foodDays.ToString("0");
            Row(caravan, new[] { caravan.LabelCap, caravan.PawnsListForReading.Count.ToString(), fighters.ToString(), food, medicine.ToString() }, ref y, viewRect.width, foodDays < LowFoodDays ? ColorLibrary.RedReadable : Color.white);
        }
        y += RowHeight / 2f;
        Heading("RimCiv.Army.Captives".Translate(), ref y, viewRect.width);
        if (captives.Count == 0)
        {
            Widgets.Label(new Rect(0f, y, viewRect.width, RowHeight), "RimCiv.Army.NoCaptives".Translate());
        }
        foreach (var (pawn, holder) in captives)
        {
            string line = "RimCiv.Army.CaptiveLine".Translate(pawn.LabelShort, holder.parent.Label, holder.Faction.Name, Community.RansomFor(pawn));
            Row(holder.parent, new[] { line }, ref y, viewRect.width, Color.white);
        }
        Widgets.EndScrollView();
    }

    private static void Heading(string text, ref float y, float width)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, y, width, 32f), text);
        Text.Font = GameFont.Small;
        y += 34f;
    }

    private static void Row(WorldObject target, string[] cells, ref float y, float width, Color color)
    {
        var row = new Rect(0f, y, width, RowHeight - 2f);
        if (Mouse.IsOver(row))
        {
            Widgets.DrawHighlight(row);
        }
        GUI.color = color;
        if (cells.Length == 1)
        {
            Widgets.Label(row, cells[0]);
        }
        else
        {
            Cells(cells, y);
        }
        GUI.color = Color.white;
        if (Widgets.ButtonInvisible(row))
        {
            Find.MainTabsRoot.EscapeCurrentTab();
            CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(target));
        }
        y += RowHeight;
    }

    private static void Cells(string[] cells, float y)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            float next = i + 1 < Columns.Length ? Columns[i + 1] : Columns[i] + 240f;
            Widgets.Label(new Rect(Columns[i], y, next - Columns[i] - 6f, RowHeight - 2f), cells[i].Truncate(next - Columns[i] - 6f));
        }
    }
}

/// <summary>World census, treaties and the chronicle of what the factions have been doing.</summary>
public class MainTabWindow_Civ : MainTabWindow
{
    private readonly FoodOverview overview = new FoodOverview();
    private bool showFood;
    private Vector2 scrollLeft;
    private Vector2 scrollRight;

    public override Vector2 RequestedTabSize => new Vector2(1000f, 640f);

    public override void DoWindowContents(Rect inRect)
    {
        if (Widgets.ButtonText(new Rect(inRect.x, inRect.y, 210f, 28f),
            (showFood ? "RimCiv.Food.Back" : "RimCiv.Food.Open").Translate()))
        {
            showFood = !showFood;
            overview.Invalidate();
        }
        inRect.yMin += 36f;
        if (showFood)
        {
            overview.Draw(inRect);
            return;
        }
        var left = new Rect(inRect.x, inRect.y, inRect.width * 0.55f - 8f, inRect.height);
        var right = new Rect(left.xMax + 16f, inRect.y, inRect.width - left.width - 16f, inRect.height);
        DrawCensus(left);
        DrawChronicle(right);
    }

    private void DrawCensus(Rect rect)
    {
        var groups = CivUtility.Communities.GroupBy(c => c.Faction).OrderByDescending(g => g.Sum(c => c.Population)).ToList();
        var treaties = CivUtility.World.treaties;

        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, 32f), "RimCiv.Tab.Census".Translate(CivUtility.World.CountedPopulation, RimCivMod.Settings.limitGrowth ? CivUtility.WorldPopulationCap.ToString() : "RimCiv.Unlimited".Translate().ToString()));
        Text.Font = GameFont.Small;

        var outRect = new Rect(rect.x, rect.y + 36f, rect.width, rect.height - 36f);
        var viewRect = new Rect(0f, 0f, outRect.width - 16f, groups.Count * 28f + treaties.Count * 26f + 80f);
        Widgets.BeginScrollView(outRect, ref scrollLeft, viewRect);
        float y = 0f;
        foreach (var group in groups)
        {
            Faction faction = group.Key;
            FactionUIUtility.DrawFactionIconWithTooltip(new Rect(0f, y + 2f, 22f, 22f), faction);
            float foodDays = group.Average(c => c.FoodDays);
            TechLevel era = CivUtility.World.EraOf(faction, out float progress);
            string eraLabel = era < Research.Ceiling ? "RimCiv.Tab.EraProgress".Translate(era.ToStringHuman(), progress.ToStringPercent()).ToString() : era.ToStringHuman();
            string line = "RimCiv.Tab.FactionLine".Translate(faction.Name, group.Sum(c => c.Population), group.Count(), foodDays.ToString("0"), group.Sum(c => c.Wealth).ToString("0"), eraLabel);
            line += "RimCiv.Tab.TemperamentSuffix".Translate(Temperament.Of(faction).Label);
            Community capital = group.FirstOrDefault(c => c.IsCapital);
            if (capital != null)
            {
                line += "RimCiv.Tab.CapitalSuffix".Translate(capital.parent.Label, capital.Population);
            }
            int regionals = group.Count(c => c.IsRegional);
            if (regionals > 0)
            {
                line += "RimCiv.Tab.RegionalSuffix".Translate(regionals);
            }
            var factionRow = new Rect(28f, y, viewRect.width - 28f, 26f);
            Widgets.Label(factionRow, line.Truncate(factionRow.width));
            TooltipHandler.TipRegion(factionRow, line);
            y += 28f;
        }
        y += 14f;
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, y, viewRect.width, 32f), "RimCiv.Tab.Treaties".Translate());
        Text.Font = GameFont.Small;
        y += 36f;
        foreach (Treaty treaty in treaties)
        {
            string remaining = treaty.Permanent ? "RimCiv.Dialog.Permanent".Translate().ToString() : "RimCiv.Dialog.DaysLeft".Translate(treaty.DaysLeft).ToString();
            string line = $"{treaty.def.LabelCap}: {treaty.a.Name} / {treaty.b.Name} ({remaining})";
            Widgets.Label(new Rect(0f, y, viewRect.width, 24f), line.Truncate(viewRect.width));
            y += 26f;
        }
        Widgets.EndScrollView();
    }

    private void DrawChronicle(Rect rect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(rect.x, rect.y, rect.width, 32f), "RimCiv.Tab.Chronicle".Translate());
        Text.Font = GameFont.Small;

        var entries = CivUtility.World.chronicle;
        var outRect = new Rect(rect.x, rect.y + 36f, rect.width, rect.height - 36f);
        float width = outRect.width - 16f;
        float height = entries.Sum(e => Text.CalcHeight(e, width) + 4f);
        Widgets.BeginScrollView(outRect, ref scrollRight, new Rect(0f, 0f, width, height));
        float y = 0f;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            float rowHeight = Text.CalcHeight(entries[i], width);
            Widgets.Label(new Rect(0f, y, width, rowHeight), entries[i]);
            y += rowHeight + 4f;
        }
        Widgets.EndScrollView();
    }
}
