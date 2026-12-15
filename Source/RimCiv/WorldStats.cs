using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RimCiv;

/// <summary>
/// An optional daily log of the simulated world, one CSV row per faction per day, for balancing: growth,
/// food, gathering, workshops, trade, war, roads, herds, capitals and research. Counters add up what happened
/// during the day; the rest is a snapshot taken when the day ends. Reloading a save writes those days again
/// under a new session id, so an analysis keeps the latest session for each day.
/// </summary>
public static class WorldStats
{
    public const string Immigrants = "externalImmigrants";
    public const string Eligible = "immigrationEligibleTowns";
    public const string InternalArrivals = "internalArrivals";
    public const string BlockedBirths = "birthsBlockedByCap";
    public const string Births = "births";
    public const string Deaths = "deaths";
    public const string BattleDeaths = "battleDeaths";
    public const string FoodMade = "foodMade";
    public const string Wood = "woodGathered";
    public const string Stone = "stoneGathered";
    public const string OreValue = "oreValueGathered";
    public const string ItemsMade = "itemsMade";
    public const string ItemsValue = "itemsMadeValue";
    public const string Firearms = "firearmsMade";
    public const string ArmorMade = "armorMade";
    public const string WeaponsIssued = "weaponsIssued";
    public const string ArmorWorn = "armorWorn";
    public const string TributesSent = "tributesSent";
    public const string TributeFood = "tributeFood";
    public const string TributeGoods = "tributeGoodsValue";
    public const string CaravanStops = "caravanStops";
    public const string CaravanGoods = "caravanGoodsValue";
    public const string MerchantsSent = "merchantsSent";
    public const string BarterValue = "barterValue";
    public const string WarsStarted = "warsStarted";
    public const string Battles = "battles";
    public const string RaidsOnPlayer = "raidsOnPlayer";
    public const string Founded = "settlementsFounded";
    public const string Collapsed = "settlementsCollapsed";
    public const string RoadStretches = "roadStretches";
    public const string AnimalsBorn = "animalsBorn";
    public const string AnimalsTamed = "animalsTamed";
    public const string AnimalsSlaughtered = "animalsSlaughtered";
    public const string FoodTrades = "foodTradesSent";
    public const string FoodSold = "foodSold";
    public const string SupplyFoodSent = "supplyFoodSent";
    public const string SupplyGoodsBack = "supplyGoodsBackValue";

    private static readonly string[] Counters =
    {
        Births, Deaths, BattleDeaths, FoodMade, Wood, Stone, OreValue, ItemsMade, ItemsValue, Firearms, ArmorMade,
        WeaponsIssued, ArmorWorn, TributesSent, TributeFood, TributeGoods, CaravanStops, CaravanGoods, MerchantsSent,
        BarterValue, WarsStarted, Battles, RaidsOnPlayer, Founded, Collapsed, RoadStretches, AnimalsBorn, AnimalsTamed,
        AnimalsSlaughtered, FoodTrades, FoodSold, SupplyFoodSent, SupplyGoodsBack,
        Immigrants, Eligible, InternalArrivals, BlockedBirths
    };

    private static readonly string[] Snapshot =
    {
        "settlements", "population", "adults", "children", "fighters", "armed", "armored", "foodNeed", "foodStock",
        "avgFoodDays", "avgReserveDays", "hungrySettlements", "wealth", "animals", "capitalPop", "capitalLevel", "capitalBuildShare",
        "capitalFoodImported", "era", "researchToday", "researchTotal", "temperament", "granaries", "pastures", "mines", "lumberCamps", "regionals"
    };

    private static readonly Dictionary<Faction, Dictionary<string, float>> today = new Dictionary<Faction, Dictionary<string, float>>();
    private static readonly string session = DateTime.Now.ToString("MMddHHmmss");

    private static bool Recording => RimCivMod.Settings.recordStats;

    public static void Add(Faction faction, string counter, float amount = 1f)
    {
        if (!Recording || faction == null || faction.IsPlayer || amount == 0f)
        {
            return;
        }
        if (!today.TryGetValue(faction, out Dictionary<string, float> counts))
        {
            counts = new Dictionary<string, float>();
            today[faction] = counts;
        }
        counts[counter] = (counts.TryGetValue(counter, out float value) ? value : 0f) + amount;
    }

    public static string FilePath
    {
        get
        {
            string seed = GenText.SanitizeFilename(Find.World?.info?.seedString ?? "world");
            return Path.Combine(GenFilePaths.SaveDataFolderPath, "RimCiv", "stats-" + seed + "-demography.csv");
        }
    }

    /// <summary>Writes the day's rows and starts the next day's counters.</summary>
    public static void EndOfDay()
    {
        if (!Recording)
        {
            today.Clear();
            return;
        }
        try
        {
            string path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var text = new StringBuilder();
            if (!File.Exists(path))
            {
                text.AppendLine(string.Join(",", new[] { "session", "day", "faction", "kind" }.Concat(Snapshot).Concat(Counters)));
            }
            float day = (float)Find.TickManager.TicksGame / GenDate.TicksPerDay;
            foreach (var group in CivUtility.Communities.Where(c => !c.IsHamlet && c.Faction != null).GroupBy(c => c.Faction))
            {
                text.AppendLine(Row(day, group.Key, group.ToList()));
            }
            File.AppendAllText(path, text.ToString());
        }
        catch (Exception ex)
        {
            Log.WarningOnce("[RimCiv] Could not write world stats: " + ex.Message, 0x5747A7);
        }
        today.Clear();
    }

    private static string Row(float day, Faction faction, List<Community> places)
    {
        var all = places.SelectMany(c => c.residents).ToList();
        Community capital = places.FirstOrDefault(c => c.IsCapital);
        TechLevel era = CivUtility.World.EraOf(faction, out float progress);
        var values = new List<string>
        {
            session, day.ToString("0.0"), Csv(faction.Name), faction.def.defName,
            places.Count.ToString(), all.Count.ToString(), all.Count(p => p.ageTracker.Adult).ToString(), all.Count(p => !p.ageTracker.Adult).ToString(),
            all.Count(Arms.CanBearArms).ToString(), all.Count(p => Arms.CanBearArms(p) && p.equipment.Primary != null).ToString(),
            all.Count(p => Arms.CanBearArms(p) && Arms.HasArmor(p)).ToString(),
            places.Sum(c => c.DailyNeed).ToString("0.0"), places.Sum(c => c.food).ToString("0"), places.Average(c => c.FoodDays).ToString("0.0"), places.Average(c => c.ReserveFoodDays).ToString("0.0"),
            places.Count(c => c.hungryDays > 0).ToString(), places.Sum(c => c.Wealth).ToString("0"), places.Sum(c => c.livestock.Count).ToString(),
            (capital?.Population ?? 0).ToString(), (capital?.level ?? 0).ToString(), (capital?.BuildShare ?? 0f).ToString("0.00"),
            (capital?.FoodImportedPerDay ?? 0f).ToString("0.0"),
            era + (era < Research.Ceiling ? " " + progress.ToString("0.00") : ""), (capital?.ResearchToday ?? 0f).ToString("0.0"),
            CivUtility.World.ResearchPoints(faction).ToString("0"), Temperament.Of(faction).kind,
            places.Count(c => c.role == TownRole.Granary).ToString(), places.Count(c => c.role == TownRole.Pasture).ToString(),
            places.Count(c => c.role == TownRole.Mine).ToString(), places.Count(c => c.role == TownRole.Lumber).ToString(),
            places.Count(c => c.IsRegional).ToString()
        };
        today.TryGetValue(faction, out Dictionary<string, float> counts);
        foreach (string counter in Counters)
        {
            float value = counts != null && counts.TryGetValue(counter, out float v) ? v : 0f;
            values.Add(value.ToString("0.##"));
        }
        return string.Join(",", values);
    }

    private static string Csv(string text) => "\"" + (text ?? "").Replace("\"", "'") + "\"";
}
