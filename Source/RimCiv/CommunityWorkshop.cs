using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// What a settlement can make, and what it costs. Any village can make what a village smith or weaver
/// makes: bows, clubs, spears, simple clothes, herbal medicine. Firearms, armour, flak and components
/// need a capital's workshops and the faction's era. Everything costs its real recipe from the game's
/// defs, so a capital making rifles needs the steel and components its towns send in.
/// </summary>
public static class Workshop
{
    private const float MinTicksPerUnit = 500f;
    private const float FallbackMaterialShare = 0.5f;
    private const float ArmorSharpAt = 0.3f;

    private static readonly Dictionary<TechLevel, List<ThingDef>> catalogue = new Dictionary<TechLevel, List<ThingDef>>();

    public static bool IsArmor(ThingDef def)
    {
        return def.IsApparel && def.apparel.developmentalStageFilter.Has(DevelopmentalStage.Adult)
               && def.GetStatValueAbstract(StatDefOf.ArmorRating_Sharp, GenStuff.DefaultStuffFor(def)) >= ArmorSharpAt;
    }

    /// <summary>What a village workshop can turn out: old-world goods, no armour.</summary>
    public static bool Simple(ThingDef def) => def.techLevel <= TechLevel.Medieval && !IsArmor(def);

    private static IEnumerable<ThingDef> Basics(TechLevel tech)
    {
        yield return ThingDefOf.MedicineHerbal;
        if (tech >= TechLevel.Medieval)
        {
            yield return ThingDefOf.Cloth;
            yield return ThingDefOf.Beer;
        }
        if (tech >= TechLevel.Industrial)
        {
            yield return ThingDefOf.MedicineIndustrial;
            yield return ThingDefOf.ComponentIndustrial;
        }
        if (tech >= TechLevel.Spacer)
        {
            yield return ThingDefOf.ComponentSpacer;
        }
    }

    /// <summary>Everything an era knows how to make: its basics, weapons and clothing, read from the defs so modded gear takes part.</summary>
    public static List<ThingDef> Catalogue(TechLevel tech)
    {
        if (!catalogue.TryGetValue(tech, out List<ThingDef> goods))
        {
            goods = Basics(tech).ToList();
            goods.AddRange(DefDatabase<ThingDef>.AllDefsListForReading.Where(d =>
                (Arms.IsArm(d) || d.IsApparel) && d.tradeability != Tradeability.None && d.BaseMarketValue > 0f
                && d.techLevel != TechLevel.Undefined && d.techLevel <= tech && !d.destroyOnDrop
                && (d.costList != null || d.MadeFromStuff)));
            catalogue[tech] = goods;
        }
        return goods;
    }

    public static bool CanMake(Community place, ThingDef def) => place.IsSeat || Simple(def);

    public static float TicksPerUnit(ThingDef def) => Mathf.Max(def.GetStatValueAbstract(StatDefOf.WorkToMake), MinTicksPerUnit);

    /// <summary>The best stuff in store this item can be made of, or null if it takes none.</summary>
    public static ThingDef StuffFor(ThingDef def, Stockpile stock)
    {
        if (!def.MadeFromStuff)
        {
            return null;
        }
        return stock.items.Keys
            .Where(s => s.IsStuff && s.stuffProps.CanMake(def) && stock.Count(s) >= def.CostStuffCount)
            .OrderByDescending(s => s.BaseMarketValue)
            .FirstOrDefault();
    }

    /// <summary>Whether the store holds one unit's recipe. Goods with no recipe (cloth, beer) cost raw materials by value.</summary>
    public static bool Affordable(ThingDef def, Stockpile stock, float rawValue)
    {
        if (def.MadeFromStuff && StuffFor(def, stock) == null)
        {
            return false;
        }
        if (def.costList != null)
        {
            return def.costList.All(c => stock.Count(c.thingDef) >= c.count);
        }
        return def.MadeFromStuff || rawValue >= def.BaseMarketValue * FallbackMaterialShare;
    }

    /// <summary>Takes one unit's recipe out of the store.</summary>
    public static void Pay(ThingDef def, Stockpile stock, System.Action<float> payByValue)
    {
        ThingDef stuff = StuffFor(def, stock);
        if (stuff != null)
        {
            stock.Take(stuff, def.CostStuffCount);
        }
        if (def.costList != null)
        {
            foreach (ThingDefCountClass cost in def.costList)
            {
                stock.Take(cost.thingDef, cost.count);
            }
        }
        else if (!def.MadeFromStuff)
        {
            payByValue(def.BaseMarketValue * FallbackMaterialShare);
        }
    }
}

public partial class Community
{
    private const int MaxUnitsPerDay = 10;
    private const float OutdatedShare = 0.5f;
    private const float TownWorkshopShare = 0.15f;
    private const float CapitalWorkshopShare = 0.4f;
    private const float RegionalWorkshopShare = 0.3f;

    /// <summary>A job under way, or room for more goods: worth keeping hands at the bench.</summary>
    private bool WorkshopHasWork => !IsHamlet && (workshopJob != null || IsSeat || WorkshopGoodsValue < Population * WorkshopGoodsValuePerPerson);
    private const float WorkshopGoodsValuePerPerson = 200f;

    private ThingDef workshopJob;
    private float workshopProgress;
    private bool armorTurn;

    public ThingDef WorkshopJob => workshopJob;

    public float WorkshopShare => workshopJob == null ? 0f : workshopProgress / Workshop.TicksPerUnit(workshopJob);

    public float WorkshopTicksToday;

    private float WorkshopGoodsValue => stock.items.Where(i => TechGoods.IsManufactured(i.Key)).Sum(i => i.Key.BaseMarketValue * i.Value);

    private int WeaponsInStore => Mathf.FloorToInt(stock.items.Where(i => Arms.IsArm(i.Key)).Sum(i => i.Value));

    private int ArmorInStore => Mathf.FloorToInt(stock.items.Where(i => Workshop.IsArmor(i.Key)).Sum(i => i.Value));

    /// <summary>People this workshop arms: the capital equips the whole faction, a town only its own.</summary>
    private IEnumerable<Pawn> Supplied => IsCapital ? CivUtility.Communities.Where(c => c.Faction == Faction && !c.IsHamlet).SelectMany(c => c.residents)
        : IsRegional ? CivUtility.Communities.Where(c => c.Faction == Faction && !c.IsHamlet && !c.IsCapital && Find.WorldGrid.ApproxDistanceInTiles(c.Tile, Tile) <= PullRange).SelectMany(c => c.residents)
        : residents;

    /// <summary>
    /// The workshop takes whatever work is left in the day. A job's recipe is paid when it starts and
    /// the work carries over, so a rifle that takes days of labour still gets finished.
    /// </summary>
    private void RunWorkshop(ref float ticks)
    {
        if (IsHamlet || ticks <= 0f)
        {
            return;
        }
        float scale = WorkshopScale;
        float budget = ticks * scale;
        WorkshopTicksToday = budget;
        ticks = 0f;
        List<Pawn> supplied = null;
        int unarmedNeeded = 0;
        int upgradesNeeded = 0;
        int armorNeeded = 0;
        for (int made = 0; made < MaxUnitsPerDay && budget > 0f; )
        {
            if (workshopJob == null)
            {
                if (supplied == null)
                {
                    supplied = Supplied.ToList();
                    // Weapons far behind what this workshop can make are worth replacing: bows give way to rifles.
                    ThingDef best = Workshop.Catalogue(CivUtility.World.TechOf(Faction)).Where(d => Arms.IsArm(d) && Workshop.CanMake(this, d)).MaxByWithFallback(Arms.Value);
                    float outdatedBelow = best == null ? 0f : Arms.Value(best) * OutdatedShare;
                    int outdated = supplied.Count(p => Arms.CanBearArms(p) && p.equipment.Primary != null && Arms.Carried(p) < outdatedBelow);
                    int unarmed = Arms.Unarmed(supplied);
                    unarmedNeeded = unarmed - WeaponsInStore;
                    upgradesNeeded = outdated - Mathf.Max(0, WeaponsInStore - unarmed);
                    armorNeeded = IsSeat ? supplied.Count(p => Arms.CanBearArms(p) && !Arms.HasArmor(p)) - ArmorInStore : 0;
                }
                workshopJob = ChooseJob(ref unarmedNeeded, ref upgradesNeeded, ref armorNeeded);
                if (workshopJob == null)
                {
                    break;
                }
                Workshop.Pay(workshopJob, stock, SpendMaterials);
                workshopProgress = 0f;
            }
            float left = Workshop.TicksPerUnit(workshopJob) - workshopProgress;
            if (budget < left)
            {
                workshopProgress += budget;
                budget = 0f;
                break;
            }
            budget -= left;
            Finish(workshopJob);
            workshopJob = null;
            made++;
        }
        ticks = budget / scale;
    }

    /// <summary>For the test: a day at the bench with the given hours, returning what came out.</summary>
    public List<ThingDef> WorkshopDayForTest(float ticks)
    {
        var before = stock.items.ToDictionary(i => i.Key, i => i.Value);
        workshopJob = null;
        RunWorkshop(ref ticks);
        var made = new List<ThingDef>();
        foreach (var item in stock.items.Where(i => TechGoods.IsManufactured(i.Key)))
        {
            int added = Mathf.RoundToInt(item.Value - (before.TryGetValue(item.Key, out float was) ? was : 0f));
            for (int i = 0; i < added; i++)
            {
                made.Add(item.Key);
            }
        }
        return made;
    }

    /// <summary>
    /// Weapons for the unarmed first. Then replacing outdated weapons and armouring fighters (capitals only) take
    /// turns, so a new era doesn't leave everyone with a new rifle and no armour. Then trade goods.
    /// </summary>
    private ThingDef ChooseJob(ref int unarmedNeeded, ref int upgradesNeeded, ref int armorNeeded)
    {
        float rawValue = MaterialsValueAvailable;
        List<ThingDef> affordable = Workshop.Catalogue(CivUtility.World.TechOf(Faction))
            .Where(d => Workshop.CanMake(this, d) && Workshop.Affordable(d, stock, rawValue))
            .ToList();
        bool weapons = affordable.Any(Arms.IsArm);
        bool armor = armorNeeded > 0 && affordable.Any(Workshop.IsArmor);
        if (unarmedNeeded > 0 && weapons)
        {
            unarmedNeeded--;
            return affordable.Where(Arms.IsArm).MaxBy(Arms.Value);
        }
        bool upgrade = upgradesNeeded > 0 && weapons;
        if (upgrade && (!armor || !armorTurn))
        {
            upgradesNeeded--;
            armorTurn = true;
            return affordable.Where(Arms.IsArm).MaxBy(Arms.Value);
        }
        if (armor)
        {
            armorNeeded--;
            armorTurn = false;
            return affordable.Where(Workshop.IsArmor).MaxBy(d => d.BaseMarketValue);
        }
        if (WorkshopGoodsValue < Population * WorkshopGoodsValuePerPerson && affordable.TryRandomElementByWeight(d => d.BaseMarketValue, out ThingDef good))
        {
            return good;
        }
        return null;
    }

    private void Finish(ThingDef product)
    {
        WorldStats.Add(Faction, WorldStats.ItemsMade);
        WorldStats.Add(Faction, WorldStats.ItemsValue, product.BaseMarketValue);
        if (Arms.IsArm(product) && product.techLevel >= TechLevel.Industrial)
        {
            WorldStats.Add(Faction, WorldStats.Firearms);
        }
        if (Workshop.IsArmor(product))
        {
            WorldStats.Add(Faction, WorldStats.ArmorMade);
        }
        stock.Add(product, 1f);
        CivUtility.GoodsMade++;
        if (!Workshop.CanMake(this, product) || product.techLevel > CivUtility.World.TechOf(Faction))
        {
            CivUtility.MadeAgainstRules++;
        }
        if (Arms.IsArm(product) && product.techLevel >= TechLevel.Industrial)
        {
            CivUtility.FirearmsMade++;
        }
        if (Workshop.IsArmor(product))
        {
            CivUtility.ArmorMade++;
        }
    }
}
