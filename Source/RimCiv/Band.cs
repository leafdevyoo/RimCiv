using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace RimCiv;

public enum BandMission
{
    Migrate,
    Supply,
    Settle,
    War,
    Raid,
    Aid,
    Convoy,
    Immigrate,
    Expedition,
    Return,
    Rally,
    Trade,
    Merchant,
    Freed,
    Tribute,
    Caravan,
    RoadWork,
    PactPayment
}

/// <summary>
/// A group of real people walking across the world map. Every band's pawns came out of a
/// community and go back into one, or die on the way; bands never create anybody.
/// </summary>
public partial class Band : WorldObject
{
    internal const int TicksPerTile = 2500;
    private const int ExpeditionDays = 5;
    private const int MusterDays = 3;
    private const float ArrivalEstimateMargin = 1.5f;

    public List<Pawn> pawns = new List<Pawn>();
    public BandMission mission;
    public WarAim warAim;
    public WorldObject corridorPartner;
    public WorldObject home;
    public WorldObject target;
    public PlanetTile destination = PlanetTile.Invalid;
    public float food;
    public ThingDef foodDef;
    public Stockpile cargo = new Stockpile();
    public ThingDef tradeGood;
    public ThingDef tradePayment;
    public float tradePricePerUnit;
    private int paymentRetryTick;
    public List<Pawn> captives = new List<Pawn>();
    public List<Pawn> livestock = new List<Pawn>();

    /// <summary>Settlers sent to found the seat of a region that has none.</summary>
    public bool foundsSeat;
    public bool foundsFoodTown;

    private int workTicksLeft;
    private int musterTicksLeft;
    private PlanetTile nextTile = PlanetTile.Invalid;
    private float costLeft;
    private float costTotal = 1f;
    private readonly List<PlanetTile> route = new List<PlanetTile>();
    private Material cachedMaterial;

    public override string Label => "RimCiv.Band.Label".Translate(pawns.Count, ("RimCiv.Mission." + mission).Translate());

    public override bool HasName => false;

    public override Material Material
    {
        get
        {
            if (cachedMaterial == null)
            {
                Color color = Faction?.Color ?? Color.white;
                cachedMaterial = MaterialPool.MatFrom(def.texture, ShaderDatabase.WorldOverlayTransparentLit, color, 3600);
            }
            return cachedMaterial;
        }
    }

    public override Color ExpandingIconColor => Faction?.Color ?? Color.white;

    public override Vector3 DrawPos
    {
        get
        {
            Vector3 here = Find.WorldGrid.GetTileCenter(Tile);
            if (!nextTile.Valid || costTotal <= 0f)
            {
                return here;
            }
            float progress = 1f - Mathf.Clamp01(costLeft / costTotal);
            return Vector3.Lerp(here, Find.WorldGrid.GetTileCenter(nextTile), progress);
        }
    }

    public static Band Depart(BandMission mission, List<Pawn> pawns, Community from, WorldObject target, float food)
    {
        return Depart(mission, pawns, from.parent, from.Tile, from.Faction, target, food);
    }

    public static Band Depart(BandMission mission, List<Pawn> pawns, WorldObject home, PlanetTile tile, Faction faction, WorldObject target, float food)
    {
        var band = (Band)WorldObjectMaker.MakeWorldObject(RimCivDefOf.RimCiv_Band);
        band.Tile = tile;
        band.SetFaction(faction);
        band.foodDef = home?.GetComponent<Community>()?.Land.StapleFood;
        band.pawns = pawns;
        band.mission = mission;
        band.home = home;
        band.target = target;
        band.food = food;
        band.destination = target?.Tile ?? PlanetTile.Invalid;
        Find.WorldObjects.Add(band);
        // Everyday traffic between communities is what earns a road.
        if (mission is BandMission.Tribute or BandMission.Supply or BandMission.Merchant or BandMission.Trade or BandMission.PactPayment or BandMission.Migrate)
        {
            CivUtility.World.traffic.Note(home, target);
        }
        return band;
    }

    /// <summary>The fighters gather for a few days before marching, in sight of anyone watching.</summary>
    public void Muster()
    {
        musterTicksLeft = Mathf.Max(musterTicksLeft, MusterDays * GenDate.TicksPerDay);
    }

    public bool Mustering => musterTicksLeft > 0;

    /// <summary>Holds the march until a band of reinforcements should have arrived.</summary>
    public void WaitFor(Band reinforcements)
    {
        musterTicksLeft = Mathf.Max(musterTicksLeft, Mathf.CeilToInt((reinforcements.DaysToArrive + 0.5f) * GenDate.TicksPerDay));
    }

    internal static float EstimatedTravelDays(int tiles) => tiles * (float)TicksPerTile * ArrivalEstimateMargin / GenDate.TicksPerDay;

    /// <summary>Rough on purpose: it allows for night rest and rough ground without planning the route.</summary>
    public float DaysToArrive
    {
        get
        {
            int tiles = destination.Valid ? Find.WorldGrid.TraversalDistanceBetween(Tile, destination) : 0;
            return musterTicksLeft / (float)GenDate.TicksPerDay + EstimatedTravelDays(tiles);
        }
    }

    /// <summary>Skips the march and goes straight to what happens on arrival.</summary>
    public void ArriveNowForTest()
    {
        musterTicksLeft = 0;
        costLeft = 0f;
        nextTile = PlanetTile.Invalid;
        route.Clear();
        Tile = destination;
    }

    /// <summary>For the test: after a fight, puts a band that is walking home on its doorstep.</summary>
    public void SkipToHome()
    {
        if (mission == BandMission.Return && home != null)
        {
            ArriveNowForTest();
        }
    }

    public void SetDestination(PlanetTile tile)
    {
        destination = tile;
        route.Clear();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(ref pawns, "pawns", LookMode.Deep);
        Scribe_Values.Look(ref mission, "mission");
        Scribe_References.Look(ref home, "home");
        Scribe_References.Look(ref target, "target");
        Scribe_Values.Look(ref destination, "destination");
        Scribe_Values.Look(ref food, "food");
        Scribe_Defs.Look(ref foodDef, "foodDef");
        Scribe_Deep.Look(ref cargo, "cargo");
        Scribe_Values.Look(ref workTicksLeft, "workTicksLeft");
        Scribe_Values.Look(ref musterTicksLeft, "musterTicksLeft");
        Scribe_Defs.Look(ref tradeGood, "tradeGood");
        Scribe_Defs.Look(ref tradePayment, "tradePayment");
        Scribe_Values.Look(ref tradePricePerUnit, "tradePricePerUnit");
        Scribe_Collections.Look(ref captives, "captives", LookMode.Deep);
        Scribe_Collections.Look(ref livestock, "livestock", LookMode.Deep);
        Scribe_Values.Look(ref nextTile, "nextTile");
        Scribe_Values.Look(ref costLeft, "costLeft");
        Scribe_Values.Look(ref costTotal, "costTotal", 1f);
        Scribe_Values.Look(ref foundsFoodTown, "foundsFoodTown");
        Scribe_Values.Look(ref foundsSeat, "foundsSeat");
        ExposeCircuit();
        Scribe_References.Look(ref corridorPartner, "corridorPartner");
        Scribe_Values.Look(ref warAim, "warAim", WarAim.Legacy);
        Scribe_Values.Look(ref paymentRetryTick, "paymentRetryTick");
        ExposeRoads();
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            if (mission == BandMission.Trade && tradeGood == ThingDefOf.Silver &&
                tradePayment == ThingDefOf.Silver && tradePricePerUnit == 0f)
                mission = BandMission.PactPayment;
            pawns ??= new List<Pawn>();
            pawns.RemoveAll(p => p == null);
            cargo ??= new Stockpile();
            captives ??= new List<Pawn>();
            livestock ??= new List<Pawn>();
        }
    }

    protected override void TickInterval(int delta)
    {
        base.TickInterval(delta);
        if (target != null && !target.Spawned)
        {
            Retarget();
        }
        if (pawns.Count == 0)
        {
            Destroy();
            return;
        }
        if (musterTicksLeft > 0)
        {
            musterTicksLeft -= delta;
            return;
        }
        if (workTicksLeft > 0)
        {
            workTicksLeft -= delta;
            if (workTicksLeft <= 0)
            {
                if (mission == BandMission.Caravan)
                {
                    PlanCircuit();
                }
                else if (mission == BandMission.RoadWork)
                {
                    FinishStretch();
                }
                else
                {
                    FinishExpedition();
                }
            }
            return;
        }
        if (!destination.Valid)
        {
            GoHome();
            return;
        }
        // Site selection forecasts the journey. Charge actual time, including
        // night stops, from the same stores that will seed the new settlement.
        if (mission == BandMission.Settle && Tile != destination)
        {
            food = Mathf.Max(0f, food - pawns.Count * Community.AdultNutritionPerDay * delta / GenDate.TicksPerDay);
            if (food <= 0f)
            {
                nextTile = PlanetTile.Invalid;
                costLeft = 0f;
                GoHome();
                return;
            }
        }
        if (costLeft > 0f)
        {
            if (!CaravanNightRestUtility.RestingNowAt(Tile))
            {
                costLeft -= delta;
            }
            if (costLeft <= 0f && nextTile.Valid)
            {
                Tile = nextTile;
                nextTile = PlanetTile.Invalid;
                CivUtility.ResolveEncounters(this);
            }
            return;
        }
        if (Tile == destination)
        {
            Arrive();
            return;
        }
        StepAlongRoute();
    }

    private void StepAlongRoute()
    {
        if (route.Count == 0 && !FindRoute())
        {
            if (mission == BandMission.Return)
            {
                FindOtherWayHome();
            }
            else
            {
                GoHome();
            }
            return;
        }
        nextTile = route[route.Count - 1];
        route.RemoveAt(route.Count - 1);
        float difficulty = WorldPathGrid.CalculatedMovementDifficultyAt(nextTile, false);
        float road = Find.WorldGrid.GetRoadMovementDifficultyMultiplier(Tile, nextTile);
        if ((mission is BandMission.Supply or BandMission.Trade or BandMission.PactPayment or BandMission.Tribute or BandMission.Merchant)
            && Find.WorldGrid[Tile] is SurfaceTile surface && !surface.Rivers.NullOrEmpty()
            && surface.Rivers.Any(link => link.neighbor == nextTile))
        {
            road = Mathf.Min(road, 0.7f);
        }
        costTotal = costLeft = Mathf.Clamp(TicksPerTile * difficulty * road, 1f, GenDate.TicksPerDay);
    }

    /// <summary>Home can't be walked to from here. They join the nearest of their own they can reach, or camp for a day and try again.</summary>
    private void FindOtherWayHome()
    {
        Community reachable = CivUtility.Communities
            .Where(c => c.Faction == Faction && c.parent != home && Find.WorldReachability.CanReach(Tile, c.Tile))
            .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile))
            .FirstOrDefault();
        if (reachable != null)
        {
            home = reachable.parent;
            GoHome();
            return;
        }
        costTotal = costLeft = GenDate.TicksPerDay;
    }

    private bool FindRoute()
    {
        route.Clear();
        using WorldPath path = Tile.Layer.Pather.FindPath(Tile, destination, null);
        if (!path.Found)
        {
            return false;
        }
        // NodesReversed runs destination-first and ends on the tile we're standing on.
        List<PlanetTile> nodes = path.NodesReversed;
        for (int i = 0; i < nodes.Count - 1; i++)
        {
            route.Add(nodes[i]);
        }
        return route.Count > 0;
    }

    private void Retarget()
    {
        if (mission == BandMission.Caravan)
        {
            SkipStop();
            return;
        }
        target = null;
        if (mission is BandMission.Migrate or BandMission.Return or BandMission.Supply)
        {
            Community fallback = CivUtility.NearestCommunityOf(Faction, Tile);
            target = fallback?.parent;
            destination = target?.Tile ?? PlanetTile.Invalid;
            mission = BandMission.Migrate;
            route.Clear();
            return;
        }
        GoHome();
    }

    public void GoHome()
    {
        if (home == null || !home.Spawned || home.Faction != Faction)
        {
            home = CivUtility.NearestCommunityOf(Faction, Tile)?.parent;
        }
        if (home == null)
        {
            Disband();
            return;
        }
        mission = BandMission.Return;
        target = home;
        destination = home.Tile;
        route.Clear();
    }

    /// <summary>No community left to go back to: they become ordinary world pawns of the faction.</summary>
    public void Disband()
    {
        foreach (Pawn pawn in pawns)
        {
            Find.WorldPawns.PassToWorld(pawn);
        }
        pawns.Clear();
        Destroy();
    }

    private void Arrive()
    {
        switch (mission)
        {
            case BandMission.Settle:
                ArriveToSettle();
                break;
            case BandMission.War:
                ArriveToFight();
                break;
            case BandMission.Aid when target is Hamlet:
                StandGuard();
                break;
            case BandMission.Raid:
            case BandMission.Aid:
            case BandMission.Immigrate:
            case BandMission.Freed:
                ArriveAtPlayerMap();
                break;
            case BandMission.Convoy:
                ArriveWithConvoy();
                break;
            case BandMission.Rally:
                JoinArmy();
                break;
            case BandMission.PactPayment:
                ArriveWithPactPayment();
                break;
            case BandMission.Trade:
                ArriveWithContract();
                break;
            case BandMission.Merchant:
                ArriveToSell();
                break;
            case BandMission.Supply:
            case BandMission.Tribute:
                HandOverSupplies();
                GoHome();
                break;
            case BandMission.Expedition:
                workTicksLeft = ExpeditionDays * GenDate.TicksPerDay;
                break;
            case BandMission.Caravan:
                ArriveOnCircuit();
                break;
            case BandMission.RoadWork:
                StartStretch();
                break;
            default:
                MoveIn();
                break;
        }
    }

    /// <summary>Reinforcements fall in with the army, or stay at the rally point if it already left.</summary>
    private void JoinArmy()
    {
        Band army = Find.WorldObjects.AllWorldObjects.OfType<Band>().FirstOrDefault(b => b != this && b.Mustering && b.Faction == Faction && b.Tile == Tile);
        if (army == null)
        {
            MoveIn();
            return;
        }
        army.pawns.AddRange(pawns);
        army.food += food;
        pawns = new List<Pawn>();
        Destroy();
    }

    private void ArriveWithPactPayment()
    {
        if (Find.TickManager.TicksGame < paymentRetryTick) return;
        ThingDef silver = ThingDefOf.Silver;
        int due = Mathf.FloorToInt(cargo.Count(silver));
        Map map = (target as MapParent)?.Map;
        if (due <= 0 || target?.Faction != Faction.OfPlayer)
        {
            GoHome();
            return;
        }
        if (target is Hamlet hamlet)
        {
            hamlet.Community.stock.Add(silver, cargo.Take(silver, due));
            Messages.Message("RimCiv.Offer.Received".Translate(Faction.Name, due), target, MessageTypeDefOf.PositiveEvent);
            GoHome();
            return;
        }
        if (map == null)
        {
            GoHome();
            return;
        }
        IntVec3 spot = DropCellFinder.TradeDropSpot(map);
        int delivered = 0;
        IntVec3 last = spot;
        while (delivered < due)
        {
            Thing stack = ThingMaker.MakeThing(silver);
            int count = Mathf.Min(silver.stackLimit, due - delivered);
            stack.stackCount = count;
            bool placed = GenPlace.TryPlaceThing(stack, spot, map, ThingPlaceMode.Near, out Thing result);
            int moved = placed || stack.Destroyed || stack.Spawned ? count : count - stack.stackCount;
            if (result?.Spawned == true)
            {
                result.SetForbidden(false, false);
                last = result.Position;
            }
            cargo.Take(silver, moved);
            delivered += moved;
            if (!placed)
            {
                if (!stack.Destroyed && !stack.Spawned) stack.Destroy();
                break;
            }
        }
        if (delivered > 0)
            Messages.Message("RimCiv.Offer.Received".Translate(Faction.Name, delivered), new TargetInfo(last, map), MessageTypeDefOf.PositiveEvent);
        if (delivered < due)
        {
            paymentRetryTick = Find.TickManager.TicksGame + GenDate.TicksPerHour;
            return;
        }
        // The visit is optional. Payment has already reached the map.
        var parms = new IncidentParms { target = map, faction = Faction, spawnRotation = Rot4.Random };
        var arrival = PawnsArrivalModeDefOf.EdgeWalkIn.Worker;
        if (Faction.HostileTo(Faction.OfPlayer) || !arrival.TryResolveRaidSpawnCenter(parms))
        {
            GoHome();
            return;
        }
        List<Pawn> visitors = pawns;
        pawns = new List<Pawn>();
        arrival.Arrive(visitors, parms);
        Pawn guide = visitors[0];
        if (!RCellFinder.TryFindRandomSpotJustOutsideColony(guide.Position, map, guide, out IntVec3 meeting))
            meeting = guide.Position;
        LordMaker.MakeNewLord(Faction, new LordJob_VisitColony(Faction, meeting), map, visitors);
        foreach (Pawn pawn in visitors) CivUtility.World.MarkAway(pawn, home);
        Destroy();
    }

    /// <summary>Goods change hands only as far as the buyer can pay. Whatever isn't paid for goes home again.</summary>
    private void ArriveWithContract()
    {
        Community hamlet = (target as Hamlet)?.Community;
        Map map = (target as MapParent)?.Map;
        if (hamlet == null && map == null)
        {
            GoHome();
            return;
        }
        float units = cargo.Count(tradeGood);
        float owed = units * tradePricePerUnit;
        float paid = hamlet != null ? hamlet.stock.Take(tradePayment, owed) : TakeFromMap(map, tradePayment, Mathf.CeilToInt(owed));
        int delivered = Mathf.FloorToInt(owed > 0f ? Mathf.Min(units, units * paid / owed) : units);
        cargo.Take(tradeGood, delivered);
        cargo.Add(tradePayment, paid);
        if (hamlet != null)
        {
            hamlet.ReceiveSupplies(MakeStacks(tradeGood, delivered));
        }
        else
        {
            Deliver(tradeGood, delivered, map, DropCellFinder.TradeDropSpot(map));
        }
        string key = delivered >= Mathf.FloorToInt(units) ? "RimCiv.Contract.Delivered" : "RimCiv.Contract.ShortPaid";
        Messages.Message(key.Translate(Faction.Name, delivered, tradeGood.label, Mathf.FloorToInt(units), target.Label), target, MessageTypeDefOf.NeutralEvent);
        GoHome();
    }

    /// <summary>
    /// Merchants barter with a settlement, or walk into a colony as ordinary visitors with a real
    /// pack: what they sell is the cargo, and what they earn goes home in their inventory.
    /// </summary>
    private void ArriveToSell()
    {
        Community customer = target?.GetComponent<Community>();
        if (customer != null && customer.Active)
        {
            float carried = DecisionLog.EdibleNutrition(cargo);
            customer.BarterWith(cargo, Faction);
            if (carried > 0f)
                DecisionLog.Record(customer, "barter", "NetFood", this, carried - DecisionLog.EdibleNutrition(cargo));
            GoHome();
            return;
        }
        Map map = (target as MapParent)?.Map;
        List<TraderKindDef> kinds = Faction.def.visitorTraderKinds.NullOrEmpty() ? Faction.def.caravanTraderKinds : Faction.def.visitorTraderKinds;
        var parms = new IncidentParms { target = map, faction = Faction, spawnRotation = Rot4.Random };
        if (map == null || kinds.NullOrEmpty() || Faction.HostileTo(Faction.OfPlayer) || !PawnsArrivalModeDefOf.EdgeWalkIn.Worker.TryResolveRaidSpawnCenter(parms))
        {
            GoHome();
            return;
        }
        List<Pawn> arriving = pawns;
        pawns = new List<Pawn>();
        PawnsArrivalModeDefOf.EdgeWalkIn.Worker.Arrive(arriving, parms);
        Pawn seller = arriving.First();
        seller.mindState.wantsToTradeWithColony = true;
        PawnComponentsUtility.AddAndRemoveDynamicComponents(seller, actAsIfSpawned: true);
        seller.trader.traderKind = kinds.RandomElement();
        foreach (var item in cargo.items)
        {
            foreach (Thing thing in MakeStacks(item.Key, Mathf.FloorToInt(item.Value)))
            {
                seller.inventory.innerContainer.TryAdd(thing);
            }
        }
        cargo = new Stockpile();
        if (!RCellFinder.TryFindRandomSpotJustOutsideColony(seller.Position, map, seller, out IntVec3 spot))
        {
            spot = seller.Position;
        }
        LordMaker.MakeNewLord(Faction, new LordJob_VisitColony(Faction, spot), map, arriving);
        foreach (Pawn pawn in arriving)
        {
            CivUtility.World.MarkAway(pawn, home, merchant: pawn == seller);
        }
        Find.LetterStack.ReceiveLetter("RimCiv.Letter.Merchants".Translate(Faction.Name), "RimCiv.Letter.MerchantsDesc".Translate(Faction.NameColored, arriving.Count, home?.Label ?? "?", seller.LabelShort), LetterDefOf.PositiveEvent, seller);
        Destroy();
    }

    private static float TakeFromMap(Map map, ThingDef def, int amount)
    {
        int taken = 0;
        foreach (Thing thing in map.listerThings.ThingsOfDef(def).ToList())
        {
            if (taken >= amount)
            {
                break;
            }
            if (thing.IsForbidden(Faction.OfPlayer))
            {
                continue;
            }
            int count = Mathf.Min(thing.stackCount, amount - taken);
            thing.SplitOff(count).Destroy();
            taken += count;
        }
        return taken;
    }

    private static List<Thing> MakeStacks(ThingDef def, int count)
    {
        var stacks = new List<Thing>();
        while (count > 0)
        {
            Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            thing.stackCount = Mathf.Min(count, def.stackLimit);
            count -= thing.stackCount;
            stacks.Add(thing);
        }
        return stacks;
    }

    private void MoveIn()
    {
        Community community = target?.GetComponent<Community>();
        if (community == null || !community.Active)
        {
            GoHome();
            return;
        }
        if (mission == BandMission.Migrate)
            WorldStats.Add(community.Faction, WorldStats.InternalArrivals, pawns.Count);
        community.AddResidents(pawns);
        community.food += food;
        cargo.MoveAllTo(community.stock);
        pawns = new List<Pawn>();
        foreach (Pawn captive in captives)
        {
            community.TakeCaptive(captive);
        }
        community.livestock.AddRange(livestock);
        captives = new List<Pawn>();
        livestock = new List<Pawn>();
        Destroy();
    }

    /// <summary>Digs for as long as the trip allows, but only comes back with what they can carry.</summary>
    private void FinishExpedition()
    {
        TileProfile land = TileProfile.Get(Tile);
        float capacity = pawns.Sum(p => MassUtility.Capacity(p));
        float labour = pawns.Count * ExpeditionDays * 6300f;
        foreach (TileProfile.OreDeposit ore in land.ores.OrderByDescending(o => o.thing.BaseMarketValue))
        {
            float mass = Mathf.Max(ore.thing.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
            float left = ore.reserve - CivUtility.World.Mined(Tile, ore.thing);
            float units = Mathf.Min(left, Mathf.Min(capacity / mass, labour / (ore.ticksPerUnit * 3f)));
            if (units >= 1f)
            {
                cargo.Add(ore.thing, units);
                CivUtility.World.AddMined(Tile, ore.thing, units);
                capacity -= units * mass;
                labour -= units * ore.ticksPerUnit * 3f;
            }
        }
        GoHome();
    }

    private void HandOverSupplies()
    {
        Community community = target?.GetComponent<Community>();
        if (community != null)
        {
            DecisionLog.Record(community, "delivery", mission.ToString(), this, food);
            community.food += food;
            community.NoteImport(food);
            if (mission == BandMission.Tribute)
            {
                CivUtility.TributeFoodDelivered += food;
                WorldStats.Add(Faction, WorldStats.TributeFood, food);
                WorldStats.Add(Faction, WorldStats.TributeGoods, cargo.MarketValue);
                CivUtility.TributeGoodsDelivered += cargo.MarketValue;
            }
            float foodValue = foodDef != null ? food / Mathf.Max(foodDef.GetStatValueAbstract(StatDefOf.Nutrition), 0.01f) * foodDef.BaseMarketValue : 0f;
            cargo.MoveAllTo(community.stock);
            food = 0f;
            // Food a granary sent to a mine or lumber camp is paid for in ore and timber.
            if (mission == BandMission.Supply && tradeGood != null && community.IsSpecialist && community.Faction == Faction)
            {
                community.PayForFood(this, foodValue);
            }
        }
    }

    private void ArriveToSettle()
    {
        if (!TileFinder.IsValidTileForNewSettlement(Tile) || Find.WorldObjects.AnySettlementAt(Tile))
        {
            GoHome();
            return;
        }
        Settlement settlement = SettleUtility.AddNewHome(Tile, Faction);
        WorldStats.Add(Faction, WorldStats.Founded);
        Community community = settlement.GetComponent<Community>();
        community.seeded = true;
        community.AddResidents(pawns);
        community.food = food;
        community.PrepareNewSettlement();
        community.plannedSeat = foundsSeat;
        if (corridorPartner?.Spawned == true && home?.Spawned == true)
        {
            community.corridorStart = home;
            community.corridorEnd = corridorPartner;
            settlement.Name = "RimCiv.Place.Pass".Translate(settlement.Name);
        }
        else if (foundsFoodTown)
        {
            settlement.Name = "RimCiv.Place.Fields".Translate(settlement.Name);
        }
        cargo.MoveAllTo(community.stock);
        pawns = new List<Pawn>();
        SelfTest.ReportSettlerArrival(community);
        CivUtility.World.Chronicle("RimCiv.Chronicle.Founded".Translate(Faction.Name, settlement.Label, community.Population));
        Destroy();
    }

    private void ArriveToFight()
    {
        WorldStats.Add(Faction, WorldStats.Battles);
        Community defenders = target?.GetComponent<Community>();
        if (defenders == null || !defenders.Active || !Faction.HostileTo(defenders.Faction)
            || CivUtility.World.HasTreaty(Faction, defenders.Faction, t => t.preventsWar)
            || (warAim == WarAim.Protect && !FactionStrategy.Threatens(defenders.Faction, Faction)))
        {
            GoHome();
            return;
        }
        // A band already carrying off a beaten caravan's people doesn't open a second battlefield.
        bool freshArmy = captives.Count == 0 && livestock.Count == 0;
        Caravan caravan = defenders.IsHamlet && freshArmy ? Find.WorldObjects.Caravans.FirstOrDefault(c => c.Tile == Tile && c.IsPlayerControlled) : null;
        if (caravan != null)
        {
            FightOnMap(caravan, defenders);
            return;
        }
        int attackersBefore = pawns.Count;
        int defendersBefore = defenders.Population;
        float foodBefore = food;
        float goodsBefore = cargo.MarketValue;
        float walls = defenders.WallBonus;
        BandBattle.Resolve(new BattleSide(pawns) { powerFactor = _ => 1f / walls }, DefendingSide(defenders), out bool attackersWon);
        CivUtility.World.MarkClash(Tile);
        defenders.DamageWalls(attackersBefore);
        int occupationSurvivors = pawns.Count;
        Faction previousOwner = defenders.Faction;
        if (attackersWon && (warAim == WarAim.Legacy || warAim == WarAim.Conquer) && defenders.TryOccupy(this))
        {
            CivUtility.World.pressure.Record(previousOwner, Faction, defendersBefore, true);
            CivUtility.World.pressure.Record(Faction, previousOwner, attackersBefore - occupationSurvivors, false);
            GoHome();
            return;
        }
        if (attackersWon && warAim != WarAim.Protect)
        {
            float lootShare = Mathf.Min(1f, pawns.Count * 0.1f);
            food += defenders.TakeFood(defenders.food * lootShare);
            defenders.stock.MoveShareTo(cargo, lootShare);
        }
        CivUtility.World.Chronicle((attackersWon && warAim == WarAim.Protect ? "RimCiv.Chronicle.Protected" : attackersWon ? "RimCiv.Chronicle.WarWon" : "RimCiv.Chronicle.WarLost").Translate(Faction.Name, defenders.parent.Label, defenders.Population));
        if (defenders.IsHamlet && attackersWon && warAim == WarAim.Protect)
        {
            Find.LetterStack.ReceiveLetter(defenders.parent.Label,
                "RimCiv.Chronicle.Protected".Translate(Faction.Name, defenders.parent.Label, defenders.Population),
                LetterDefOf.NegativeEvent, defenders.parent);
        }
        else if (defenders.IsHamlet)
        {
            string key = attackersWon ? "RimCiv.Letter.HamletSacked" : "RimCiv.Letter.HamletHeld";
            Find.LetterStack.ReceiveLetter((key).Translate(defenders.parent.Label),
                (key + "Desc").Translate(Faction.NameColored, defenders.parent.Label, attackersBefore, defendersBefore - defenders.Population, attackersBefore - pawns.Count, (food - foodBefore).ToString("0"), (cargo.MarketValue - goodsBefore).ToString("0")),
                attackersWon ? LetterDefOf.NegativeEvent : LetterDefOf.PositiveEvent, defenders.parent);
        }
        CivUtility.World.pressure.Record(defenders.Faction, Faction, defendersBefore - defenders.Population, defenders.Population == 0);
        CivUtility.World.pressure.Record(Faction, defenders.Faction, attackersBefore - pawns.Count, false);
        if (defenders.Population == 0)
        {
            CivUtility.ReplaceWithRuin(defenders.parent);
        }
        GoHome();
    }

    /// <summary>Everyone who can fight, with allied fighters already standing guard beside them.</summary>
    private BattleSide DefendingSide(Community defenders)
    {
        List<Band> allies = Find.WorldObjects.AllWorldObjects.OfType<Band>()
            .Where(b => b.mission == BandMission.Aid && b.target == defenders.parent && b.Tile == Tile).ToList();
        List<Pawn> fighters = defenders.residents.Where(Community.IsWorker).Concat(allies.SelectMany(b => b.pawns)).ToList();
        var homes = allies.Select(b => b.pawns).Prepend(defenders.residents).ToArray();
        float walls = defenders.WallBonus;
        return new BattleSide(fighters, homes) { powerFactor = p => defenders.BattlePower(p) * walls, savedFromWound = defenders.TryTreatWound };
    }

    /// <summary>The player's caravan is there, so it's a real fight. The garrison falls in with it.</summary>
    private void FightOnMap(Caravan caravan, Community hamlet)
    {
        List<Pawn> soldiers = hamlet.TakeSoldiers();
        CivUtility.PeopleLeft += soldiers.Count;
        foreach (Pawn soldier in soldiers)
        {
            // In this order: the world hands a colonist who isn't in a caravan to some random faction.
            caravan.AddPawn(soldier, addCarriedPawnToWorldPawnsIfAny: true);
            Find.WorldPawns.PassToWorld(soldier);
        }
        List<Pawn> enemies = pawns;
        pawns = new List<Pawn>();
        Faction faction = Faction;
        WorldObject from = home;
        string place = hamlet.parent.Label;
        Destroy();
        LongEventHandler.QueueLongEvent(() =>
        {
            Map map = CaravanIncidentUtility.SetupCaravanAttackMap(caravan, enemies, sendLetterIfRelatedPawns: false);
            LordMaker.MakeNewLord(faction, new LordJob_AssaultColony(faction), map, enemies);
            foreach (Pawn enemy in enemies)
            {
                CivUtility.World.MarkAway(enemy, from);
            }
            CivUtility.World.TrackBattle(new HamletBattle { hamlet = hamlet.parent, battlefield = map.Parent, faction = faction, home = from, enemies = enemies.ToList() });
            Find.LetterStack.ReceiveLetter("RimCiv.Letter.HamletBattle".Translate(place), "RimCiv.Letter.HamletBattleDesc".Translate(faction.NameColored, enemies.Count, place, soldiers.Count), LetterDefOf.ThreatBig, new LookTargets(enemies));
            Find.TickManager.Notify_GeneratedPotentiallyHostileMap();
        }, "GeneratingMapForNewEncounter", doAsynchronously: false, null);
    }

    /// <summary>Allies stay at the hamlet for as long as someone is still coming for it.</summary>
    private void StandGuard()
    {
        if (this.IsHashIntervalTick(GenDate.TicksPerHour) && !Find.WorldObjects.AllWorldObjects.OfType<Band>().Any(b => b.mission == BandMission.War && b.target == target))
        {
            GoHome();
        }
    }

    private void ArriveAtPlayerMap()
    {
        Map map = (target as MapParent)?.Map;
        if (map == null)
        {
            GoHome();
            return;
        }
        if (mission == BandMission.Raid && (!Faction.HostileTo(Faction.OfPlayer)
            || CivUtility.World.HasTreaty(Faction, Faction.OfPlayer, t => t.preventsWar)))
        {
            GoHome();
            return;
        }
        var parms = new IncidentParms { target = map, faction = Faction, spawnRotation = Rot4.Random };
        PawnsArrivalModeDef arrival = PawnsArrivalModeDefOf.EdgeWalkIn;
        if (!arrival.Worker.TryResolveRaidSpawnCenter(parms))
        {
            GoHome();
            return;
        }
        var arriving = pawns;
        pawns = new List<Pawn>();
        arrival.Worker.Arrive(arriving, parms);

        if (mission == BandMission.Freed)
        {
            Find.LetterStack.ReceiveLetter("RimCiv.Letter.Ransomed".Translate(), "RimCiv.Letter.RansomedDesc".Translate(arriving[0].LabelShort), LetterDefOf.PositiveEvent, new LookTargets(arriving));
        }
        else if (mission == BandMission.Immigrate)
        {
            CivUtility.PeopleLeft += arriving.Count;
            foreach (Pawn pawn in arriving)
            {
                pawn.SetFaction(Faction.OfPlayer);
            }
            Find.LetterStack.ReceiveLetter("RimCiv.Letter.ImmigrantsArrived".Translate(), "RimCiv.Letter.ImmigrantsArrivedDesc".Translate(arriving.Count), LetterDefOf.PositiveEvent, new LookTargets(arriving));
        }
        else
        {
            LordJob job = mission == BandMission.Raid
                ? new LordJob_AssaultColony(Faction)
                : new LordJob_AssistColony(Faction, parms.spawnCenter);
            LordMaker.MakeNewLord(Faction, job, map, arriving);
            foreach (Pawn pawn in arriving)
            {
                CivUtility.World.MarkAway(pawn, home);
            }
            string key = mission == BandMission.Raid ? "RimCiv.Letter.RaidArrived" : "RimCiv.Letter.AidArrived";
            Find.LetterStack.ReceiveLetter((key).Translate(), (key + "Desc").Translate(Faction.NameColored, arriving.Count), mission == BandMission.Raid ? LetterDefOf.ThreatBig : LetterDefOf.PositiveEvent, new LookTargets(arriving));
        }
        Destroy();
    }

    private void ArriveWithConvoy()
    {
        Map map = (target as MapParent)?.Map;
        if (map == null)
        {
            GoHome();
            return;
        }
        IntVec3 spot = DropCellFinder.TradeDropSpot(map);
        if (foodDef != null)
        {
            Deliver(foodDef, Mathf.FloorToInt(food / foodDef.GetStatValueAbstract(StatDefOf.Nutrition)), map, spot);
        }
        string delivered = string.Join(", ", cargo.items.Select(i => i.Key.label + " x" + Mathf.FloorToInt(i.Value)));
        foreach (var item in cargo.items)
        {
            Deliver(item.Key, Mathf.FloorToInt(item.Value), map, spot);
        }
        Messages.Message("RimCiv.ConvoyArrived".Translate(home?.Label ?? "?", food.ToString("0.0"), delivered), new TargetInfo(spot, map), MessageTypeDefOf.PositiveEvent);
        food = 0f;
        cargo = new Stockpile();
        GoHome();
    }

    private static void Deliver(ThingDef def, int count, Map map, IntVec3 spot)
    {
        foreach (Thing thing in MakeStacks(def, count))
        {
            GenPlace.TryPlaceThing(thing, spot, map, ThingPlaceMode.Near);
        }
    }

    public override void PostRemove()
    {
        base.PostRemove();
        foreach (Pawn pawn in pawns.Concat(captives).Concat(livestock))
        {
            if (!pawn.Destroyed && !pawn.Dead)
            {
                Find.WorldPawns.PassToWorld(pawn);
            }
        }
        pawns.Clear();
        captives.Clear();
        livestock.Clear();
    }

    public override string GetInspectString()
    {
        var text = new StringBuilder(base.GetInspectString());
        if (text.Length > 0)
        {
            text.AppendLine();
        }
        string destinationLabel = target?.Label ?? "RimCiv.Band.NewSite".Translate().ToString();
        text.Append("RimCiv.Band.Heading".Translate(("RimCiv.Mission." + mission).Translate(), destinationLabel));
        if (destination.Valid)
        {
            int tiles = Find.WorldGrid.TraversalDistanceBetween(Tile, destination);
            text.AppendLine();
            text.Append("RimCiv.Band.Distance".Translate(tiles));
        }
        if (food > 0f || cargo.TotalCount > 0f)
        {
            text.AppendLine();
            text.Append("RimCiv.Band.Carrying".Translate(food.ToString("0"), cargo.MarketValue.ToString("0")));
        }
        return text.ToString();
    }
}
