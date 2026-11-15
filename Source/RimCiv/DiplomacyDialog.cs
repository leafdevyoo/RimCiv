using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>The "Diplomacy" conversation, wherever it takes place.</summary>
public static class DiplomacyDialog
{
    private const int ImmigrantFee = 300;

    public static bool CanNegotiate(Faction faction)
    {
        return faction.def.humanlikeFaction && !faction.def.permanentEnemy && !faction.IsPlayer;
    }

    public static DiaNode Root(Negotiation talk, DiaNode back)
    {
        var world = CivUtility.World;
        Faction faction = talk.faction;
        var node = new DiaNode("RimCiv.Dialog.Intro".Translate(faction.NameColored, faction.GoodwillWith(Faction.OfPlayer), CivUtility.Communities.Where(c => c.Faction == faction).Sum(c => c.Population)) + Situation(faction));

        foreach (TreatyDef def in DefDatabase<TreatyDef>.AllDefsListForReading)
        {
            Treaty active = world.GetTreaty(Faction.OfPlayer, faction, def);
            node.options.Add(active != null ? BreakOption(active, talk, back) : ProposeOption(def, talk));
        }
        if (world.HasTreaty(Faction.OfPlayer, faction, t => t.migration))
        {
            node.options.Add(ImmigrantsOption(talk));
        }
        foreach (var (captive, holder) in world.AllCaptives.Where(c => c.holder.Faction == faction))
        {
            node.options.Add(RansomOption(captive, holder, talk));
        }
        if (world.HasTreaty(Faction.OfPlayer, faction, t => t.tradeRoute))
        {
            node.options.Add(new DiaOption("RimCiv.Dialog.Contracts".Translate())
            {
                action = () => Find.WindowStack.Add(new Dialog_TradeContracts(faction)),
                resolveTree = true
            });
        }
        node.options.Add(back != null ? new DiaOption("GoBack".Translate()) { link = back } : new DiaOption("CloseButton".Translate()) { resolveTree = true });
        return node;
    }

    private static string Situation(Faction faction)
    {
        float urgency = CivUtility.World.pressure.Of(faction);
        if (urgency < 0.1f)
        {
            return "";
        }
        string level = (urgency >= 0.75f ? "RimCiv.Dialog.Desperate" : urgency >= 0.5f ? "RimCiv.Dialog.Urgent" : "RimCiv.Dialog.Worried").Translate();
        return "\n" + "RimCiv.Dialog.Situation".Translate(level, string.Join(", ", CivUtility.World.pressure.EnemiesOf(faction).Select(e => e.Name)));
    }

    /// <summary>An option that opens the payment window, and does the rest once it's been paid.</summary>
    private static DiaOption PaidOption(string label, int price, Negotiation talk, Community payee, Action bought)
    {
        var option = new DiaOption(label) { resolveTree = true };
        if (talk.purse.Value < price)
        {
            option.Disable("RimCiv.Pay.CantAfford".Translate(price));
        }
        option.action = () => Find.WindowStack.Add(new Dialog_Pay(label, price, talk.purse, payee, bought));
        return option;
    }

    private static DiaOption ProposeOption(TreatyDef def, Negotiation talk)
    {
        int price = PactTerms.Price(def, talk.faction, talk.negotiator);
        Action sign = () =>
        {
            PactTerms.Conclude(def, talk.faction, price);
            Find.WindowStack.Add(new Dialog_MessageBox("RimCiv.Dialog.Signed".Translate(def.LabelCap, def.description)));
        };
        DiaOption option;
        if (price > 0)
        {
            option = PaidOption("RimCiv.Dialog.Propose".Translate(def.LabelCap, price), price, talk, talk.Payee, sign);
        }
        else
        {
            string label = price < 0 ? "RimCiv.Dialog.ProposePaid".Translate(def.LabelCap, -price) : "RimCiv.Dialog.ProposeFree".Translate(def.LabelCap);
            option = new DiaOption(label) { action = sign, resolveTree = true };
        }
        int needed = PactTerms.NeededGoodwill(def, talk.faction);
        if (!def.Applies(talk.faction, Faction.OfPlayer))
        {
            option.Disable("RimCiv.Dialog.AlreadyAtPeace".Translate());
        }
        else if (talk.faction.GoodwillWith(Faction.OfPlayer) < needed)
        {
            option.Disable("RimCiv.Dialog.NeedGoodwill".Translate(needed));
        }
        return option;
    }

    private static DiaOption BreakOption(Treaty treaty, Negotiation talk, DiaNode back)
    {
        string remaining = treaty.Permanent ? "RimCiv.Dialog.Permanent".Translate().ToString() : "RimCiv.Dialog.DaysLeft".Translate(treaty.DaysLeft).ToString();
        return new DiaOption("RimCiv.Dialog.Break".Translate(treaty.def.LabelCap, remaining, treaty.def.breakPenalty))
        {
            action = () => CivUtility.World.Break(treaty, Faction.OfPlayer),
            linkLateBind = () => Root(talk, back)
        };
    }

    private static DiaOption RansomOption(Pawn captive, Community holder, Negotiation talk)
    {
        int price = Community.RansomFor(captive);
        Map home = talk.Home;
        var option = PaidOption("RimCiv.Dialog.Ransom".Translate(captive.LabelShort, holder.parent.Label, price), price, talk, holder, () => holder.Ransom(captive, home));
        if (home == null)
        {
            option.Disable("RimCiv.Dialog.NoHome".Translate());
        }
        return option;
    }

    private static DiaOption ImmigrantsOption(Negotiation talk)
    {
        Map home = talk.Home;
        Community source = home == null ? null : CivUtility.Communities
            .Where(c => c.Faction == talk.faction && c.seeded && c.Population >= 10 && c.Workers.Count() >= 6)
            .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(home.Tile, c.Tile))
            .FirstOrDefault();
        var option = PaidOption("RimCiv.Dialog.Immigrants".Translate(ImmigrantFee), ImmigrantFee, talk, source, () =>
        {
            var leaving = source.TakeAdults(Rand.RangeInclusive(1, 2));
            Band.Depart(BandMission.Immigrate, leaving, source, home.Parent, source.TakeFood(leaving.Count * Community.AdultNutritionPerDay * 10f));
            Find.WindowStack.Add(new Dialog_MessageBox("RimCiv.Dialog.ImmigrantsSent".Translate(source.parent.Label)));
        });
        if (source == null)
        {
            option.Disable("RimCiv.Dialog.NoSpareSettlers".Translate());
        }
        return option;
    }
}
