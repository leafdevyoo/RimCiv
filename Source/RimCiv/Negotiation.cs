using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace RimCiv;

/// <summary>A conversation with a faction: who speaks, what pays for it, and who receives the payment.</summary>
public class Negotiation
{
    public readonly Pawn negotiator;
    public readonly Faction faction;
    public readonly Purse purse;
    public readonly PlanetTile tile;
    private readonly Community host;

    public Negotiation(Pawn negotiator, Faction faction, Purse purse, PlanetTile tile, Community host = null)
    {
        this.negotiator = negotiator;
        this.faction = faction;
        this.purse = purse;
        this.tile = tile;
        this.host = host;
    }

    public Community Payee => host ?? CivUtility.NearestCommunityOf(faction, tile);

    /// <summary>Where anyone sent to the player goes.</summary>
    public Map Home => CivUtility.NearestPlayerHome(tile);

    public void Open()
    {
        Find.WindowStack.Add(new Dialog_Negotiation(negotiator, faction, DiplomacyDialog.Root(this, null), radioMode: false));
    }

    /// <summary>Talking to someone standing on the map, paid for by what the colony has.</summary>
    public static void OnMap(Pawn negotiator, Faction faction)
    {
        new Negotiation(negotiator, faction, new Purse(negotiator.Map), negotiator.Map.Tile).Open();
    }
}

/// <summary>What the player can pay with here: silver, or stackable goods at their market value.</summary>
public class Purse
{
    private readonly Map map;
    private readonly Caravan caravan;

    public Purse(Map map)
    {
        this.map = map;
    }

    public Purse(Caravan caravan)
    {
        this.caravan = caravan;
    }

    // Only stackable goods: the stores count things by def, so a named or crafted item would lose what it is.
    public static bool IsPayment(Thing thing)
    {
        return thing.def.category == ThingCategory.Item && thing.def.stackLimit > 1 && !thing.def.IsCorpse && thing.MarketValue > 0f;
    }

    public List<Thing> Goods
    {
        get
        {
            IEnumerable<Thing> things = caravan != null
                ? CaravanInventoryUtility.AllInventoryItems(caravan)
                : map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver).Where(t => !t.Position.Fogged(map) && !t.IsForbidden(Faction.OfPlayer));
            return things.Where(IsPayment).ToList();
        }
    }

    public float Value => Goods.Sum(t => t.MarketValue * t.stackCount);

    /// <summary>The goods change hands: they end up in the receiving settlement's real stores.</summary>
    public void Pay(Dictionary<ThingDef, int> chosen, Community payee)
    {
        foreach (Thing thing in Goods)
        {
            if (!chosen.TryGetValue(thing.def, out int wanted) || wanted <= 0)
            {
                continue;
            }
            int count = Mathf.Min(wanted, thing.stackCount);
            chosen[thing.def] = wanted - count;
            thing.SplitOff(count).Destroy();
            payee?.stock.Add(thing.def, count);
        }
    }
}

/// <summary>Chooses what to hand over. Silver is offered first; the rest is up to the player.</summary>
public class Dialog_Pay : Window
{
    private const float RowHeight = 30f;

    private class Row
    {
        public ThingDef def;
        public int available;
        public float value;
        public int chosen;
    }

    private readonly string title;
    private readonly int price;
    private readonly Purse purse;
    private readonly Community payee;
    private readonly Action paid;
    private readonly List<Row> rows;
    private Vector2 scroll;

    public override Vector2 InitialSize => new Vector2(620f, 560f);

    public Dialog_Pay(string title, int price, Purse purse, Community payee, Action paid)
    {
        this.title = title;
        this.price = price;
        this.purse = purse;
        this.payee = payee;
        this.paid = paid;
        doCloseX = true;
        absorbInputAroundWindow = true;
        forcePause = true;
        rows = purse.Goods.GroupBy(t => t.def).Select(g => new Row
        {
            def = g.Key,
            available = g.Sum(t => t.stackCount),
            value = g.Sum(t => t.MarketValue * t.stackCount) / g.Sum(t => t.stackCount)
        }).OrderByDescending(r => r.def == ThingDefOf.Silver).ThenByDescending(r => r.value * r.available).ToList();
        Row silver = rows.FirstOrDefault(r => r.def == ThingDefOf.Silver);
        if (silver != null)
        {
            silver.chosen = Mathf.Min(silver.available, Mathf.CeilToInt(price / silver.value));
        }
    }

    private float Offered => rows.Sum(r => r.chosen * r.value);

    public void SelectEnoughForTest()
    {
        foreach (Row row in rows)
        {
            while (Offered < price && row.chosen < row.available)
            {
                row.chosen++;
            }
        }
    }

    public void Confirm()
    {
        purse.Pay(rows.ToDictionary(r => r.def, r => r.chosen), payee);
        Close();
        paid();
    }

    public override void DoWindowContents(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), title);
        Text.Font = GameFont.Small;
        Widgets.Label(new Rect(inRect.x, inRect.y + 38f, inRect.width, 24f), "RimCiv.Pay.Offered".Translate(Mathf.FloorToInt(Offered), price));

        var list = new Rect(inRect.x, inRect.y + 68f, inRect.width, inRect.height - 112f);
        var view = new Rect(0f, 0f, list.width - 16f, rows.Count * RowHeight);
        Widgets.BeginScrollView(list, ref scroll, view);
        for (int i = 0; i < rows.Count; i++)
        {
            DrawRow(new Rect(0f, i * RowHeight, view.width, RowHeight), rows[i]);
        }
        Widgets.EndScrollView();

        var pay = new Rect(inRect.xMax - 160f, inRect.yMax - 36f, 160f, 36f);
        if (Offered >= price && Widgets.ButtonText(pay, "RimCiv.Pay.Confirm".Translate()))
        {
            Confirm();
        }
    }

    private static void DrawRow(Rect rect, Row row)
    {
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(new Rect(rect.x, rect.y, rect.width - 280f, rect.height), "RimCiv.Pay.Row".Translate(row.def.LabelCap, row.available, row.value.ToString("0.#")));
        Widgets.Label(new Rect(rect.xMax - 280f, rect.y, 60f, rect.height), row.chosen.ToString());
        Text.Anchor = TextAnchor.UpperLeft;
        int[] steps = { -10, -1, 1, 10 };
        for (int i = 0; i < steps.Length; i++)
        {
            var button = new Rect(rect.xMax - 216f + i * 54f, rect.y + 2f, 50f, rect.height - 4f);
            if (Widgets.ButtonText(button, steps[i].ToStringWithSign()))
            {
                row.chosen = Mathf.Clamp(row.chosen + steps[i], 0, row.available);
            }
        }
    }
}

/// <summary>
/// Diplomacy in person, for anyone who doesn't have a comms console yet. A caravan is welcome at a
/// friendly settlement. At a hostile one it comes under a flag of truce, and may never leave.
/// </summary>
public static class Emissary
{
    private const float LeastRisk = 0.15f;
    private const float WorstRisk = 0.5f;

    public static Pawn Negotiator(Caravan caravan)
    {
        return caravan.PawnsListForReading.Where(p => p.IsFreeColonist && !p.Downed && !p.skills.GetSkill(SkillDefOf.Social).TotallyDisabled)
            .OrderByDescending(p => p.skills.GetSkill(SkillDefOf.Social).Level).FirstOrDefault();
    }

    public static FloatMenuAcceptanceReport CanApproach(Caravan caravan, Settlement settlement)
    {
        if (settlement == null || !settlement.Spawned || settlement.HasMap || settlement.Faction == null || settlement.Faction == Faction.OfPlayer || !DiplomacyDialog.CanNegotiate(settlement.Faction))
        {
            return false;
        }
        if (Negotiator(caravan) == null)
        {
            return FloatMenuAcceptanceReport.WithFailReason("RimCiv.Envoy.NoNegotiator".Translate());
        }
        int lowest = PactTerms.LowestGoodwill(settlement.Faction);
        if (settlement.Faction.HostileTo(Faction.OfPlayer) && settlement.Faction.GoodwillWith(Faction.OfPlayer) < lowest)
        {
            return FloatMenuAcceptanceReport.WithFailReason("RimCiv.Dialog.NeedGoodwill".Translate(lowest));
        }
        return true;
    }

    /// <summary>Nearer to peace, safer; on the edge of what they'll hear, close to a coin toss. Nobody in trouble jails a peace offer.</summary>
    public static float ArrestChance(Faction faction)
    {
        float risk = Mathf.Lerp(LeastRisk, WorstRisk, Mathf.InverseLerp(-1f, PactTerms.LowestGoodwill(faction), faction.GoodwillWith(Faction.OfPlayer)));
        return risk * (1f - CivUtility.World.pressure.Of(faction));
    }

    public static void Arrive(Caravan caravan, Settlement settlement)
    {
        CameraJumper.TryJumpAndSelect(caravan);
        Community holder = settlement.GetComponent<Community>();
        if (settlement.Faction.HostileTo(Faction.OfPlayer) && holder != null && holder.seeded && Rand.Chance(ArrestChance(settlement.Faction)))
        {
            Seize(caravan, holder);
            return;
        }
        Talk(caravan, settlement);
    }

    public static void Talk(Caravan caravan, Settlement settlement)
    {
        new Negotiation(Negotiator(caravan), settlement.Faction, new Purse(caravan), caravan.Tile, settlement.GetComponent<Community>()).Open();
    }

    /// <summary>The flag of truce is ignored. People, animals and goods all stay, and can be recovered like any other captive.</summary>
    public static void Seize(Caravan caravan, Community holder)
    {
        foreach (Thing thing in CaravanInventoryUtility.AllInventoryItems(caravan).Where(Purse.IsPayment).ToList())
        {
            holder.stock.Add(thing.def, thing.stackCount);
            thing.Destroy();
        }
        int people = 0;
        int animals = 0;
        foreach (Pawn pawn in caravan.PawnsListForReading.ToList())
        {
            caravan.RemovePawn(pawn);
            if (pawn.RaceProps.Humanlike && pawn.Faction == Faction.OfPlayer)
            {
                Find.WorldPawns.RemovePawn(pawn);
                pawn.ownership?.UnclaimAll();
                pawn.guest?.SetGuestStatus(holder.Faction, GuestStatus.Prisoner);
                holder.captives.Add(pawn);
                people++;
            }
            else if (pawn.RaceProps.Animal)
            {
                Find.WorldPawns.RemovePawn(pawn);
                pawn.SetFaction(holder.Faction);
                holder.livestock.Add(pawn);
                animals++;
            }
            else
            {
                Find.WorldPawns.PassToWorld(pawn);
            }
        }
        if (!caravan.Destroyed)
        {
            caravan.Destroy();
        }
        Find.LetterStack.ReceiveLetter("RimCiv.Letter.EnvoySeized".Translate(holder.parent.Label),
            "RimCiv.Letter.EnvoySeizedDesc".Translate(holder.parent.Label, holder.Faction.NameColored, people, animals), LetterDefOf.NegativeEvent, holder.parent);
    }
}

public class CaravanArrivalAction_Negotiate : CaravanArrivalAction
{
    private Settlement settlement;

    public CaravanArrivalAction_Negotiate()
    {
    }

    public CaravanArrivalAction_Negotiate(Settlement settlement)
    {
        this.settlement = settlement;
    }

    public override string Label => LabelFor(settlement);

    public override string ReportString => "RimCiv.Envoy.Report".Translate(settlement.Label);

    private static string LabelFor(Settlement settlement)
    {
        return (settlement.Faction.HostileTo(Faction.OfPlayer) ? "RimCiv.Envoy.Send" : "RimCiv.Envoy.Talk").Translate(settlement.Label);
    }

    public override FloatMenuAcceptanceReport StillValid(Caravan caravan, PlanetTile destinationTile)
    {
        FloatMenuAcceptanceReport report = base.StillValid(caravan, destinationTile);
        if (!report)
        {
            return report;
        }
        if (settlement != null && settlement.Tile != destinationTile)
        {
            return false;
        }
        return Emissary.CanApproach(caravan, settlement);
    }

    public override void Arrived(Caravan caravan)
    {
        Emissary.Arrive(caravan, settlement);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref settlement, "settlement");
    }

    public static IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan, Settlement settlement)
    {
        Action<Action> confirm = null;
        if (settlement.Faction != null && settlement.Faction.HostileTo(Faction.OfPlayer))
        {
            confirm = go => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "RimCiv.Envoy.Confirm".Translate(settlement.Faction.NameColored, Emissary.ArrestChance(settlement.Faction).ToStringPercent()), go, destructive: true));
        }
        return CaravanArrivalActionUtility.GetFloatMenuOptions(() => Emissary.CanApproach(caravan, settlement),
            () => new CaravanArrivalAction_Negotiate(settlement), LabelFor(settlement), caravan, settlement.Tile, settlement, confirm);
    }
}

/// <summary>Visitors and trade caravans can be spoken to, so diplomacy can come to the colony too.</summary>
public class FloatMenuOptionProvider_Diplomacy : FloatMenuOptionProvider
{
    protected override bool Drafted => true;

    protected override bool Undrafted => true;

    protected override bool Multiselect => false;

    public static bool IsVisitor(Pawn pawn)
    {
        return pawn.Spawned && pawn.RaceProps.Humanlike && !pawn.Downed && pawn.Faction != null && DiplomacyDialog.CanNegotiate(pawn.Faction)
            && !pawn.Faction.HostileTo(Faction.OfPlayer) && pawn.GetLord()?.LordJob is LordJob_VisitColony or LordJob_TradeWithColony;
    }

    public override IEnumerable<FloatMenuOption> GetOptionsFor(Pawn clickedPawn, FloatMenuContext context)
    {
        if (clickedPawn == null || !IsVisitor(clickedPawn))
        {
            yield break;
        }
        Pawn speaker = context.FirstSelectedPawn;
        string label = "RimCiv.Envoy.Visitor".Translate(clickedPawn.LabelShort, clickedPawn.Faction.Name);
        if (!speaker.CanReach(clickedPawn, PathEndMode.Touch, Danger.Deadly))
        {
            yield return new FloatMenuOption(label + ": " + "NoPath".Translate().CapitalizeFirst(), null);
            yield break;
        }
        if (speaker.skills.GetSkill(SkillDefOf.Social).TotallyDisabled)
        {
            yield return new FloatMenuOption("CannotPrioritizeWorkTypeDisabled".Translate(SkillDefOf.Social.LabelCap), null);
            yield break;
        }
        yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label, () =>
        {
            Job job = JobMaker.MakeJob(RimCivDefOf.RimCiv_TalkToVisitor, clickedPawn);
            job.playerForced = true;
            speaker.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }), speaker, clickedPawn);
    }
}

public class JobDriver_TalkToVisitor : JobDriver
{
    private Pawn Visitor => (Pawn)TargetThingA;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return true;
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedOrNull(TargetIndex.A);
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch).FailOn(() => !FloatMenuOptionProvider_Diplomacy.IsVisitor(Visitor));
        Toil talk = ToilMaker.MakeToil("TalkToVisitor");
        talk.initAction = () => Negotiation.OnMap(talk.actor, Visitor.Faction);
        yield return talk;
    }
}
