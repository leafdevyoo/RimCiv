using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>The hamlet's orders: what to focus on and whether anything is sent home.</summary>
public class Dialog_ManageHamlet : Window
{
    private readonly Hamlet hamlet;
    private Vector2 statusScroll, ordersScroll;
    private float statusHeight, ordersHeight;

    private static Listing_Standard BeginColumn(Rect rect, ref Vector2 position, float previousHeight)
    {
        var view = new Rect(0f, 0f, rect.width - 18f, Mathf.Max(rect.height, previousHeight));
        Widgets.BeginScrollView(rect, ref position, view);
        var list = new Listing_Standard();
        list.Begin(new Rect(0f, 0f, view.width, 100000f));
        return list;
    }

    public override Vector2 InitialSize => new Vector2(760f, 760f);

    public Dialog_ManageHamlet(Hamlet hamlet)
    {
        this.hamlet = hamlet;
        doCloseX = true;
        absorbInputAroundWindow = true;
    }

    public override void DoWindowContents(Rect inRect)
    {
        if (!hamlet.Spawned)
        {
            Close();
            return;
        }
        Community community = hamlet.Community;
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, 0f, inRect.width, 34f), hamlet.LabelCap);
        Text.Font = GameFont.Small;

        var left = new Rect(0f, 40f, inRect.width * 0.5f - 8f, inRect.height - 40f);
        var right = new Rect(left.xMax + 16f, 40f, inRect.width - left.width - 16f, inRect.height - 40f);
        DrawStatus(left, community);
        DrawOrders(right, community);
    }

    private void DrawStatus(Rect rect, Community community)
    {
        var list = BeginColumn(rect, ref statusScroll, statusHeight);
        list.Label(community.CompInspectStringExtra());
        list.Label(community.FoodBreakdown);
        float harvest = community.NextHarvestDays;
        list.Label(harvest >= 0f ? "RimCiv.Manage.NextHarvest".Translate(harvest.ToString("0")) : "RimCiv.Manage.NoCrop".Translate());
        list.GapLine();
        list.Label(community.Land.Describe());
        list.GapLine();
        list.Label("RimCiv.Manage.Stock".Translate());
        foreach (var item in community.stock.items.OrderByDescending(i => i.Value))
        {
            list.Label("  " + item.Key.LabelCap + ": " + item.Value.ToString("0"));
        }
        statusHeight = list.CurHeight;
        list.End();
        Widgets.EndScrollView();
    }

    private void DrawOrders(Rect rect, Community community)
    {
        HamletPolicy policy = community.policy;
        var list = BeginColumn(rect, ref ordersScroll, ordersHeight);
        list.Label("RimCiv.Manage.Focus".Translate());
        foreach (SettlementFocus focus in System.Enum.GetValues(typeof(SettlementFocus)))
        {
            if (list.RadioButton(("RimCiv.Focus." + focus).Translate(), policy.focus == focus, 0f, ("RimCiv.Focus." + focus + "Desc").Translate()))
            {
                policy.focus = focus;
            }
        }
        list.GapLine();
        list.Label("RimCiv.Manage.Walls".Translate(community.WallProgress.ToStringPercent(), community.WallBonus.ToStringPercent()));
        foreach (WallPlan plan in System.Enum.GetValues(typeof(WallPlan)))
        {
            if ((plan != WallPlan.Stone || community.CanBuildStoneWall) && list.RadioButton(("RimCiv.Walls." + plan).Translate(), policy.walls == plan, 0f, ("RimCiv.Walls." + plan + "Desc").Translate()))
            {
                policy.walls = plan;
            }
        }
        list.GapLine();
        list.CheckboxLabeled("RimCiv.Manage.Ship".Translate(), ref policy.shipping, "RimCiv.Manage.ShipDesc".Translate());
        if (policy.shipping)
        {
            policy.intervalDays = (int)list.SliderLabeled("RimCiv.Manage.Interval".Translate(policy.intervalDays), policy.intervalDays, 5f, 60f);
            policy.reserveFoodDays = (int)list.SliderLabeled("RimCiv.Manage.Reserve".Translate(policy.reserveFoodDays), policy.reserveFoodDays, 5f, 60f);
            policy.porters = (int)list.SliderLabeled("RimCiv.Manage.Porters".Translate(policy.porters), policy.porters, 1f, 6f);
            list.Label("RimCiv.Manage.KeepHome".Translate());
            foreach (ThingDef def in community.stock.items.Keys.Append(community.Land.StapleFood).Distinct().ToList())
            {
                bool send = !policy.keepHome.Contains(def);
                bool before = send;
                list.CheckboxLabeled(def.LabelCap, ref send);
                if (send != before)
                {
                    if (send)
                    {
                        policy.keepHome.Remove(def);
                    }
                    else
                    {
                        policy.keepHome.Add(def);
                    }
                }
            }
        }
        ordersHeight = list.CurHeight;
        list.End();
        Widgets.EndScrollView();
    }
}
