using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

internal enum ReliefResult { Pending, Reserve, Workers, Waiting, NoTarget, OutOfRange, Unreachable, Covered, NoPorters, Sent }

// Session-only observation. Never rerun a decision or consume RNG when drawing the census.
internal readonly struct ReliefDecision
{
    public readonly ReliefResult Result;
    private readonly int tick;
    private readonly float value;
    private readonly string destination;

    public ReliefDecision(ReliefResult result, float value = 0f, string destination = null)
    {
        Result = result;
        tick = Find.TickManager.TicksGame;
        this.value = value;
        this.destination = destination;
    }

    public string Label
    {
        get
        {
            string key = "RimCiv.Food." + Result;
            string text = Result switch
            {
                ReliefResult.Sent => key.Translate(value.ToString("0.#"), destination).ToString(),
                ReliefResult.Reserve => key.Translate(value.ToString("0.#")).ToString(),
                ReliefResult.Workers => key.Translate((int)value).ToString(),
                _ => key.Translate().ToString()
            };
            if (Result == ReliefResult.Pending) return text;
            int hours = (Find.TickManager.TicksGame - tick) / GenDate.TicksPerHour;
            return text + "  ·  " + "RimCiv.Food.Age".Translate(hours);
        }
    }
}

public partial class Community
{
    internal ReliefDecision LastRelief { get; private set; }
}

internal sealed class FoodOverview
{
    private const float Row = 30f;
    private Vector2 scroll;
    private string search = "";
    private bool shortages;
    private int refreshed = -1;
    private List<Community> towns = new List<Community>();
    private readonly Dictionary<Community, float> incoming = new Dictionary<Community, float>();

    public void Invalidate() => refreshed = -1;

    private void Refresh(int now)
    {
        incoming.Clear();
        foreach (Band band in Find.WorldObjects.AllWorldObjects.OfType<Band>())
        {
            if (!Community.IsFoodShipment(band)) continue;
            Community target = band.target.GetComponent<Community>();
            if (target == null) continue;
            incoming.TryGetValue(target, out float amount);
            incoming[target] = amount + band.food;
        }
        towns = CivUtility.Communities.Where(c => c.seeded && (!shortages || c.hungryDays > 0 || c.FoodDays < c.ReserveFoodDays)
                && (search.Length == 0 || (c.parent.Label + " " + c.Faction.Name).IndexOf(search, System.StringComparison.OrdinalIgnoreCase) >= 0))
            .OrderByDescending(c => c.hungryDays).ThenBy(c => c.FoodDays).ToList();
        refreshed = now;
    }

    public void Draw(Rect rect)
    {
        float w = rect.width - 18f;
        string next = Widgets.TextField(new Rect(rect.x, rect.y, w * 0.44f, 28f), search);
        bool filter = shortages;
        Widgets.CheckboxLabeled(new Rect(rect.x + w * 0.47f, rect.y, w * 0.53f, 26f),
            "RimCiv.Food.Shortages".Translate(), ref filter);
        if (next != search || filter != shortages)
        {
            search = next;
            shortages = filter;
            scroll.y = 0f;
            Invalidate();
        }
        int now = Find.TickManager.TicksGame;
        if (refreshed < 0 || now < refreshed || now - refreshed >= GenDate.TicksPerHour) Refresh(now);
        rect.yMin += 34f;
        string hint = "RimCiv.Food.Hint".Translate();
        float height = Text.CalcHeight(hint, w);
        Widgets.Label(new Rect(rect.x, rect.y, w, height), hint);
        rect.yMin += height + 6f;
        void Cells(float x, float y, string town, string days, string hunger, string bound, string decision)
        {
            void Cell(float start, float size, string value)
            {
                var cell = new Rect(x + start * w, y, size * w - 5f, Row);
                Widgets.Label(cell, value.Truncate(cell.width));
                TooltipHandler.TipRegion(cell, value);
            }
            Cell(0f, 0.28f, town);
            Cell(0.28f, 0.16f, days);
            Cell(0.44f, 0.09f, hunger);
            Cell(0.53f, 0.12f, bound);
            Cell(0.65f, 0.35f, decision);
        }
        Cells(rect.x, rect.y, "RimCiv.Food.Town".Translate(), "RimCiv.Food.Days".Translate(),
            "RimCiv.Food.Hunger".Translate(), "RimCiv.Food.Bound".Translate(), "RimCiv.Food.Decision".Translate());
        rect.yMin += Row;
        if (towns.Count == 0)
        {
            Widgets.Label(rect, "RimCiv.Food.Empty".Translate());
            return;
        }
        Widgets.BeginScrollView(rect, ref scroll, new Rect(0f, 0f, w, towns.Count * Row));
        for (int i = Mathf.Max(0, (int)(scroll.y / Row)); i < towns.Count && i * Row < scroll.y + rect.height; i++)
        {
            Community town = towns[i];
            if (!town.Active) continue;
            var row = new Rect(0f, i * Row, w, Row);
            if (i % 2 == 0) Widgets.DrawLightHighlight(row);
            if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);
            incoming.TryGetValue(town, out float food);
            Cells(0f, row.y, town.parent.Label + " · " + town.Faction.Name,
                $"{town.FoodDays:0.0} / {town.ReserveFoodDays:0.0}", town.hungryDays.ToString(),
                food > 0f ? food.ToString("0.#") : "—", town.LastRelief.Label);
            if (Widgets.ButtonInvisible(row))
            {
                Find.MainTabsRoot.EscapeCurrentTab();
                CameraJumper.TryJumpAndSelect(new GlobalTargetInfo(town.parent));
                break;
            }
        }
        Widgets.EndScrollView();
    }
}
