using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// What a world tile really offers, worked out from the same defs and formulas the game uses
/// on a map: crops from their ThingDefs, wildlife from WildAnimalSpawner's numbers, soil from the
/// biome's terrain list, ore from the hilliness and the lump scatter. Mods that add crops,
/// biomes or ores are picked up automatically.
/// </summary>
public class TileProfile
{
    private const int MapCells = 62500;
    private const float MinCropFertility = 0.5f;
    private const float FertilityNoiseCentre = 0.5f;
    private const float FertilityNoiseSpread = 0.16f;
    private const float HuntableShare = 0.5f;
    private const float FarmedShareOfArable = 0.03f;
    private const float WildlifeBodyPerDensity = 6.25f;
    private const float WildlifeBodyRegrowPerDensity = 1.33f;
    private const float ForageCapPerPlantDensity = 12f;
    private const float WoodPerTree = 25f;
    private const float BlocksPerRockCell = 5f;
    private const int OreLumpsPerMap = 30;

    private static readonly Dictionary<int, TileProfile> cache = new Dictionary<int, TileProfile>();
    private static World cachedWorld;

    public PlanetTile tile;
    public BiomeDef biome;
    public readonly float[] temperatures = new float[12];
    public readonly bool[] canSow = new bool[12];

    public float fertility;
    public float arableCells;
    public float moisture;
    public ThingDef crop;
    public ThingDef cropFood;
    public float cropGrowDays;
    public float nutritionPerCell;
    public float growingDaysPerYear;

    /// <summary>Days a year when nothing grows: what a farming people must have in store before winter.</summary>
    public float LeanDays => HasCrop ? UnityEngine.Mathf.Max(0f, GenDate.DaysPerYear - growingDaysPerYear) : 0f;

    public float wildlifeMax;
    public float wildlifeRegrowPerDay;
    public float nutritionPerBody;
    public float forageCapPerDay;
    public float fishPerDay;
    public float treesMax;
    public float treesRegrowPerDay;
    public ThingDef stone;
    public float stoneReserve;
    public readonly List<OreDeposit> ores = new List<OreDeposit>();

    public float rockShare;
    public int capacity;

    public struct OreDeposit
    {
        public ThingDef thing;
        public float reserve;
        public float ticksPerUnit;
    }

    public static TileProfile Get(PlanetTile tile)
    {
        if (cachedWorld != Find.World)
        {
            cache.Clear();
            cachedWorld = Find.World;
        }
        if (!cache.TryGetValue(tile.tileId, out TileProfile profile))
        {
            profile = new TileProfile(tile);
            cache[tile.tileId] = profile;
        }
        return profile;
    }

    /// <summary>The food the settlement ships and stores: the crop if it can grow one.</summary>
    public ThingDef StapleFood => cropFood ?? biome.foragedFood ?? ThingDefOf.Pemmican;

    public bool HasCrop => crop != null;

    public int CurrentTwelfth => (int)GenDate.Twelfth(Find.TickManager.TicksAbs, Find.WorldGrid.LongLatOf(tile).x);

    public float TemperatureNow => temperatures[CurrentTwelfth];

    /// <summary>Same curve as Plant.GrowthRateFactor_Temperature.</summary>
    public static float GrowthFactor(float temperature)
    {
        if (temperature <= 0f || temperature >= 58f)
        {
            return 0f;
        }
        if (temperature < 6f)
        {
            return temperature / 6f;
        }
        return temperature > 42f ? (58f - temperature) / 16f : 1f;
    }

    private TileProfile(PlanetTile tile)
    {
        this.tile = tile;
        Tile data = Find.WorldGrid[tile];
        biome = data.PrimaryBiome;
        for (int i = 0; i < 12; i++)
        {
            temperatures[i] = GenTemperature.AverageTemperatureAtTileForTwelfth(tile, (Twelfth)i);
            growingDaysPerYear += GrowthFactor(temperatures[i]) * GenDate.DaysPerTwelfth;
        }
        rockShare = RockShare(data.hilliness);
        moisture = Mathf.Clamp01(data.rainfall / 1400f);
        ReadSoil();
        PickCrop();
        ReadWildFood(data);
        ReadMaterials();
        capacity = ComputeCapacity();
    }

    private static float RockShare(Hilliness hilliness)
    {
        switch (hilliness)
        {
            case Hilliness.SmallHills: return 0.08f;
            case Hilliness.LargeHills: return 0.25f;
            case Hilliness.Mountainous: return 0.5f;
            case Hilliness.Impassable: return 0.7f;
            default: return 0.02f;
        }
    }

    /// <summary>Walks the biome's fertility-to-terrain list to see how much of the land can be planted.</summary>
    private void ReadSoil()
    {
        List<TerrainThreshold> thresholds = biome.terrainsByFertility;
        if (thresholds.NullOrEmpty())
        {
            fertility = 1f;
            arableCells = MapCells * (1f - rockShare) * Mathf.Clamp01(biome.plantDensity * 2f);
            return;
        }
        // GenStep_ElevationFertility feeds these thresholds Perlin noise scaled to centre on 0.5,
        // so the extremes are rare: desert soil only shows up above 0.8, on a few percent of the map.
        float allWeight = 0f;
        float arableWeight = 0f;
        float total = 0f;
        for (float value = 0f; value <= 1f; value += 0.025f)
        {
            float deviation = (value - FertilityNoiseCentre) / FertilityNoiseSpread;
            float weight = Mathf.Exp(-0.5f * deviation * deviation);
            TerrainDef terrain = TerrainThreshold.TerrainAtValue(thresholds, value);
            allWeight += weight;
            if (terrain != null && terrain.fertility >= MinCropFertility)
            {
                arableWeight += weight;
                total += terrain.fertility * weight;
            }
        }
        fertility = arableWeight > 0f ? total / arableWeight : 0f;
        arableCells = MapCells * (1f - rockShare) * arableWeight / allWeight;
    }

    private void PickCrop()
    {
        if (arableCells <= 0f || fertility <= 0f)
        {
            return;
        }
        float bestPerDay = 0f;
        foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            PlantProperties plant = def.plant;
            ThingDef food = plant?.harvestedThingDef;
            if (food == null || plant.IsTree || !plant.Sowable || !plant.sowTags.Contains("Ground") || plant.harvestAfterGrowth > 0f
                || plant.fertilityMin > fertility || !food.IsNutritionGivingIngestible || !food.ingestible.HumanEdible)
            {
                continue;
            }
            float rate = fertility * plant.fertilitySensitivity + (1f - plant.fertilitySensitivity);
            float days = plant.growDays / Mathf.Max(rate, 0.05f);
            if (days > growingDaysPerYear)
            {
                continue;
            }
            float nutrition = plant.harvestYield * food.GetStatValueAbstract(StatDefOf.Nutrition);
            if (nutrition / days > bestPerDay)
            {
                bestPerDay = nutrition / days;
                crop = def;
                cropFood = food;
                cropGrowDays = days;
                nutritionPerCell = nutrition * moisture;
            }
        }
        if (crop != null)
        {
            WorkOutSowingCalendar();
        }
    }

    /// <summary>A crop sown this month only counts if it can ripen before a frost kills it.</summary>
    private void WorkOutSowingCalendar()
    {
        for (int start = 0; start < 12; start++)
        {
            float grown = 0f;
            for (int offset = 0; offset < 12 && grown < cropGrowDays; offset++)
            {
                float temperature = temperatures[(start + offset) % 12];
                if (temperature < -2f)
                {
                    break;
                }
                grown += GrowthFactor(temperature) * GenDate.DaysPerTwelfth;
            }
            canSow[start] = grown >= cropGrowDays && GrowthFactor(temperatures[start]) > 0f;
        }
    }

    private void ReadWildFood(Tile data)
    {
        float density = data.AnimalDensity;
        wildlifeMax = WildlifeBodyPerDensity * density * HuntableShare;
        float meat = 0f;
        float body = 0f;
        float weight = 0f;
        foreach (PawnKindDef kind in biome.AllWildAnimals)
        {
            float commonality = biome.CommonalityOfAnimal(kind);
            if (commonality <= 0f)
            {
                continue;
            }
            float size = kind.race.race.baseBodySize;
            float nutrition = kind.race.race.meatDef?.GetStatValueAbstract(StatDefOf.Nutrition) ?? 0f;
            meat += commonality * kind.race.GetStatValueAbstract(StatDefOf.MeatAmount) * nutrition;
            body += commonality * size;
            weight += commonality;
        }
        nutritionPerBody = body > 0f ? meat / body : 0f;
        wildlifeRegrowPerDay = WildlifeBodyRegrowPerDensity * density * HuntableShare * (weight > 0f ? body / weight : 1f);

        forageCapPerDay = biome.foragedFood != null ? biome.plantDensity * ForageCapPerPlantDensity * Mathf.Clamp01(biome.forageability * 2f) : 0f;

        bool water = data.IsCoastal || (data is SurfaceTile surface && !surface.Rivers.NullOrEmpty());
        if (water && ModsConfig.OdysseyActive)
        {
            fishPerDay = data.MaxFishPopulation * 0.004f;
        }
    }

    private void ReadMaterials()
    {
        float trees = biome.plantDensity * biome.TreeDensity * MapCells * (1f - rockShare) * 0.5f;
        treesMax = trees;
        treesRegrowPerDay = trees / Mathf.Max(biome.wildPlantRegrowDays * 8f, 1f);

        ThingDef rock = Find.World.NaturalRockTypesIn(tile).FirstOrDefault();
        if (rock != null)
        {
            stone = DefDatabase<ThingDef>.GetNamedSilentFail("Blocks" + rock.defName) ?? ThingDefOf.BlocksGranite;
            stoneReserve = MapCells * rockShare * BlocksPerRockCell;
        }

        // Same pick as GenStep_ScatterLumpsMineable: lumps by commonality, which live inside rock.
        var deposits = DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d => d.building != null && d.building.isResourceRock && d.building.mineableThing != null && d.building.mineableScatterCommonality > 0f)
            .ToList();
        float totalCommonality = deposits.Sum(d => d.building.mineableScatterCommonality);
        float lumps = OreLumpsPerMap * Mathf.Clamp01(rockShare * 2f);
        Rand.PushState(tile.tileId * 31 + 7);
        foreach (ThingDef deposit in deposits)
        {
            BuildingProperties building = deposit.building;
            float expectedLumps = lumps * building.mineableScatterCommonality / totalCommonality;
            float reserve = expectedLumps * building.mineableScatterLumpSizeRange.Average * building.mineableYield * Rand.Range(0.4f, 1.6f);
            if (reserve >= 1f)
            {
                float hits = deposit.GetStatValueAbstract(StatDefOf.MaxHitPoints) / 80f;
                ores.Add(new OreDeposit { thing = building.mineableThing, reserve = reserve, ticksPerUnit = hits * 100f / building.mineableYield });
            }
        }
        Rand.PopState();
    }

    /// <summary>People the land feeds, a year round, with a small part of it under the plough.</summary>
    private int ComputeCapacity()
    {
        float farmed = 0f;
        if (HasCrop)
        {
            int sowingMonths = canSow.Count(c => c);
            farmed = arableCells * FarmedShareOfArable * nutritionPerCell / cropGrowDays * sowingMonths / 12f;
        }
        float hunted = wildlifeRegrowPerDay * nutritionPerBody;
        float foraged = forageCapPerDay * growingDaysPerYear / GenDate.DaysPerYear;
        float perDay = farmed + hunted + foraged + fishPerDay;
        return Mathf.Clamp(Mathf.RoundToInt(perDay / Community.AdultNutritionPerDay), 1, 40);
    }

    public string Describe()
    {
        var text = new StringBuilder();
        text.AppendLine("RimCiv.Land.Soil".Translate(fertility.ToStringPercent(), (arableCells / MapCells).ToStringPercent(), moisture.ToStringPercent()));
        text.AppendLine(HasCrop
            ? "RimCiv.Land.Crop".Translate(crop.LabelCap, cropGrowDays.ToString("0.0"), canSow.Count(c => c) * GenDate.DaysPerTwelfth)
            : "RimCiv.Land.NoCrop".Translate());
        text.AppendLine("RimCiv.Land.Wild".Translate((wildlifeRegrowPerDay * nutritionPerBody).ToString("0.0"), forageCapPerDay.ToString("0.0"), fishPerDay.ToString("0.0")));
        string oreText = ores.Count > 0 ? string.Join(", ", ores.OrderByDescending(o => o.reserve).Take(4).Select(o => o.thing.label + " " + o.reserve.ToString("0"))) : "RimCiv.Land.NoOre".Translate().ToString();
        text.AppendLine("RimCiv.Land.Materials".Translate((treesMax * WoodPerTree).ToString("0"), stoneReserve.ToString("0"), oreText));
        text.Append("RimCiv.Land.Capacity".Translate(capacity));
        return text.ToString();
    }

    public const float WoodYieldPerTree = WoodPerTree;
}
