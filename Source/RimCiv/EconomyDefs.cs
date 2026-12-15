using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimCiv;

// Built after the game has applied inheritance and mod patches. Keep the original definition
// order because it breaks crop ties and determines the seeded random rolls for ore deposits.
internal static class EconomyDefs
{
    internal static readonly List<ThingDef> Crops = new List<ThingDef>();
    internal static readonly List<ThingDef> Deposits = new List<ThingDef>();
    private static readonly HashSet<ThingDef> mined = new HashSet<ThingDef>();
    private static readonly HashSet<ThingDef> manufactured = new HashSet<ThingDef>();
    private static readonly HashSet<ThingDef> raw = new HashSet<ThingDef>();

    static EconomyDefs()
    {
        var defs = DefDatabase<ThingDef>.AllDefsListForReading;
        foreach (ThingDef d in defs)
        {
            if (d.plant != null && CropExclusion(d.plant) == null) Crops.Add(d);
            if (d.building?.isResourceRock == true && d.building.mineableThing != null &&
                d.building.mineableScatterCommonality > 0f && d.building.mineableYield > 0)
            {
                Deposits.Add(d);
                mined.Add(d.building.mineableThing);
            }
        }
        // Products of even unsupported processes must never become generic workshop currency.
        var products = new HashSet<ThingDef>();
        foreach (RecipeDef recipe in DefDatabase<RecipeDef>.AllDefsListForReading)
            if (recipe.products != null)
                foreach (ThingDefCountClass product in recipe.products)
                    if (product?.thingDef != null) products.Add(product.thingDef);

        foreach (ThingDef d in defs)
        {
            if (d.category != ThingCategory.Item || d == ThingDefOf.Silver) continue;
            bool basic = (d.IsWeapon && d != ThingDefOf.WoodLog) || d.IsApparel || d.IsMedicine || d == ThingDefOf.Cloth ||
                d == ThingDefOf.Beer || d == ThingDefOf.ComponentIndustrial || d == ThingDefOf.ComponentSpacer;
            // Some mined materials can also be recovered by smelting or recycling.
            bool natural = d == ThingDefOf.WoodLog || (mined.Contains(d) && d.IsMetal) ||
                d.IsStuff && d.stuffProps.categories?.Contains(StuffCategoryDefOf.Stony) == true;
            if (basic || (!natural && (products.Contains(d) || d.recipeMaker != null || d.costList?.Count > 0)))
                manufactured.Add(d);
            else if ((natural || mined.Contains(d) || d.IsLeather) && d.ingestible == null && !d.MadeFromStuff && d.BaseMarketValue > 0f &&
                     d.BaseMarketValue < float.PositiveInfinity && d.tradeability != Tradeability.None)
                raw.Add(d);
        }
    }

    internal static bool IsOre(ThingDef d) => mined.Contains(d) && d != ThingDefOf.Silver;
    internal static bool IsRaw(ThingDef d) => raw.Contains(d);
    internal static bool IsManufactured(ThingDef d) => manufactured.Contains(d);

    internal static string CropExclusion(PlantProperties plant)
    {
        var food = plant.harvestedThingDef;
        if (food == null) return "noHarvest";
        if (plant.IsTree) return "tree";
        if (!plant.Sowable || plant.sowTags?.Contains("Ground") != true) return "notGroundSown";
        if (plant.harvestAfterGrowth > 0f) return "regrowth";
        if (!food.IsNutritionGivingIngestible || !food.ingestible.HumanEdible) return "notHumanFood";
        return null;
    }

    internal static bool HerdCandidate(RaceProperties race, bool pasture) =>
        race.packAnimal || (pasture && race.herdAnimal && race.Eats(FoodTypeFlags.Plant));
}
