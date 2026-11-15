using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// A standing order under a trade agreement: every so often the partner's nearest settlement
/// with the goods sends real people carrying them from its real stores.
/// </summary>
public class TradeContract : IExposable
{
    public const float PartnerMarkup = 1.25f;
    private const float ReachTiles = 70f;
    private const float PorterLoad = 35f;
    private const int MaxPorters = 4;
    private const int MinWorkersAtSource = 6;

    public Faction partner;
    public ThingDef good;
    public int count;
    public int intervalDays;
    public ThingDef payment;
    public WorldObject destination;
    public int nextTick;

    public float PricePerUnit => good.BaseMarketValue * PartnerMarkup / payment.BaseMarketValue;

    public int PricePerDelivery => Mathf.CeilToInt(count * PricePerUnit);

    public bool StillValid => destination != null && destination.Spawned && !partner.HostileTo(Faction.OfPlayer)
                              && CivUtility.World.HasTreaty(Faction.OfPlayer, partner, t => t.tradeRoute);

    public void ExposeData()
    {
        Scribe_References.Look(ref partner, "partner");
        Scribe_Defs.Look(ref good, "good");
        Scribe_Values.Look(ref count, "count");
        Scribe_Values.Look(ref intervalDays, "intervalDays");
        Scribe_Defs.Look(ref payment, "payment");
        Scribe_References.Look(ref destination, "destination");
        Scribe_Values.Look(ref nextTick, "nextTick");
    }

    public void Dispatch()
    {
        Community source = CivUtility.Communities
            .Where(c => c.Faction == partner && c.seeded && c.Workers.Count() >= MinWorkersAtSource && c.Available(good) >= 1f
                        && Find.WorldGrid.ApproxDistanceInTiles(c.Tile, destination.Tile) < ReachTiles
                        && Find.WorldReachability.CanReach(c.Tile, destination.Tile))
            .OrderByDescending(c => Mathf.Min(c.Available(good), count))
            .ThenBy(c => Find.WorldGrid.ApproxDistanceInTiles(c.Tile, destination.Tile))
            .FirstOrDefault();
        if (source == null)
        {
            Messages.Message("RimCiv.Contract.NoStock".Translate(partner.Name, good.label), MessageTypeDefOf.NeutralEvent);
            return;
        }
        float mass = Mathf.Max(good.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
        List<Pawn> porters = source.TakeAdults(Mathf.Clamp(Mathf.CeilToInt(count * mass / PorterLoad), 1, MaxPorters));
        if (porters.Count == 0)
        {
            return;
        }
        float lift = porters.Sum(p => MassUtility.Capacity(p)) / mass;
        Band band = Band.Depart(BandMission.Trade, porters, source, destination, source.TakeFood(porters.Count * Community.AdultNutritionPerDay * 10f));
        band.tradeGood = good;
        band.tradePayment = payment;
        band.tradePricePerUnit = PricePerUnit;
        band.cargo.Add(good, source.TakeGood(good, Mathf.Min(count, lift)));
        Messages.Message("RimCiv.Contract.Departed".Translate(partner.Name, Mathf.FloorToInt(band.cargo.Count(good)), good.label, source.parent.Label, destination.Label), band, MessageTypeDefOf.NeutralEvent);
    }
}

/// <summary>Sets up and cancels the standing orders with one trade partner.</summary>
public class Dialog_TradeContracts : Window
{
    private readonly Faction partner;
    private ThingDef good;
    private int count = 100;
    private int intervalDays = 20;
    private ThingDef payment = ThingDefOf.Silver;
    private WorldObject destination;

    public override Vector2 InitialSize => new Vector2(620f, 560f);

    public Dialog_TradeContracts(Faction partner)
    {
        this.partner = partner;
        doCloseX = true;
        absorbInputAroundWindow = true;
        destination = Destinations.FirstOrDefault();
        good = Offered.FirstOrDefault();
    }

    private IEnumerable<WorldObject> Destinations
    {
        get
        {
            foreach (Map map in Find.Maps.Where(m => m.IsPlayerHome))
            {
                yield return map.Parent;
            }
            foreach (Community hamlet in CivUtility.Communities.Where(c => c.IsHamlet && c.Faction == Faction.OfPlayer))
            {
                yield return hamlet.parent;
            }
        }
    }

    private IEnumerable<Community> PartnerCommunities => CivUtility.Communities.Where(c => c.Faction == partner && c.seeded);

    private IEnumerable<ThingDef> Offered => PartnerCommunities.SelectMany(c => c.stock.items.Keys.Append(c.Land.StapleFood)).Distinct()
        .Where(d => d.BaseMarketValue > 0f && Available(d) >= 1f).OrderByDescending(Available);

    private float Available(ThingDef def) => PartnerCommunities.Sum(c => c.Available(def));

    private static IEnumerable<ThingDef> PaymentOptions
    {
        get
        {
            yield return ThingDefOf.Silver;
            Map map = Find.AnyPlayerHomeMap;
            if (map == null)
            {
                yield break;
            }
            foreach (ThingDef def in map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                         .Where(t => t.def.category == ThingCategory.Item && t.def.stackLimit > 1 && !t.def.IsCorpse && t.def.BaseMarketValue > 0f && t.def != ThingDefOf.Silver)
                         .GroupBy(t => t.def).OrderByDescending(g => g.Sum(t => t.stackCount) * g.Key.BaseMarketValue).Take(20).Select(g => g.Key))
            {
                yield return def;
            }
        }
    }

    public override void DoWindowContents(Rect inRect)
    {
        var list = new Listing_Standard();
        list.Begin(inRect);
        Text.Font = GameFont.Medium;
        list.Label("RimCiv.Contract.Title".Translate(partner.Name));
        Text.Font = GameFont.Small;

        foreach (TradeContract contract in CivUtility.World.contracts.Where(c => c.partner == partner).ToList())
        {
            string line = "RimCiv.Contract.Line".Translate(contract.count, contract.good.label, contract.intervalDays, contract.PricePerDelivery, contract.payment.label, contract.destination.Label);
            if (list.ButtonTextLabeled(line, "RimCiv.Contract.Cancel".Translate()))
            {
                CivUtility.World.contracts.Remove(contract);
            }
        }
        list.GapLine();

        if (good == null || destination == null)
        {
            list.Label("RimCiv.Contract.NothingOffered".Translate());
            list.End();
            return;
        }
        if (list.ButtonTextLabeled("RimCiv.Contract.Good".Translate(), good.LabelCap + " (" + Available(good).ToString("0") + ")"))
        {
            Find.WindowStack.Add(new FloatMenu(Offered.Select(d => new FloatMenuOption(d.LabelCap + " (" + Available(d).ToString("0") + ")", () =>
            {
                good = d;
                if (payment == good)
                {
                    payment = ThingDefOf.Silver;
                }
            })).ToList()));
        }
        count = (int)list.SliderLabeled("RimCiv.Contract.Count".Translate(count), count, 10f, 1000f) / 10 * 10;
        intervalDays = (int)list.SliderLabeled("RimCiv.Contract.Interval".Translate(intervalDays), intervalDays, 10f, 60f);
        if (list.ButtonTextLabeled("RimCiv.Contract.Payment".Translate(), payment.LabelCap))
        {
            Find.WindowStack.Add(new FloatMenu(PaymentOptions.Where(d => d != good).Select(d => new FloatMenuOption(d.LabelCap, () => payment = d)).ToList()));
        }
        if (list.ButtonTextLabeled("RimCiv.Contract.Destination".Translate(), destination.LabelCap))
        {
            Find.WindowStack.Add(new FloatMenu(Destinations.Select(o => new FloatMenuOption(o.LabelCap, () => destination = o)).ToList()));
        }
        var preview = new TradeContract { good = good, count = count, payment = payment };
        list.Label("RimCiv.Contract.Price".Translate(preview.PricePerDelivery, payment.label));
        list.Label("RimCiv.Contract.Terms".Translate());
        if (list.ButtonText("RimCiv.Contract.Sign".Translate()))
        {
            CivUtility.World.contracts.Add(new TradeContract
            {
                partner = partner,
                good = good,
                count = count,
                intervalDays = intervalDays,
                payment = payment,
                destination = destination,
                nextTick = Find.TickManager.TicksGame
            });
        }
        list.End();
    }
}
