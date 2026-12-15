using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimCiv;

/// <summary>One conventional bill the abstract workshop can represent without creating thing instances.</summary>
internal sealed class WorkshopRecipe
{
    internal readonly RecipeDef Source;
    internal readonly ThingDef Product;
    internal readonly int Batch;
    internal readonly float Work;
    internal readonly TechLevel Era;
    internal readonly Dictionary<ThingDef, int> Inputs = new Dictionary<ThingDef, int>();

    private WorkshopRecipe(RecipeDef recipe, ThingDefCountClass output, float work, TechLevel era)
    {
        Source = recipe;
        Product = output.thingDef;
        Batch = output.count;
        Work = work;
        Era = era;
    }

    internal bool AllowedAt(Community place, TechLevel era) =>
        Era <= era && (place.IsSeat || Era <= TechLevel.Medieval);

    internal bool Skilled(Community place) => place.Laborers.Any(p =>
        (Source.workSkill == null || p.skills?.GetSkill(Source.workSkill)?.TotallyDisabled == false) &&
        (Source.requiredGiverWorkType == null || !p.WorkTypeIsDisabled(Source.requiredGiverWorkType)) &&
        Source.PawnSatisfiesSkillRequirements(p));

    internal bool Affordable(Stockpile stock) => Inputs.All(i => stock.Count(i.Key) >= i.Value);

    internal bool TryPay(Stockpile stock)
    {
        if (!Affordable(stock)) return false;
        foreach (var input in Inputs) stock.Take(input.Key, input.Value);
        return true;
    }

    // RimCiv tracks eras and abstract workshops, not the player's research or individual buildings.
    // Require a standard bench. Complex machinery and mod-specific processes need their own adapter.
    private static readonly HashSet<string> benches = new HashSet<string>
    {
        "CraftingSpot", "TableStonecutter", "HandTailoringBench", "ElectricTailoringBench",
        "FueledSmithy", "ElectricSmithy", "TableMachining", "FabricationBench", "ElectricSmelter",
        "DrugLab", "BiofuelRefinery", "TableSculpting"
    };

    private static TechLevel RequiredEra(RecipeDef recipe, ThingDef product)
    {
        var era = product.techLevel;
        if (product == ThingDefOf.ComponentSpacer) Require(TechLevel.Spacer);
        if (product == ThingDefOf.ComponentIndustrial || product == ThingDefOf.MedicineIndustrial)
            Require(TechLevel.Industrial);
        void Require(TechLevel level) { if (level > era) era = level; }
        if (recipe.researchPrerequisite != null) Require(recipe.researchPrerequisite.techLevel);
        if (recipe.researchPrerequisites != null)
            foreach (var research in recipe.researchPrerequisites) Require(research.techLevel);
        var minimum = TechLevel.Undefined;
        foreach (var table in recipe.AllRecipeUsers.Where(t => t.IsWorkTable && benches.Contains(t.defName)))
        {
            if (recipe.workTableEfficiencyStat != null &&
                table.GetStatValueAbstract(recipe.workTableEfficiencyStat) != 1f) continue;
            TechLevel level = table.techLevel;
            if (table.researchPrerequisites != null)
                foreach (var research in table.researchPrerequisites)
                    if (research.techLevel > level) level = research.techLevel;
            if (level == TechLevel.Undefined) level = TechLevel.Neolithic;
            if (minimum == TechLevel.Undefined || level < minimum) minimum = level;
        }
        if (minimum == TechLevel.Undefined) return minimum;
        Require(minimum);
        return era;
    }

    private static bool Stockable(ThingDef d) => d != null && d.category == ThingCategory.Item &&
        d.stackLimit > 1 && !d.MadeFromStuff && !d.destroyOnDrop && !d.IsApparel &&
        (!d.IsWeapon || d == ThingDefOf.WoodLog) && !d.IsDrug && !d.IsNutritionGivingIngestible &&
        (d.thingClass == typeof(Thing) || d.thingClass == typeof(ThingWithComps) || d.thingClass == typeof(Medicine)) &&
        d.tradeability != Tradeability.None && d.BaseMarketValue > 0f && d.BaseMarketValue < float.PositiveInfinity;

    private static readonly Dictionary<RecipeDef, string> results = new Dictionary<RecipeDef, string>();
    internal static readonly Dictionary<ThingDef, List<WorkshopRecipe>> ByProduct = new Dictionary<ThingDef, List<WorkshopRecipe>>();

    static WorkshopRecipe()
    {
        foreach (var r in DefDatabase<RecipeDef>.AllDefsListForReading)
        {
            if (r.products == null || r.products.Count == 0) continue;
            try
            {
                results[r] = Inspect(r, out WorkshopRecipe plan);
                if (plan == null) continue;
                if (!ByProduct.TryGetValue(plan.Product, out var options))
                    ByProduct.Add(plan.Product, options = new List<WorkshopRecipe>());
                options.Add(plan);
            }
            catch (Exception ex) { results[r] = "unresolved-" + ex.GetType().Name; }
        }
    }

    internal static string Classification(RecipeDef r) => results[r];

    internal static string Detail(RecipeDef r)
    {
        string outputs = string.Join("+", r.products.Select(p => p?.count + " " + p?.thingDef?.defName));
        if (results[r] != "candidate") return outputs;
        var plan = ByProduct[r.products[0].thingDef].First(p => p.Source == r);
        string inputs = string.Join("+", plan.Inputs.Select(i => i.Value + " " + i.Key.defName));
        return FormattableString.Invariant($"{inputs} -> {outputs} / {plan.Era} / {plan.Work} ticks");
    }

    private static string Inspect(RecipeDef r, out WorkshopRecipe plan)
    {
        plan = null;
        if (r.products?.Count != 1 || r.specialProducts?.Count > 0) return "multipleOrSpecial";
        var output = r.products[0];
        ThingDef product = output.thingDef;
        if (product.IsApparel || product.IsWeapon) return "equipmentPath";
        if (!Stockable(product) || product == ThingDefOf.Silver || EconomyDefs.IsRaw(product) ||
            !EconomyDefs.IsManufactured(product) || output.count <= 0 || output.count > product.stackLimit)
            return "unsupportedProduct";
        if (r.GetType() != typeof(RecipeDef) || product.GetType() != typeof(ThingDef)) return "customDef";
        if (product.comps?.Any(c => c.compClass != typeof(CompForbiddable)) == true)
            return "statefulProduct";
        if (r.workerClass != typeof(RecipeWorker) || r.IsSurgery || r.productHasIngredientStuff ||
            r.ignoreIngredientCountTakeEntireStacks || r.forceHiddenSpecialFilters?.Count > 0 ||
            r.IngredientValueGetter.GetType() != typeof(IngredientValueGetter_Volume) ||
            r.efficiencyStat != null || (r.workTableEfficiencyStat != null && r.workTableEfficiencyStat != StatDefOf.WorkTableEfficiencyFactor)) return "specialProcess";
        if (r.mechanitorOnlyRecipe || r.mechResurrection || r.fromIdeoBuildingPreceptOnly ||
            r.factionPrerequisiteTags?.Count > 0 || r.memePrerequisitesAny?.Count > 0)
            return "restricted";
        if (r.ingredients == null || r.ingredients.Count == 0) return "noCost";
        var era = RequiredEra(r, product);
        if (era == TechLevel.Undefined) return "unsupportedBench";
        float work = r.workAmount > 0f ? r.workAmount : r.WorkAmountForStuff(null);
        if (!(work > 0f && work < float.PositiveInfinity)) return "invalidWork";
        var candidate = new WorkshopRecipe(r, output, work, era);
        foreach (var part in r.ingredients)
        {
            if (!part.IsFixedIngredient || part.filter.AllowedDefCount != 1) return "variableIngredient";
            ThingDef d = part.FixedIngredient;
            if (d == product) return "selfInput";
            if (!Stockable(d)) return "unsupportedInput-" + d?.defName;
            if (r.fixedIngredientFilter?.AllowedDefCount > 0 && !r.fixedIngredientFilter.Allows(d))
                return "blockedInput-" + d.defName;
            float amount = part.GetBaseCount();
            if (!(amount > 0f && amount < int.MaxValue)) return "invalidCost";
            int count = part.CountRequiredOfFor(d, r, null);
            // Volume costs may be fractional even for an integral stack (e.g. 0.3 volume of gold).
            if (count <= 0 || Math.Abs(count * d.VolumePerUnit - amount) > 0.0001f) return "variableCost";
            candidate.Inputs.TryGetValue(d, out int used);
            candidate.Inputs[d] = checked(used + count);
        }
        plan = candidate;
        return "candidate";
    }
}
