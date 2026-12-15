using HarmonyLib;
using UnityEngine;
using Verse;

namespace RimCiv;

public enum WorldStart
{
    Sparse,
    Settled,
    Crowded
}

/// <summary>
/// How full a new world starts. It only shapes the founding generation; a world that already
/// exists keeps its people, and everyone after that is born or arrives.
/// </summary>
public class WorldStartPreset
{
    /// <summary>Share of the per-settlement limit a town may start with.</summary>
    public float shareOfLimit;

    /// <summary>Share of what its land feeds that a town starts with.</summary>
    public float shareOfLand;

    /// <summary>How many times a town's people the capital starts with.</summary>
    public float capitalScale;

    /// <summary>The capital's lowest starting level, however few people that would need.</summary>
    public int capitalLevel;

    private static readonly WorldStartPreset Sparse = new WorldStartPreset { shareOfLimit = 0.6f, shareOfLand = 0.7f, capitalScale = 2f, capitalLevel = 0 };
    private static readonly WorldStartPreset Settled = new WorldStartPreset { shareOfLimit = 0.7f, shareOfLand = 0.85f, capitalScale = 2.5f, capitalLevel = 3 };
    private static readonly WorldStartPreset Crowded = new WorldStartPreset { shareOfLimit = 0.8f, shareOfLand = 1f, capitalScale = 3f, capitalLevel = 5 };

    public static WorldStartPreset Current => RimCivMod.Settings.worldStart switch
    {
        WorldStart.Settled => Settled,
        WorldStart.Crowded => Crowded,
        _ => Sparse
    };
}

public class RimCivSettings : ModSettings
{
    public WorldStart worldStart = WorldStart.Sparse;
    public bool factionHomelands = true;
    public bool spacerForAll = true;
    public float researchSpeed = 1f;
    public bool factionRoads = true;
    public bool recordStats;
    public float capacityScale = 1f;
    public float workEfficiency = 1f;
    public float birthRate = 1f;
    public float expansionRate = 1f;
    public float warIntensity = 1f;
    public int peoplePerSettlement = 12;
    public int initialPeople = 12;
    public bool limitGrowth = true;
    public float immigrationRate = 1f;
    public bool hamletImmigration;
    public bool realDefenders = true;
    public bool realRaids = true;
    public bool worldRaidsOnly;
    public float homeRaidDays = 15f;
    public float warRelief = 0.5f;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref worldStart, "worldStart", WorldStart.Sparse);
        Scribe_Values.Look(ref factionHomelands, "factionHomelands", true);
        Scribe_Values.Look(ref spacerForAll, "spacerForAll", true);
        Scribe_Values.Look(ref researchSpeed, "researchSpeed", 1f);
        Scribe_Values.Look(ref factionRoads, "factionRoads", true);
        Scribe_Values.Look(ref recordStats, "recordStats");
        Scribe_Values.Look(ref capacityScale, "capacityScale", 1f);
        Scribe_Values.Look(ref workEfficiency, "workEfficiency", 1f);
        Scribe_Values.Look(ref birthRate, "birthRate", 1f);
        Scribe_Values.Look(ref expansionRate, "expansionRate", 1f);
        Scribe_Values.Look(ref warIntensity, "warIntensity", 1f);
        Scribe_Values.Look(ref peoplePerSettlement, "peoplePerSettlement", 12);
        if (Scribe.mode == LoadSaveMode.LoadingVars && Scribe.loader.curXmlParent["initialPeople"] == null)
            initialPeople = peoplePerSettlement;
        else
            Scribe_Values.Look(ref initialPeople, "initialPeople", 12, forceSave: true);
        Scribe_Values.Look(ref limitGrowth, "limitGrowth", true);
        Scribe_Values.Look(ref immigrationRate, "immigrationRate", 1f);
        Scribe_Values.Look(ref hamletImmigration, "hamletImmigration");
        Scribe_Values.Look(ref realDefenders, "realDefenders", true);
        Scribe_Values.Look(ref realRaids, "realRaids", true);
        Scribe_Values.Look(ref worldRaidsOnly, "worldRaidsOnly");
        Scribe_Values.Look(ref homeRaidDays, "homeRaidDays", 15f);
        Scribe_Values.Look(ref warRelief, "warRelief", 0.5f);
    }
}

public class RimCivMod : Mod
{
    public static RimCivSettings Settings;

    public RimCivMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<RimCivSettings>();
        new Harmony("rimciv.core").PatchAll(typeof(RimCivMod).Assembly);
        // A test run stops dead if its window loses focus. Only ever set in a test's own data folder.
        if (GenCommandLine.CommandLineArgPassed("rimcivtest") || GenCommandLine.CommandLineArgPassed("rimcivload"))
        {
            Prefs.RunInBackground = true;
        }
    }

    public override string SettingsCategory() => "RimCiv";

    private Vector2 scroll;
    private float contentHeight = 1000f;

    public override void DoSettingsWindowContents(Rect inRect)
    {
        var list = new Listing_Standard();
        var view = new Rect(0f, 0f, inRect.width - 20f, contentHeight);
        Widgets.BeginScrollView(inRect, ref scroll, view);
        list.Begin(new Rect(0f, 0f, view.width, 4000f));
        list.Label("RimCiv.Settings.WorldStart".Translate(), tooltip: "RimCiv.Settings.WorldStartTip".Translate());
        foreach (WorldStart start in System.Enum.GetValues(typeof(WorldStart)))
        {
            if (list.RadioButton(("RimCiv.Settings.WorldStart." + start).Translate(), Settings.worldStart == start, 12f, ("RimCiv.Settings.WorldStart." + start + "Tip").Translate()))
            {
                Settings.worldStart = start;
            }
        }
        list.CheckboxLabeled("RimCiv.Settings.Homelands".Translate(), ref Settings.factionHomelands, "RimCiv.Settings.HomelandsTip".Translate());
        list.CheckboxLabeled("RimCiv.Settings.SpacerForAll".Translate(), ref Settings.spacerForAll, "RimCiv.Settings.SpacerForAllTip".Translate());
        list.CheckboxLabeled("RimCiv.Settings.Roads".Translate(), ref Settings.factionRoads, "RimCiv.Settings.RoadsTip".Translate());
        list.CheckboxLabeled("RimCiv.Settings.RecordStats".Translate(), ref Settings.recordStats, "RimCiv.Settings.RecordStatsTip".Translate());
        Settings.researchSpeed = list.SliderLabeled("RimCiv.Settings.ResearchSpeed".Translate(Settings.researchSpeed.ToStringPercent()), Settings.researchSpeed, 0.25f, 4f, 0.5f, "RimCiv.Settings.ResearchSpeedTip".Translate());
        list.Gap();
        Settings.capacityScale = list.SliderLabeled("RimCiv.Settings.Capacity".Translate(Settings.capacityScale.ToStringPercent()), Settings.capacityScale, 0.5f, 2f);
        Settings.workEfficiency = list.SliderLabeled("RimCiv.Settings.WorkEfficiency".Translate(Settings.workEfficiency.ToStringPercent()), Settings.workEfficiency, 0.25f, 2f);
        Settings.birthRate = list.SliderLabeled("RimCiv.Settings.BirthRate".Translate(Settings.birthRate.ToStringPercent()), Settings.birthRate, 0.25f, 3f);
        Settings.expansionRate = list.SliderLabeled("RimCiv.Settings.Expansion".Translate(Settings.expansionRate.ToStringPercent()), Settings.expansionRate, 0f, 3f);
        Settings.warIntensity = list.SliderLabeled("RimCiv.Settings.War".Translate(Settings.warIntensity.ToStringPercent()), Settings.warIntensity, 0f, 3f);
        Settings.initialPeople = (int)list.SliderLabeled("RimCiv.Settings.Initial".Translate(Settings.initialPeople), Settings.initialPeople, 4f, 40f);
        list.CheckboxLabeled("RimCiv.Settings.Limit".Translate(), ref Settings.limitGrowth, "RimCiv.Settings.Warning".Translate());
        if (!Settings.limitGrowth)
            list.Label("RimCiv.Settings.Warning".Translate());
        else
            Settings.peoplePerSettlement = (int)list.SliderLabeled("RimCiv.Settings.PopCap".Translate(Settings.peoplePerSettlement), Settings.peoplePerSettlement, 4f, 40f, 0.5f, "RimCiv.Settings.PopCapTip".Translate());
        Settings.immigrationRate = list.SliderLabeled("RimCiv.Settings.Immigration".Translate(Settings.immigrationRate.ToStringPercent()),
            Settings.immigrationRate, 0f, 3f, 0.5f, "RimCiv.Settings.ImmigrationTip".Translate());
        list.CheckboxLabeled("RimCiv.Settings.HamletImmigration".Translate(), ref Settings.hamletImmigration);
        list.CheckboxLabeled("RimCiv.Settings.RealDefenders".Translate(), ref Settings.realDefenders);
        list.CheckboxLabeled("RimCiv.Settings.RealRaids".Translate(), ref Settings.realRaids);
        list.CheckboxLabeled("RimCiv.Settings.WorldRaidsOnly".Translate(), ref Settings.worldRaidsOnly, "RimCiv.Settings.WorldRaidsOnlyTip".Translate());
        if (Settings.worldRaidsOnly)
        {
            Settings.homeRaidDays = list.SliderLabeled("RimCiv.Settings.HomeRaidDays".Translate(Settings.homeRaidDays.ToString("0")), Settings.homeRaidDays, 5f, 40f);
        }
        Settings.warRelief = list.SliderLabeled("RimCiv.Settings.WarRelief".Translate(Settings.warRelief.ToStringPercent()), Settings.warRelief, 0f, 1f, 0.5f, "RimCiv.Settings.WarReliefTip".Translate());
        contentHeight = list.CurHeight + 16f;
        list.End();
        Widgets.EndScrollView();
    }
}
