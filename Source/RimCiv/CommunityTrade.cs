using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// Workshops and travelling merchants. What a settlement can make depends on its faction's era,
/// and everything sold was made here from materials someone gathered.
/// </summary>
public partial class Community
{
    private const int MerchantMinPopulation = 12;
    private const int MerchantMinWorkers = 8;
    private const float MerchantMinWealth = 500f;
    private const float MerchantChancePerDay = 0.05f;
    private const float MerchantCooldownDays = 30f;
    private const float MerchantRange = 40f;
    private const float PlayerMerchantRange = 60f;
    private const float ShareOfStockCarried = 0.25f;

    private int lastMerchantTick = -999999;

    private IEnumerable<ThingDef> RawMaterials => stock.items.Keys.Where(EconomyDefs.IsRaw);

    private float MaterialsValueAvailable => RawMaterials.Sum(d => stock.Count(d) * d.BaseMarketValue);

    private void SpendMaterials(float value)
    {
        foreach (ThingDef def in RawMaterials.OrderBy(d => d.BaseMarketValue))
        {
            if (value <= 0f)
            {
                break;
            }
            value -= stock.Take(def, value / def.BaseMarketValue) * def.BaseMarketValue;
        }
    }

    private const float FoodSurplusDays = 8f;
    private const float FoodTradeCooldownDays = 15f;
    private const float FoodTradeChancePerDay = 0.15f;
    private const float FoodBuyerMinWealth = 50f;
    private const int FoodTraders = 2;

    private int lastFoodTradeTick = -999999;

    /// <summary>
    /// A town with more food than its winter needs sends a couple of people to sell some to a friendly place that
    /// is short of its own winter stores, and takes back what that place makes: leather, ore, cloth, whatever it has.
    /// </summary>
    private void SendFoodTraders()
    {
        float spareDays = FoodDays - ReserveFoodDays;
        if (spareDays < FoodSurplusDays || Laborers.Count() < FoodTraders + 3 || !CooledDown(lastFoodTradeTick, FoodTradeCooldownDays)
            || !Rand.Chance(FoodTradeChancePerDay * Temperament.Of(Faction).trade))
        {
            return;
        }
        Community buyer = CivUtility.Communities
            .Where(c => c != this && !c.IsHamlet && c.seeded && !c.Faction.HostileTo(Faction) && c.FoodDays < c.ReserveFoodDays
                        && c.Wealth >= FoodBuyerMinWealth && Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile) < MerchantRange
                        && Find.WorldReachability.CanReach(Tile, c.Tile))
            .OrderBy(c => c.FoodDays)
            .FirstOrDefault();
        ThingDef staple = Land.StapleFood;
        float nutrition = staple.GetStatValueAbstract(StatDefOf.Nutrition);
        if (buyer == null || nutrition <= 0f)
        {
            return;
        }
        List<Pawn> traders = TakeAdults(FoodTraders);
        if (traders.Count == 0)
        {
            return;
        }
        lastFoodTradeTick = Find.TickManager.TicksGame;
        Band band = Band.Depart(BandMission.Merchant, traders, this, buyer.parent, 0f);
        float capacity = band.FreeCapacity;
        float units = Mathf.Floor(Mathf.Min(spareDays * DailyNeed * 0.5f / nutrition, capacity / Mathf.Max(staple.GetStatValueAbstract(StatDefOf.Mass), 0.01f)));
        if (units >= 1f)
        {
            food -= units * nutrition;
            band.cargo.Add(staple, units);
            DecisionLog.Record(this, "dispatch", "FoodTrade", band, units * nutrition);
            WorldStats.Add(Faction, WorldStats.FoodSold, units * nutrition);
        }
        WorldStats.Add(Faction, WorldStats.FoodTrades);
    }

    /// <summary>Food that came in as goods (bought, looted, left over from a trip) goes into the food store.</summary>
    private void StoreEdibleGoods()
    {
        foreach (ThingDef def in stock.items.Keys.Where(d => d.IsNutritionGivingIngestible && d.ingestible.HumanEdible && !d.IsDrug).ToList())
        {
            food += stock.Take(def, stock.Count(def)) * def.GetStatValueAbstract(StatDefOf.Nutrition);
        }
    }

    private void SendMerchants()
    {
        if (Population < MerchantMinPopulation || level < 1 || Workers.Count() < MerchantMinWorkers || Wealth < MerchantMinWealth
            || !CooledDown(lastMerchantTick, MerchantCooldownDays) || !Rand.Chance(MerchantChancePerDay * Temperament.Of(Faction).trade))
        {
            return;
        }
        WorldObject customer = PickCustomer();
        if (customer != null)
        {
            SendMerchantsTo(customer);
        }
    }

    private WorldObject PickCustomer()
    {
        var customers = CivUtility.Communities
            .Where(c => c.Faction != Faction && !c.IsHamlet && c.seeded && !c.Faction.HostileTo(Faction)
                        && Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile) < MerchantRange)
            .Select(c => (WorldObject)c.parent).ToList();
        Map home = CivUtility.NearestPlayerHome(Tile);
        if (home != null && !Faction.HostileTo(Faction.OfPlayer) && Find.WorldGrid.ApproxDistanceInTiles(Tile, home.Tile) < PlayerMerchantRange)
        {
            customers.Add(home.Parent);
        }
        return customers.Where(o => Find.WorldReachability.CanReach(Tile, o.Tile)).RandomElementWithFallback();
    }

    /// <summary>A few people leave with a share of the stores, as much as they can lift.</summary>
    public Band SendMerchantsTo(WorldObject customer)
    {
        List<Pawn> merchants = TakeAdults(Mathf.Clamp(Population / 5, 2, 4));
        if (merchants.Count == 0)
        {
            return null;
        }
        lastMerchantTick = Find.TickManager.TicksGame;
        WorldStats.Add(Faction, WorldStats.MerchantsSent);
        Band band = Band.Depart(BandMission.Merchant, merchants, this, customer, TakeFood(merchants.Count * AdultNutritionPerDay * 10f));
        float capacity = merchants.Sum(p => MassUtility.Capacity(p));
        foreach (ThingDef def in stock.items.Keys.OrderByDescending(d => d.BaseMarketValue / Mathf.Max(d.GetStatValueAbstract(StatDefOf.Mass), 0.01f)).ToList())
        {
            float mass = Mathf.Max(def.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
            float units = Mathf.Floor(Mathf.Min(stock.Count(def) * ShareOfStockCarried, capacity / mass));
            if (units >= 1f)
            {
                band.cargo.Add(def, stock.Take(def, units));
                capacity -= units * mass;
            }
        }
        return band;
    }

    /// <summary>Two AI settlements swap goods of equal value, and the less advanced learns a little from the meeting.</summary>
    public void BarterWith(Stockpile merchantGoods, Faction merchantFaction)
    {
        float before = merchantGoods.MarketValue;
        merchantGoods.MoveShareTo(stock, 0.5f);
        float owed = before - merchantGoods.MarketValue;
        WorldStats.Add(merchantFaction, WorldStats.BarterValue, owed);
        foreach (ThingDef def in stock.items.Keys.OrderByDescending(d => d.BaseMarketValue).ToList())
        {
            if (owed <= 0f)
            {
                break;
            }
            float taken = stock.Take(def, Mathf.Min(stock.Count(def) * 0.5f, owed / def.BaseMarketValue));
            merchantGoods.Add(def, taken);
            owed -= taken * def.BaseMarketValue;
        }
        CivUtility.World.LearnFromContact(Faction, merchantFaction);
    }

    /// <summary>Whoever comes back from a map hands over what they carry: a merchant's takings, a raider's loot.</summary>
    public void ReceiveReturning(Pawn pawn, bool merchant)
    {
        if (pawn.inventory == null)
        {
            return;
        }
        foreach (Thing thing in pawn.inventory.innerContainer.ToList())
        {
            stock.Add(thing.def, thing.stackCount);
        }
        pawn.inventory.DestroyAll();
        if (merchant)
        {
            pawn.mindState.wantsToTradeWithColony = false;
            CivUtility.World.Chronicle("RimCiv.Chronicle.MerchantBack".Translate(pawn.LabelShort, parent.Label));
        }
    }

    private void ExposeTrade()
    {
        Scribe_Values.Look(ref lastMerchantTick, "lastMerchantTick", -999999);
        Scribe_Values.Look(ref lastFoodTradeTick, "lastFoodTradeTick", -999999);
        Scribe_Defs.Look(ref workshopJob, "workshopJob");
        Scribe_Values.Look(ref workshopProgress, "workshopProgress");
        Scribe_Values.Look(ref workshopBatch, "workshopBatch", 1);
        Scribe_Values.Look(ref workshopWork, "workshopWork");
        if (Scribe.mode == LoadSaveMode.PostLoadInit && workshopJob == null)
        {
            workshopProgress = workshopWork = 0f;
            workshopBatch = 1;
        }
    }
}

/// <summary>Goods a workshop made, as opposed to raw materials.</summary>
public static class TechGoods
{
    public static List<ThingDef> For(TechLevel tech) => Workshop.Catalogue(tech);

    public static bool IsManufactured(ThingDef def) => EconomyDefs.IsManufactured(def);
}
