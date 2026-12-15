using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

public partial class Community
{
    internal const float ReliefDays = 8f;
    private const float ReliefRange = 35f;
    private const int ReliefWorkers = 6;

    internal static bool IsFoodShipment(Band b) =>
        (b.mission is BandMission.Supply or BandMission.Tribute) && b.target != null && b.food > 0f;

    internal static float ReliefDeficit(float need, float stored, float incoming) =>
        Mathf.Max(0f, ReliefDays * need - stored - incoming);

    internal static float SupplyLoad(float spare, float wanted, float capacity, float nutrition, float mass) =>
        nutrition > 0f && mass > 0f ? Mathf.Min(spare, wanted, capacity * nutrition / mass) : 0f;

    // Both corridor and emergency traffic use the surplus measured before the porters leave.
    private Band DispatchSupply(Community recipient, float spare, float wanted)
    {
        ThingDef staple = Land.StapleFood;
        float nutrition = staple.GetStatValueAbstract(StatDefOf.Nutrition);
        float mass = staple.GetStatValueAbstract(StatDefOf.Mass);
        if (nutrition <= 0f || mass <= 0f) return null;
        var porters = TakeAdults(FeedPorters);
        if (porters.Count == 0) return null;
        float load = SupplyLoad(spare, wanted, porters.Sum(p => MassUtility.Capacity(p)), nutrition, mass);
        if (load < 1f)
        {
            AddResidents(porters);
            return null;
        }
        lastSupplyTick = Find.TickManager.TicksGame;
        Band band = Band.Depart(BandMission.Supply, porters, this, recipient.parent, TakeFood(load));
        SelfTest.CheckShipment(band, spare, wanted);
        return band;
    }

    private Band SendSupplies()
    {
        float spare = food - DailyNeed * ReserveFoodDays;
        if (spare < 1f || Population == 0)
        {
            LastRelief = new ReliefDecision(ReliefResult.Reserve, FoodDays);
            return null;
        }
        int workers = Laborers.Count();
        if (workers < ReliefWorkers)
        {
            LastRelief = new ReliefDecision(ReliefResult.Workers, workers);
            return null;
        }
        if (!CooledDown(lastSupplyTick, FeedIntervalDays))
        {
            LastRelief = new ReliefDecision(ReliefResult.Waiting);
            return null;
        }

        // Only count direct food shipments. Goods for sale can be refused or exchanged.
        var inbound = Find.WorldObjects.AllWorldObjects.OfType<Band>()
            .Where(IsFoodShipment).ToLookup(b => b.target, b => b.food);
        Community best = null;
        float wanted = 0f, bestDays = float.MaxValue, bestDistance = float.MaxValue;
        bool distant = false, covered = false, unreachable = false;
        foreach (Community town in CivUtility.Communities)
        {
            if (town == this || !town.seeded || town.Population == 0 || town.Tile.Layer != Tile.Layer
                || !CivUtility.WillingToSupply(Faction, town.Faction)) continue;
            float need = town.DailyNeed;
            if (need <= 0f || town.food >= ReliefDays * need) continue;
            float distance = Find.WorldGrid.ApproxDistanceInTiles(Tile, town.Tile);
            if (distance >= ReliefRange)
            {
                distant = true;
                continue;
            }
            float incoming = inbound[town.parent].Sum();
            float gap = ReliefDeficit(need, town.food, incoming);
            if (gap < 1f)
            {
                covered = true;
                continue;
            }
            float days = (town.food + incoming) / need;
            if (best != null && (town.hungryDays < best.hungryDays ||
                (town.hungryDays == best.hungryDays && (days > bestDays ||
                 (days == bestDays && distance >= bestDistance))))) continue;
            if (!Find.WorldReachability.CanReach(Tile, town.Tile))
            {
                unreachable = true;
                continue;
            }
            best = town;
            wanted = gap;
            bestDays = days;
            bestDistance = distance;
        }
        if (best == null)
        {
            LastRelief = new ReliefDecision(unreachable ? ReliefResult.Unreachable : covered ? ReliefResult.Covered
                : distant ? ReliefResult.OutOfRange : ReliefResult.NoTarget);
            return null;
        }
        Band band = DispatchSupply(best, spare, wanted);
        LastRelief = band == null ? new ReliefDecision(ReliefResult.NoPorters)
            : new ReliefDecision(ReliefResult.Sent, band.food, best.parent.Label);
        return band;
    }
}
