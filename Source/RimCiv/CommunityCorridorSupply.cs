using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

public partial class Community
{
    // Evaluate both legs together so the post can import for the next town even when its own stores are full.
    private void PlanCorridorSupply()
    {
        if (corridorStart?.Spawned != true || corridorEnd?.Spawned != true
            || corridorStart.Faction != Faction || corridorEnd.Faction != Faction) return;
        var ends = new[] { corridorStart.GetComponent<Community>(), corridorEnd.GetComponent<Community>() };
        if (ends.Any(c => c == null || !c.Active || !c.seeded)) return;
        Community buyer = ends.OrderBy(c => c.FoodDays - c.ReserveFoodDays).First();
        Community supplier = buyer == ends[0] ? ends[1] : ends[0];
        float demand = Mathf.Max(0f, buyer.DailyNeed * buyer.ReserveFoodDays - buyer.food);
        if (demand > 0f && SendCorridorFood(buyer, demand)) return;
        float wanted = DailyNeed * ReserveFoodDays + demand - food;
        supplier.SendCorridorFood(this, wanted);
    }

    private bool SendCorridorFood(Community recipient, float wanted)
    {
        float spare = food - DailyNeed * ReserveFoodDays;
        if (Mathf.Min(spare, wanted) < Mathf.Max(1f, recipient.DailyNeed)
            || Laborers.Count() < FeedPorters + 3 || !CooledDown(lastSupplyTick, FeedIntervalDays)
            || Tile.Layer != recipient.Tile.Layer || !Find.WorldReachability.CanReach(Tile, recipient.Tile)) return false;
        if (Find.WorldObjects.AllWorldObjects.OfType<Band>().Any(b => b.mission == BandMission.Supply
            && b.target == recipient.parent)) return false;
        Band band = DispatchSupply(recipient, spare, wanted);
        if (band == null) return false;
        band.tradeGood = band.foodDef;
        DecisionLog.Record(this, "dispatch", "Corridor", band, band.food);
        WorldStats.Add(Faction, WorldStats.SupplyFoodSent, band.food);
        CivUtility.SupplyFoodSent += band.food;
        return true;
    }
}
