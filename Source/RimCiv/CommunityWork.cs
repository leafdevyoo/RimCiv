using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// A day's labour. Workers get a budget of work ticks, the same unit plants and rock are
/// measured in, and it is spent in order of need: bring in the ripe crop, make sure people eat,
/// sow, then build and gather materials. Nothing is produced that wasn't worked for.
/// </summary>
public partial class Community
{
    /// <summary>Hours actually at the task after chores, walking and hauling; most of a pawn's day isn't field work.</summary>
    private const float WorkTicksPerDay = 6300f;
    private const float ClearLandTicksPerCell = 150f;
    private const float HuntTicksPerBody = 3000f;
    private const float FishTicksPerNutrition = 1200f;
    private const float TicksPerTree = 2800f;
    private const float HaulFactor = 3f;
    private const float FoodSpoilagePerDay = 0.002f;
    private const float OreGoalSilverPerUnit = 2f;
    private const float WinterMarginDays = 10f;
    private const float MinReserveDays = 15f;
    private const float MaxExportShare = 0.6f;
    private const float MaxSowingSurplus = 3f;
    private const int HousingBase = 8;
    private const float CapitalBuildShare = 0.5f;
    private const int HousingPerLevel = 8;

    public int level;
    public float wellbeing = 0.5f;
    public HamletPolicy policy = new HamletPolicy();
    public Stockpile stock = new Stockpile();

    private List<CropBatch> crops = new List<CropBatch>();
    private float clearedCells;
    private float wildlife = -1f;
    private float trees = -1f;
    private float buildProgress;
    private float avgFarmed;
    private float avgHunted;
    private float avgForaged;
    private float avgFished;
    private int lastHungerLetterTick = -999999;
    private int lastExpeditionTick = -999999;

    public TileProfile Land => TileProfile.Get(Tile);

    public int Housing => HousingBase + HousingPerLevel * level;

    public float Wealth => stock.MarketValue;

    public float FoodMadePerDay => avgFarmed + avgHunted + avgForaged + avgFished;

    public string FoodPerDayLabel => FoodMadePerDay.ToString("0.0");

    public string FoodBreakdown => "RimCiv.Inspect.Breakdown".Translate(avgFarmed.ToString("0.0"), avgHunted.ToString("0.0"), avgForaged.ToString("0.0"), avgFished.ToString("0.0"));

    public float SownCells => crops.Sum(c => c.cells);

    public float NextHarvestDays
    {
        get
        {
            if (crops.Count == 0 || !Land.HasCrop)
            {
                return -1f;
            }
            return Mathf.Max(0f, (1f - crops.Max(c => c.progress)) * Land.cropGrowDays);
        }
    }

    private void ExposeWork()
    {
        Scribe_Values.Look(ref level, "level");
        Scribe_Values.Look(ref wellbeing, "wellbeing", 0.5f);
        Scribe_Deep.Look(ref policy, "policy");
        Scribe_Deep.Look(ref stock, "stock");
        Scribe_Collections.Look(ref crops, "crops", LookMode.Deep);
        Scribe_Values.Look(ref clearedCells, "clearedCells");
        Scribe_Values.Look(ref wildlife, "wildlife", -1f);
        Scribe_Values.Look(ref trees, "trees", -1f);
        Scribe_Values.Look(ref buildProgress, "buildProgress");
        Scribe_Values.Look(ref avgFarmed, "avgFarmed");
        Scribe_Values.Look(ref avgHunted, "avgHunted");
        Scribe_Values.Look(ref avgForaged, "avgForaged");
        Scribe_Values.Look(ref avgFished, "avgFished");
        Scribe_Values.Look(ref lastHungerLetterTick, "lastHungerLetterTick", -999999);
        Scribe_Values.Look(ref lastExpeditionTick, "lastExpeditionTick", -999999);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            policy ??= new HamletPolicy();
            stock ??= new Stockpile();
            crops ??= new List<CropBatch>();
        }
    }

    /// <summary>The state of a settlement that has been here for years: fields sown in rotation, some stores.</summary>
    private void EstablishAsOldSettlement()
    {
        TileProfile land = Land;
        level = Mathf.Clamp(Population / HousingPerLevel, 0, MaxLevel);
        if (IsRegional)
        {
            level = Mathf.Max(level, Mathf.Min(WorldStartPreset.Current.capitalLevel - 2, MaxLevel));
        }
        if (IsCapital)
        {
            level = Mathf.Max(level, Mathf.Min(WorldStartPreset.Current.capitalLevel, MaxLevel));
            // An old capital has been fed by its towns for years; if they stop, this fades and it shrinks.
            avgImported = Mathf.Max(0f, Population - LandCapacity.Capacity(Tile, this)) * AdultNutritionPerDay;
        }
        wellbeing = 0.6f;
        wildlife = land.wildlifeMax;
        trees = land.treesMax;
        if (land.HasCrop)
        {
            float target = SownCellsWanted(land);
            clearedCells = target;
            int batches = Mathf.Max(1, Mathf.CeilToInt(land.cropGrowDays));
            for (int i = 0; i < batches; i++)
            {
                crops.Add(new CropBatch { cells = target / batches, progress = (float)i / batches });
            }
        }
        stock.Add(ThingDefOf.WoodLog, Mathf.Min(land.treesMax * TileProfile.WoodYieldPerTree * 0.05f, Population * 30f));
        if (land.stone != null)
        {
            stock.Add(land.stone, Mathf.Min(land.stoneReserve * 0.05f, Population * 30f));
        }
        food = DailyNeed * Rand.Range(10f, 30f);
    }

    public void PrepareNewSettlement()
    {
        wildlife = Land.wildlifeMax;
        trees = Land.treesMax;
    }

    private void DoDailyWork()
    {
        TileProfile land = Land;
        StoreEdibleGoods();
        if (wildlife < 0f)
        {
            PrepareNewSettlement();
        }
        wildlife = Mathf.Min(wildlife + land.wildlifeRegrowPerDay, land.wildlifeMax);
        trees = Mathf.Min(trees + land.treesRegrowPerDay, land.treesMax);
        GrowCrops(land);

        float farmed = 0f;
        float hunted = 0f;
        float foraged = 0f;
        float fished = 0f;
        List<Pawn> workers = Laborers.ToList();
        if (workers.Count > 0)
        {
            float efficiency = RimCivMod.Settings.workEfficiency * (0.8f + 0.4f * wellbeing) * (1f + 0.1f * level);
            float ticks = workers.Count * WorkTicksPerDay * efficiency;
            // Researchers spend the whole day at the bench, like a colonist assigned to research.
            float researchTicks = Researching ? ResearcherCount(workers.Count) * WorkTicksPerDay * efficiency : 0f;
            // An AI seat cannot study its way out of starvation: release bench hours as stores fall.
            // Do not change the player's hamlet policies.
            if (!IsHamlet && !Faction.IsPlayer)
                researchTicks *= Mathf.Clamp01(FoodDays / Mathf.Max(1f, ReserveFoodDays));
            if (researchTicks > 0f && !IsHamlet && !Faction.IsPlayer && WallCellsLeft > 0f
                && WallMaterial != null && stock.Count(WallMaterial) >= MaterialPerWallCell)
            {
                float risk = CivUtility.World.pressure.DefensiveRisk(Faction, Population);
                if (risk > 0f && Rand.Chance(risk))
                {
                    float budget = researchTicks * risk;
                    float remaining = budget;
                    BuildWalls(ref remaining, 1f);
                    float spent = budget - remaining;
                    researchTicks -= spent;
                    ticks -= spent;
                }
            }
            ticks -= researchTicks;
            DoResearch(researchTicks, workers);
            float plantSpeed = Mathf.Max(0.3f, 0.08f + 0.115f * AverageSkill(workers, SkillDefOf.Plants));
            float miningSpeed = Mathf.Max(0.3f, 0.04f + 0.12f * AverageSkill(workers, SkillDefOf.Mining));
            float huntSkill = 0.5f + 0.06f * AverageSkill(workers, SkillDefOf.Shooting);
            float harvestYield = Mathf.Clamp(0.6f + 0.05f * AverageSkill(workers, SkillDefOf.Plants), 0.5f, 1.1f);

            farmed = Harvest(land, ref ticks, plantSpeed, harvestYield);

            float wantedWild = Mathf.Max(0f, DailyNeed * FoodPressure() - farmed);
            if (wantedWild > 0f)
            {
                float budget = ticks * (policy.focus == SettlementFocus.Food ? 1f : 0.6f);
                float before = budget;
                hunted = Hunt(land, ref budget, huntSkill, wantedWild);
                fished = Fish(land, ref budget, wantedWild - hunted);
                foraged = Forage(land, ref budget, workers, wantedWild - hunted - fished);
                ticks -= before - budget;
            }

            Sow(land, ref ticks, plantSpeed);
            Herd(land, ref ticks);
            // Gathering would take every hour that's left, so the workshop keeps its share when it has work.
            float workshopTicks = WorkshopHasWork ? ticks * (IsCapital ? CapitalWorkshopShare : IsRegional ? RegionalWorkshopShare : TownWorkshopShare) : 0f;
            ticks -= workshopTicks;
            BuildWalls(ref ticks);
            Build(ref ticks);
            GatherMaterials(land, ref ticks, miningSpeed);
            ticks += workshopTicks;
            RunWorkshop(ref ticks);
        }

        food += farmed + hunted + foraged + fished;
        WorldStats.Add(Faction, WorldStats.FoodMade, farmed + hunted + foraged + fished);
        CivUtility.NoteRoleDay(role, farmed + hunted + foraged + fished, 0f);
        avgFarmed = Mathf.Lerp(avgFarmed, farmed, 0.1f);
        avgHunted = Mathf.Lerp(avgHunted, hunted, 0.1f);
        avgForaged = Mathf.Lerp(avgForaged, foraged, 0.1f);
        avgFished = Mathf.Lerp(avgFished, fished, 0.1f);

        food -= food * FoodSpoilagePerDay;
        AverageImports();
        UpdateWellbeing();
    }

    private static float AverageSkill(List<Pawn> workers, SkillDef skill)
    {
        float total = 0f;
        foreach (Pawn pawn in workers)
        {
            SkillRecord record = pawn.skills?.GetSkill(skill);
            if (record != null && !record.TotallyDisabled)
            {
                total += record.Level;
            }
        }
        return total / workers.Count;
    }

    /// <summary>How hard people push for food today, from the stores they have.</summary>
    private float FoodPressure()
    {
        float reserve = policy.focus == SettlementFocus.Food ? 40f : Mathf.Max(policy.reserveFoodDays, ReserveFoodDays);
        // A town that feeds the capital works for more than its own stores.
        if (!IsHamlet && ServesSeat(out _))
        {
            reserve += TributeFoodExtraDays;
        }
        if (LivingOnDeliveries)
        {
            return SpecialistFoodPressure;
        }
        if (FoodDays >= reserve)
        {
            return 0.5f;
        }
        return FoodDays < 5f ? 2f : 1.3f;
    }

    private void GrowCrops(TileProfile land)
    {
        if (crops.Count == 0)
        {
            return;
        }
        float temperature = land.TemperatureNow;
        if (temperature < -2f)
        {
            crops.Clear();
            if (IsHamlet)
            {
                Messages.Message("RimCiv.CropsFrozen".Translate(parent.Label), parent, MessageTypeDefOf.NegativeEvent);
            }
            return;
        }
        float growth = TileProfile.GrowthFactor(temperature) / land.cropGrowDays;
        foreach (CropBatch batch in crops)
        {
            batch.progress += growth;
        }
    }

    private float Harvest(TileProfile land, ref float ticks, float plantSpeed, float harvestYield)
    {
        if (!land.HasCrop)
        {
            return 0f;
        }
        float ticksPerCell = land.crop.plant.harvestWork / plantSpeed;
        float nutrition = 0f;
        for (int i = crops.Count - 1; i >= 0 && ticks > 0f; i--)
        {
            CropBatch batch = crops[i];
            if (!batch.Ripe)
            {
                continue;
            }
            float cells = Mathf.Min(batch.cells, ticks / ticksPerCell);
            batch.cells -= cells;
            ticks -= cells * ticksPerCell;
            nutrition += cells * land.nutritionPerCell * harvestYield;
            if (batch.cells <= 0.01f)
            {
                crops.RemoveAt(i);
            }
        }
        return nutrition;
    }

    private float Hunt(TileProfile land, ref float budget, float skill, float wanted)
    {
        if (wanted <= 0f || land.nutritionPerBody <= 0f)
        {
            return 0f;
        }
        float bodies = Mathf.Min(wildlife, Mathf.Min(wanted / land.nutritionPerBody, budget * skill / HuntTicksPerBody));
        wildlife -= bodies;
        budget -= bodies * HuntTicksPerBody / skill;
        return bodies * land.nutritionPerBody;
    }

    private float Fish(TileProfile land, ref float budget, float wanted)
    {
        float caught = Mathf.Min(Mathf.Max(wanted, 0f), Mathf.Min(land.fishPerDay, budget / FishTicksPerNutrition));
        budget -= caught * FishTicksPerNutrition;
        return caught;
    }

    /// <summary>Uses the rate a caravan forages at, which already accounts for skill, biome and faction.</summary>
    private float Forage(TileProfile land, ref float budget, List<Pawn> workers, float wanted)
    {
        if (wanted <= 0f || land.biome.foragedFood == null || land.TemperatureNow < 0f)
        {
            return 0f;
        }
        var (foodDef, perDay) = ForagedFoodPerDayCalculator.ForagedFoodPerDay(workers, land.biome, Faction, caravanMovingNow: false, caravanNightResting: false);
        if (foodDef == null || perDay <= 0f)
        {
            return 0f;
        }
        float perWorkerDay = perDay * foodDef.GetStatValueAbstract(StatDefOf.Nutrition) / workers.Count;
        float gathered = Mathf.Min(wanted, Mathf.Min(land.forageCapPerDay, budget / WorkTicksPerDay * perWorkerDay));
        budget -= gathered / perWorkerDay * WorkTicksPerDay;
        return gathered;
    }

    /// <summary>Stores to keep: the lean months a farming people has to get through, plus a margin, or 15 days.</summary>
    public float ReserveFoodDays => Mathf.Clamp(Land.LeanDays + WinterMarginDays, MinReserveDays, MaxStoredFoodDays - 10f);

    /// <summary>
    /// Fields big enough to eat through the growing season and fill the store for the lean one; and on rich land
    /// with room to spare, more again, to sell to places that farm poorly.
    /// </summary>
    private float SowingSurplus(TileProfile land)
    {
        float surplus = policy.focus == SettlementFocus.Food ? 1.6f : 1.2f;
        float growing = Mathf.Max(land.growingDaysPerYear, 1f);
        surplus *= Mathf.Clamp((growing + land.LeanDays) / growing, 1f, 2.5f);
        if (!IsHamlet && Population > 0)
        {
            surplus *= 1f + MaxExportShare * Mathf.Clamp01((float)Capacity / Population - 1f);
        }
        return Mathf.Min(surplus * RoleSowing, MaxSowingSurplus * RoleSowing);
    }

    private float SownCellsWanted(TileProfile land)
    {
        if (!land.HasCrop || land.nutritionPerCell <= 0f)
        {
            return 0f;
        }
        float surplus = SowingSurplus(land);
        float cells = DailyNeed * surplus * land.cropGrowDays / land.nutritionPerCell;
        return Mathf.Min(cells, land.arableCells * RoleArableShare);
    }

    private void Sow(TileProfile land, ref float ticks, float plantSpeed)
    {
        if (!land.HasCrop || !land.canSow[land.CurrentTwelfth])
        {
            return;
        }
        float missing = SownCellsWanted(land) - SownCells;
        if (missing <= 0f || ticks <= 0f)
        {
            return;
        }
        // Virgin land has to be cleared first; afterwards the field is simply replanted.
        float ticksPerCell = land.crop.plant.sowWork / plantSpeed;
        float newCells = Mathf.Max(0f, SownCells + missing - clearedCells);
        float clearTicks = newCells * ClearLandTicksPerCell;
        float budget = ticks * 0.8f;
        if (clearTicks > budget)
        {
            float cleared = budget / ClearLandTicksPerCell;
            clearedCells += cleared;
            ticks -= budget;
            return;
        }
        clearedCells += newCells;
        ticks -= clearTicks;
        budget -= clearTicks;
        float cells = Mathf.Min(missing, budget / ticksPerCell);
        if (cells > 0f)
        {
            crops.Add(new CropBatch { cells = cells });
            ticks -= cells * ticksPerCell;
        }
    }

    private float BuildCost => 200f * (level + 1);

    /// <summary>How far the next level's building work has got, for the census and the test.</summary>
    public float BuildShare => level >= MaxLevel ? 1f : buildProgress / (40000f * (level + 1));

    private float BuildingMaterials
    {
        get
        {
            float total = stock.Count(ThingDefOf.WoodLog) + stock.Count(ThingDefOf.Steel);
            if (Land.stone != null)
            {
                total += stock.Count(Land.stone);
            }
            return total;
        }
    }

    /// <summary>Kept materials turn into housing and workshops; this is what not shipping buys.</summary>
    private void Build(ref float ticks)
    {
        if (level >= MaxLevel || ticks <= 0f || BuildingMaterials < BuildCost)
        {
            return;
        }
        // A capital builds ahead of its people: room to take in migrants, and the halls its research needs.
        bool wanted = policy.focus == SettlementFocus.Development || Pulls || Population >= Housing - 1 || BuildingMaterials >= BuildCost * 2f;
        if (!wanted)
        {
            return;
        }
        float share = policy.focus == SettlementFocus.Development ? 0.8f : Pulls ? CapitalBuildShare : 0.3f;
        float spent = ticks * share;
        buildProgress += spent;
        ticks -= spent;
        if (buildProgress < 40000f * (level + 1))
        {
            return;
        }
        float remaining = BuildCost;
        foreach (ThingDef material in new[] { ThingDefOf.WoodLog, Land.stone, ThingDefOf.Steel })
        {
            if (material != null)
            {
                remaining -= stock.Take(material, remaining);
            }
        }
        buildProgress = 0f;
        level++;
        if (IsHamlet)
        {
            Messages.Message("RimCiv.LevelUp".Translate(parent.Label, level, Housing), parent, MessageTypeDefOf.PositiveEvent);
        }
    }

    private void GatherMaterials(TileProfile land, ref float ticks, float miningSpeed)
    {
        if (ticks <= 0f)
        {
            return;
        }
        float budget = policy.focus == SettlementFocus.Food ? ticks * 0.3f : ticks;
        var (woodShare, stoneShare, oreShare, roleGoal) = RoleGathering;
        float goal = Mathf.Max(BuildCost * 2f, 150f) * (policy.focus == SettlementFocus.Materials ? 4f : roleGoal);
        float gatheredValue = 0f;
        goal = Mathf.Max(goal, WallCellsLeft * MaterialPerWallCell);

        if (trees > 0f && stock.Count(ThingDefOf.WoodLog) < goal)
        {
            float cut = Mathf.Min(trees, budget * woodShare / TicksPerTree);
            trees -= cut;
            budget -= cut * TicksPerTree;
            stock.Add(ThingDefOf.WoodLog, cut * TileProfile.WoodYieldPerTree);
            WorldStats.Add(Faction, WorldStats.Wood, cut * TileProfile.WoodYieldPerTree);
            gatheredValue += cut * TileProfile.WoodYieldPerTree * ThingDefOf.WoodLog.BaseMarketValue;
        }
        if (land.stone != null && stock.Count(land.stone) < goal)
        {
            float left = land.stoneReserve - CivUtility.World.Mined(Tile, land.stone);
            float blocks = Mathf.Min(left, budget * stoneShare * miningSpeed / (19f * HaulFactor * 100f / 5f));
            if (blocks > 0f)
            {
                budget -= blocks * (19f * HaulFactor * 100f / 5f) / miningSpeed;
                stock.Add(land.stone, blocks);
                WorldStats.Add(Faction, WorldStats.Stone, blocks);
                gatheredValue += blocks * land.stone.BaseMarketValue;
                CivUtility.World.AddMined(Tile, land.stone, blocks);
            }
        }
        bool oreLeft = land.ores.Any(o => o.reserve - CivUtility.World.Mined(Tile, o.thing) >= 1f);
        // Only rank by demand when a real choice exists. Keep the existing depletion, time
        // and stock limits. A forecast shipment cannot pay a workshop bill.
        var shortages = budget > 0f && oreLeft && land.ores.Count > 1 ? WorkshopShortages() : null;
        foreach (TileProfile.OreDeposit ore in land.ores
            .OrderByDescending(o => shortages?.ContainsKey(o.thing) == true)
            .ThenByDescending(o => o.thing.BaseMarketValue))
        {
            // Stops by value, so nobody digs up a fortune in gold they have no use for.
            if (budget <= 0f || stock.Count(ore.thing) * ore.thing.BaseMarketValue >= goal * OreGoalSilverPerUnit)
            {
                continue;
            }
            float left = ore.reserve - CivUtility.World.Mined(Tile, ore.thing);
            float units = Mathf.Min(left, budget * oreShare * miningSpeed / (ore.ticksPerUnit * HaulFactor));
            if (units > 0f)
            {
                budget -= units * ore.ticksPerUnit * HaulFactor / miningSpeed;
                stock.Add(ore.thing, units);
                WorldStats.Add(Faction, WorldStats.OreValue, units * ore.thing.BaseMarketValue);
                if (shortages?.ContainsKey(ore.thing) == true)
                    DecisionLog.Record(this, "workshopMining", ore.thing.defName);
                gatheredValue += units * ore.thing.BaseMarketValue;
                CivUtility.World.AddMined(Tile, ore.thing, units);
            }
        }
        ticks = budget;
        CivUtility.NoteRoleDay(role, 0f, gatheredValue);
        if (!oreLeft && (policy.focus == SettlementFocus.Materials || role == TownRole.Mine))
        {
            SendExpedition();
        }
    }

    /// <summary>Nothing left to dig at home: a few people walk to nearby hills and carry back what they can.</summary>
    private void SendExpedition()
    {
        if (!CooledDown(lastExpeditionTick, 20f) || Laborers.Count() < 4)
        {
            return;
        }
        if (!TileFinder.TryFindPassableTileWithTraversalDistance(Tile, 2, 6, out PlanetTile site, t => TileProfile.Get(t).ores.Count > 0 && !Find.World.Impassable(t), tileFinderMode: TileFinderMode.Near))
        {
            return;
        }
        List<Pawn> miners = TakeAdults(2);
        if (miners.Count == 0)
        {
            return;
        }
        lastExpeditionTick = Find.TickManager.TicksGame;
        Band band = Band.Depart(BandMission.Expedition, miners, this, null, TakeFood(miners.Count * AdultNutritionPerDay * 10f));
        band.SetDestination(site);
    }

    private void UpdateWellbeing()
    {
        float target = 0.3f;
        target += 0.25f * Mathf.Clamp01(FoodDays / 20f);
        int foodSources = (avgFarmed > 0.1f ? 1 : 0) + (avgHunted > 0.1f ? 1 : 0) + (avgForaged > 0.1f ? 1 : 0) + (avgFished > 0.1f ? 1 : 0);
        target += foodSources >= 2 ? 0.1f : 0f;
        target += Population <= Housing ? 0.15f : -0.15f;
        target += 0.05f * level;
        target += Population > 0 ? 0.15f * Mathf.Clamp01(Wealth / Population / 150f) : 0f;
        target -= hungryDays > 0 ? 0.3f : 0f;
        wellbeing = Mathf.Lerp(wellbeing, Mathf.Clamp01(target), 0.05f);
    }

    /// <summary>A hamlet that is running out tells the player why, in time to do something about it.</summary>
    private void WarnIfStarving()
    {
        if (!IsHamlet || FoodDays >= 6f || !CooledDown(lastHungerLetterTick, 15f))
        {
            return;
        }
        float daily = avgFarmed + avgHunted + avgForaged + avgFished;
        if (daily >= DailyNeed)
        {
            return;
        }
        lastHungerLetterTick = Find.TickManager.TicksGame;
        Find.LetterStack.ReceiveLetter("RimCiv.Letter.Hunger".Translate(parent.Label),
            "RimCiv.Letter.HungerDesc".Translate(parent.Label, FoodDays.ToString("0"), daily.ToString("0.0"), DailyNeed.ToString("0.0"), Land.Describe()),
            LetterDefOf.NegativeEvent, parent);
    }

    private float SpareStapleFood
    {
        get
        {
            float nutrition = Land.StapleFood.GetStatValueAbstract(StatDefOf.Nutrition);
            return nutrition > 0f ? Mathf.Max(0f, food - DailyNeed * Mathf.Max(ReserveFoodDays, 20f)) / nutrition : 0f;
        }
    }

    /// <summary>How much of a good this place can really hand over without going hungry.</summary>
    public float Available(ThingDef def)
    {
        return stock.Count(def) + (def == Land.StapleFood ? SpareStapleFood : 0f);
    }

    public float TakeGood(ThingDef def, float wanted)
    {
        float taken = stock.Take(def, wanted);
        if (taken < wanted && def == Land.StapleFood)
        {
            float units = Mathf.Min(wanted - taken, SpareStapleFood);
            food -= units * def.GetStatValueAbstract(StatDefOf.Nutrition);
            taken += units;
        }
        return taken;
    }

    /// <summary>Takes in supplies sent by a caravan or transport pods.</summary>
    public void ReceiveSupplies(IEnumerable<Thing> things)
    {
        foreach (Thing thing in things.ToList())
        {
            if (thing is Pawn)
            {
                continue;
            }
            if (thing.def.IsNutritionGivingIngestible && thing.def.ingestible.HumanEdible)
            {
                food += thing.GetStatValue(StatDefOf.Nutrition) * thing.stackCount;
            }
            else
            {
                stock.Add(thing.def, thing.stackCount);
            }
            thing.holdingOwner?.Remove(thing);
            thing.Destroy();
        }
    }

    /// <summary>Hands the convoy what the policy allows, up to what its people can physically carry.</summary>
    private void LoadConvoy(Band band)
    {
        float capacity = band.pawns.Sum(p => MassUtility.Capacity(p));
        ThingDef staple = Land.StapleFood;
        float nutritionEach = staple.GetStatValueAbstract(StatDefOf.Nutrition);
        float massEach = staple.GetStatValueAbstract(StatDefOf.Mass);

        float spareFood = Mathf.Max(0f, food - DailyNeed * policy.reserveFoodDays);
        if (!policy.keepHome.Contains(staple) && nutritionEach > 0f)
        {
            float units = Mathf.Min(spareFood / nutritionEach, capacity * 0.5f / massEach);
            if (units >= 1f)
            {
                band.food += TakeFood(units * nutritionEach);
                band.foodDef = staple;
                capacity -= units * massEach;
            }
        }
        foreach (ThingDef def in stock.items.Keys.OrderByDescending(d => d.BaseMarketValue / Mathf.Max(d.GetStatValueAbstract(StatDefOf.Mass), 0.01f)).ToList())
        {
            // The garrison's medicine came a long way; it doesn't go back with a convoy.
            if (policy.keepHome.Contains(def) || capacity <= 0f || (def.IsMedicine && SoldierCount > 0))
            {
                continue;
            }
            float mass = Mathf.Max(def.GetStatValueAbstract(StatDefOf.Mass), 0.01f);
            float reserved = Mathf.Min(stock.Count(def), level < MaxLevel && def != ThingDefOf.Silver ? BuildCost * 0.25f : 0f);
            float units = Mathf.Min(stock.Count(def) - reserved, capacity / mass);
            if (units >= 1f)
            {
                band.cargo.Add(def, stock.Take(def, units));
                capacity -= units * mass;
            }
        }
    }

    private void SendConvoyHome()
    {
        if (!policy.shipping || !CooledDown(lastConvoyTick, policy.intervalDays) || Laborers.Count() <= policy.porters)
        {
            return;
        }
        Map home = CivUtility.NearestPlayerHome(Tile);
        if (home == null)
        {
            return;
        }
        float spareFood = food - DailyNeed * policy.reserveFoodDays;
        if (spareFood < 2f && stock.TotalCount < 20f)
        {
            return;
        }
        List<Pawn> porters = TakeAdults(policy.porters);
        if (porters.Count == 0)
        {
            return;
        }
        lastConvoyTick = Find.TickManager.TicksGame;
        Band band = Band.Depart(BandMission.Convoy, porters, this, home.Parent, 0f);
        LoadConvoy(band);
    }

    /// <summary>Whatever a settlement really has in store is on the map when it's attacked.</summary>
    public override void PostMapGenerate()
    {
        base.PostMapGenerate();
        Map map = (parent as MapParent)?.Map;
        if (map == null || !Active || IsHamlet)
        {
            return;
        }
        FreeOnto(map);
        CivUtility.World.pressure.Record(Faction, Faction.OfPlayer, 0, false);
        foreach (ThingDef def in stock.items.Keys.ToList())
        {
            int count = Mathf.FloorToInt(stock.Take(def, stock.Count(def)));
            while (count > 0)
            {
                Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
                thing.stackCount = Mathf.Min(count, def.stackLimit);
                count -= thing.stackCount;
                GenPlace.TryPlaceThing(thing, map.Center, map, ThingPlaceMode.Near);
            }
        }
    }
}
