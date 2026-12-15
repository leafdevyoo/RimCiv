using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using HarmonyLib;
using Verse.AI;
using Verse;
using Verse.AI.Group;

namespace RimCiv;

/// <summary>
/// Integration test run inside the real game: launch with -quicktest -rimcivtest=DAYS.
/// It advances the actual tick loop and prints a census, so balance and the invariants
/// below can be read from the log instead of guessed. Does nothing in normal play.
/// </summary>
[StaticConstructorOnStartup]
public static class SelfTest
{
    private const int TicksPerFrame = 1000;

    private static bool started;
    private static bool running;
    private static int totalDays;
    private static int ticksRun;
    private static Stopwatch clock;
    private static int hamletColonists;
    private static readonly List<Community> foundings = new List<Community>();
    private static readonly List<Community> defended = new List<Community>();
    private static Band rallied;
    private static bool ransomDone;
    private static Pawn checkedPrisoner;
    private static Community walled;
    private static Community merchantHome;
    private static float merchantGoodsBefore;
    private static Caravan envoys;
    private static Settlement envoyTarget;
    private static TreatyDef envoyTreaty;
    private static float envoyStoreBefore;
    private static bool visitorCalled;
    private static bool observeOnly;
    private static int startingPopulation;

    static SelfTest()
    {
        // -rimcivload reopens the save a previous run left behind, proving it survives a round trip.
        if (GenCommandLine.CommandLineArgPassed("rimcivload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("rimciv_selftest"));
        }
    }

    private static string Line(string text)
    {
        System.IO.File.AppendAllText(System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "rimciv_selftest.txt"), text + "\n");
        return "[RimCivTest] " + text;
    }

    public static void Tick()
    {
        if (started || !GenCommandLine.TryGetCommandLineArg("rimcivtest", out string arg) || !int.TryParse(arg, out int days))
        {
            return;
        }
        // Wait until the founding generation exists.
        if (Find.TickManager.TicksGame < 30 || CivUtility.Communities.Any(c => !c.seeded))
        {
            return;
        }
        started = true;
        LongEventHandler.ExecuteWhenFinished(() => Run(days));
    }

    private static void ConfigureDemography()
    {
        var settings = RimCivMod.Settings;
        settings.recordStats = true;
        settings.limitGrowth = !GenCommandLine.CommandLineArgPassed("rimcivunlimited");
        if (GenCommandLine.TryGetCommandLineArg("rimcivcap", out string arg) && int.TryParse(arg, out int cap))
            settings.peoplePerSettlement = Mathf.Clamp(cap, 4, 40);
        if (GenCommandLine.CommandLineArgPassed("rimcivnoimmigration")) settings.immigrationRate = 0f;
        Log.Message(Line($"DEMOGRAPHY limit={settings.limitGrowth} perTown={settings.peoplePerSettlement} immigration={settings.immigrationRate}"));
    }

    public static void ReportImmigrant(Community town, Pawn pawn)
    {
        if (!running) return;
        if (pawn.Dead || !pawn.ageTracker.Adult || pawn.Faction != town.Faction ||
            town.hungryDays > 0 || town.FoodDays < town.ReserveFoodDays || town.Population > town.Capacity ||
            (RimCivMod.Settings.limitGrowth && CivUtility.World.CountedPopulation > CivUtility.WorldPopulationCap) ||
            pawn.equipment?.Primary != null || pawn.apparel?.WornApparelCount > 0 ||
            pawn.inventory?.innerContainer.Count > 0)
            throw new InvalidOperationException($"Invalid arrival {pawn.ThingID} in {town.parent.Label} " +
                $"adult={pawn.ageTracker.Adult} factionMatch={pawn.Faction == town.Faction} pop={town.Population}/{town.Capacity} " +
                $"food={town.FoodDays}/{town.ReserveFoodDays} hungry={town.hungryDays} " +
                $"gear={pawn.equipment?.Primary?.def.defName} clothes={pawn.apparel?.WornApparelCount} items={pawn.inventory?.innerContainer.Count}");
        Log.Message(Line($"IMMIGRANT {pawn.ThingID} town={town.parent.Label} residents={town.Population} capacity={town.Capacity} foodDays={town.FoodDays:0.0}"));
    }

    private static void Run(int days)
    {
        try
        {
            ConfigureDemography();
            CheckRelief();
            CheckMaterials();
            Log.Message(Line($"start: {days} days, {CivUtility.Communities.Count} communities, world pop {CivUtility.WorldPopulation}"));
            Census("day0");
            CheckHomelands();
            CheckStrategy();
            if (GenCommandLine.CommandLineArgPassed("rimcivobserve"))
            {
                Log.Message(Line("Observing world without scripted events"));
                StartClock(days, observe: true);
                return;
            }
            CheckWorkshops();
            CheckRoads();
            CheckRoles();
            CheckSeatPlanning();
            CheckLand();
            CheckRealPeople();
            CheckDialog();
            CheckHamlet();
            CheckFoundingOnDifferentLand();
            CheckRoadOrder();
            CheckSupplyRoute();
            CheckTreaties();
            CheckRaid();
            CheckHamletDefence();
            CheckRally();
            CheckExpansion();
            CheckContracts();
            CheckWalls();
            CheckEras();
            CheckMerchants();
            CheckEnvoys();
            CheckPressure();
            CheckHomeFront();

            StartClock(days, observe: false);
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private static void StartClock(int days, bool observe)
    {
        observeOnly = observe;
        totalDays = days;
        clock = Stopwatch.StartNew();
        running = true;
    }

    /// <summary>
    /// Advances the simulation a slice per frame. Doing it all in one frame stops the window
    /// pumping messages, and Windows then kills the process as hung.
    /// </summary>
    /// <summary>-rimcivcoverage=0.5: the quick test world is made with this planet coverage instead of the default.</summary>
    [HarmonyLib.HarmonyPatch(typeof(RimWorld.Planet.WorldGenerator), nameof(RimWorld.Planet.WorldGenerator.GenerateWorld))]
    public static class Patch_TestCoverage
    {
        public static void Prefix(ref float planetCoverage)
        {
            if (GenCommandLine.TryGetCommandLineArg("rimcivcoverage", out string arg) && float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float coverage))
            {
                planetCoverage = coverage;
            }
        }
    }

    private static int shotFrame = -1;

    /// <summary>-rimcivshot: once the world is populated, shows a capital on the world map from afar, saves a screenshot and quits.</summary>
    private static void TakeWorldShot()
    {
        if (Current.ProgramState != ProgramState.Playing || Find.World == null || CivUtility.Communities.Count == 0 || CivUtility.Communities.Any(c => !c.seeded))
        {
            return;
        }
        shotFrame++;
        if (shotFrame == 1)
        {
            Community capital = CivUtility.Communities.FirstOrDefault(c => c.IsCapital);
            if (capital == null)
            {
                Application.Quit();
                return;
            }
            CameraJumper.TryJump(new GlobalTargetInfo(capital.parent));
            HarmonyLib.Traverse.Create(Find.WorldCameraDriver).Field("desiredAltitude").SetValue(300f);
        }
        else if (shotFrame == 240)
        {
            // ScreenCapture lives in a Unity module the mod doesn't reference; this test mode is the only user.
            System.Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule")?
                .GetMethod("CaptureScreenshot", new[] { typeof(string) })?
                .Invoke(null, new object[] { System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "world_shot.png") });
        }
        else if (shotFrame == 300)
        {
            Application.Quit();
        }
    }

    public static void Update()
    {
        if (GenCommandLine.CommandLineArgPassed("rimcivshot"))
        {
            TakeWorldShot();
            return;
        }
        // Here and not in Tick: a freshly loaded game is paused, so it doesn't tick.
        if (!started && GenCommandLine.CommandLineArgPassed("rimcivload"))
        {
            started = true;
            CheckReload();
            return;
        }
        if (!running)
        {
            return;
        }
        try
        {
            for (int t = 0; t < TicksPerFrame; t++)
            {
                Find.TickManager.DoSingleTick();
                ticksRun++;
                if (!observeOnly && ticksRun % (GenDate.TicksPerHour * 2) == 0 && ticksRun <= GenDate.TicksPerDay)
                {
                    ReportBattlefield(ticksRun / GenDate.TicksPerHour);
                }
                if (!observeOnly && ticksRun == GenDate.TicksPerHour * 2)
                {
                    FinishEnvoys();
                }
                if (!observeOnly && ticksRun == GenDate.TicksPerHour * 8)
                {
                    ReportVisitorTalk();
                }
                if (ticksRun % GenDate.TicksPerDay != 0)
                {
                    continue;
                }
                int day = ticksRun / GenDate.TicksPerDay;
                if (!observeOnly) ReportFoundings(day);
                if (day == totalDays || day % Mathf.Max(1, totalDays / 6) == 0)
                {
                    Census("day" + day);
                }
                if (day >= totalDays)
                {
                    running = false;
                    Finish();
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            running = false;
            Fail(ex);
        }
    }

    private static void CheckReload()
    {
        try
        {
            ConfigureDemography();
            CheckRelief();
            CheckMaterials();
            int loaded = CountPeople();
            if (GenCommandLine.TryGetCommandLineArg("rimcivexpected", out string argExpected)
                && int.TryParse(argExpected, out int expected) && loaded != expected)
            {
                throw new InvalidOperationException($"Population changed on reload: expected {expected}, found {loaded}");
            }
            // Session counters start over on load. Keep the saved population separate from births.
            startingPopulation = loaded;
            Census("loaded");
            Community sample = CivUtility.Communities.First(c => c.Population > 0);
            Log.Message(Line($"road links after load: {RoadLinks()}"));
            Line($"offers after load: {string.Join(", ", Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_PactOffer>().Select(l => l.relatedFaction?.Name + ":" + l.treaty?.defName + ":" + l.price))}");
            Line($"reloaded {sample.parent.Label}: {sample.Population} people, first {sample.residents.First().Name}");
            Log.Message(Line("load ok"));
            // -rimcivdays=N keeps a loaded save running, to watch a real world over time.
            if (GenCommandLine.TryGetCommandLineArg("rimcivdays", out string arg) && int.TryParse(arg, out int days) && days > 0)
            {
                StartClock(days, observe: true);
                return;
            }
            Application.Quit();
        }
        catch (Exception ex)
        {
            Fail(ex);
        }
    }

    private static void Finish()
    {
        Log.Message(Line($"simulated {totalDays} days in {clock.Elapsed.TotalSeconds:0}s ({ticksRun / clock.Elapsed.TotalSeconds:0} TPS)"));
        ReportRoads();
        if (observeOnly)
        {
            Census("end");
            Log.Message(Line($"born or created while running: {CivUtility.PeopleCreated}, limit {(RimCivMod.Settings.limitGrowth ? CivUtility.WorldPopulationCap.ToString() : "off")}"));
            SaveAndQuit();
            return;
        }
        CheckSettlementAttack();
        Census("end");
        Log.Message(Line($"world attacks in total: {CivUtility.World.homeFront.attacksSent}, raid bands now {Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.mission == BandMission.Raid)}"));
        Log.Message(Line($"soldiers in the battle stayed yours: {Find.WorldPawns.AllPawnsAlive.Count(p => p.kindDef == PawnKindDefOf.Colonist && p.Faction != Faction.OfPlayer)} colonists under other factions"));
        foreach (ChoiceLetter letter in Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>().Where(l => l.Label.ToString().StartsWith("Hostile")))
        {
            Log.Message(Line("hostile letter: " + letter.Label + " :: " + letter.Text.ToString().Replace('\n', ' ')));
        }
        Log.Message(Line($"attack freed: spawned={checkedPrisoner?.Spawned}, prisoner={checkedPrisoner?.IsPrisoner}, faction={checkedPrisoner?.Faction?.Name}"));
        Log.Message(Line("letters: " + string.Join(" | ", Find.LetterStack.LettersListForReading.Select(l => l.Label.ToString()))));
        Log.Message(Line("chronicle:\n  " + string.Join("\n  ", CivUtility.World.chronicle)));
        SaveAndQuit();
    }

    private static void SaveAndQuit()
    {
        GameDataSaveLoader.SaveGame("rimciv_selftest");
        Log.Message(Line("saved"));
        Log.Message(Line("done"));
        Application.Quit();
    }

    private static void Fail(Exception ex)
    {
        Log.Error(Line("FAILED: " + ex));
        Application.Quit();
    }

    /// <summary>The same materials in an industrial capital and in one of its towns: only the capital makes guns and armour.</summary>
    private static void CheckWorkshops()
    {
        Community capital = CivUtility.Communities.FirstOrDefault(c => c.IsCapital && CivUtility.World.TechOf(c.Faction) == TechLevel.Industrial);
        Community town = capital == null ? null : CivUtility.Communities.FirstOrDefault(c => c.Faction == capital.Faction && !c.IsCapital && !c.IsHamlet);
        if (town == null)
        {
            Log.Message(Line("workshop check: no industrial faction with a capital and a town"));
            return;
        }
        foreach (Community place in new[] { capital, town })
        {
            place.stock.Add(ThingDefOf.Steel, 600f);
            place.stock.Add(ThingDefOf.ComponentIndustrial, 30f);
            place.stock.Add(ThingDefOf.Cloth, 200f);
            place.stock.Add(ThingDefOf.WoodLog, 300f);
            // Three people lose their weapons and the armoury is empty, so the workshop has fighters to arm.
            foreach (ThingDef weapon in place.stock.items.Keys.Where(Arms.IsArm).ToList())
            {
                place.stock.Take(weapon, place.stock.Count(weapon));
            }
            foreach (Pawn pawn in place.residents.Where(p => Arms.CanBearArms(p) && p.equipment.Primary != null).Take(3).ToList())
            {
                pawn.equipment.DestroyAllEquipment();
            }
            var made = place.WorkshopDayForTest(400000f);
            Log.Message(Line($"workshop check {(place.IsCapital ? "capital" : "town")} {place.parent.Label} ({CivUtility.World.TechOf(place.Faction)}): made {string.Join(", ", made.Select(d => $"{d.defName}[{d.techLevel}{(Workshop.IsArmor(d) ? ",armour" : "")}]"))}"));
        }
        CheckSpacerEra();
    }

    /// <summary>A tribe given far more learning than it needs: it stops at Industrial, unless every faction may reach Spacer.</summary>
    private static void CheckSpacerEra()
    {
        Community capital = CivUtility.Communities.FirstOrDefault(c => c.IsCapital && c.Faction.def.techLevel == TechLevel.Neolithic);
        if (capital == null)
        {
            Log.Message(Line("spacer check: no tribal capital"));
            return;
        }
        CivUtility.World.AddLearning(capital.Faction, 400000f);
        TechLevel era = CivUtility.World.TechOf(capital.Faction);
        capital.stock.Add(ThingDefOf.Plasteel, 2000f);
        capital.stock.Add(ThingDefOf.ComponentSpacer, 60f);
        capital.stock.Add(ThingDefOf.ComponentIndustrial, 60f);
        capital.stock.Add(ThingDefOf.Steel, 1000f);
        capital.stock.Add(ThingDefOf.Uranium, 300f);
        capital.stock.Add(ThingDefOf.Cloth, 300f);
        foreach (ThingDef weapon in capital.stock.items.Keys.Where(Arms.IsArm).ToList())
        {
            capital.stock.Take(weapon, capital.stock.Count(weapon));
        }
        foreach (Pawn pawn in capital.residents.Where(p => Arms.CanBearArms(p) && p.equipment.Primary != null).Take(3).ToList())
        {
            pawn.equipment.DestroyAllEquipment();
        }
        var made = capital.WorkshopDayForTest(1000000f);
        int spacerKinds = Workshop.Catalogue(era).Count(d => d.techLevel >= TechLevel.Spacer);
        var armour = Workshop.Catalogue(era).Where(d => d.techLevel >= TechLevel.Spacer && Workshop.IsArmor(d)).ToList();
        Log.Message(Line($"spacer armour known: {string.Join("; ", armour.Select(d => d.defName + " work " + Workshop.TicksPerUnit(d).ToString("0") + " costs " + (d.costList == null ? "-" : string.Join("+", d.costList.Select(c => c.count + " " + c.thingDef.defName))) + (d.MadeFromStuff ? " +" + d.CostStuffCount + " stuff" : "")))}"));
        Log.Message(Line($"spacer check needs: unarmoured fighters in the faction {CivUtility.Communities.Where(c => c.Faction == capital.Faction).Sum(c => Arms.Unarmored(c.residents))}"));
        Log.Message(Line($"spacer check (setting {RimCivMod.Settings.spacerForAll}): tribe {capital.Faction.Name} {capital.Faction.def.techLevel} -> {era} after 400000 learning; {spacerKinds} spacer kinds known; made {string.Join(", ", made.GroupBy(d => d).Select(g => $"{g.Key.defName}[{g.Key.techLevel}{(Workshop.IsArmor(g.Key) ? ",armour" : "")}] x{g.Count()}"))}; stock left plasteel {capital.stock.Count(ThingDefOf.Plasteel):0}, adv components {capital.stock.Count(ThingDefOf.ComponentSpacer):0}"));
    }

    private static Community roadTown;
    private static Community roadCapital;

    public static int RoadLinks()
    {
        int links = 0;
        var surface = Find.WorldGrid.Surface;
        for (int i = 0; i < surface.TilesCount; i++)
        {
            if (surface[i] is SurfaceTile tile && tile.potentialRoads != null)
            {
                links += tile.potentialRoads.Count;
            }
        }
        return links;
    }

    /// <summary>A town with a busy route to its capital sends a road crew; the stretches show up at the end.</summary>
    private static void CheckRoads()
    {
        Log.Message(Line("temperaments: " + string.Join(", ", CivUtility.Communities.Select(c => c.Faction).Distinct().Where(f => !f.IsPlayer)
            .Select(f => { var t = Temperament.Of(f); return $"{f.def.defName}={t.kind}(exp {t.expansion:0.00} war {t.war:0.00} roads {t.roads:0.00} trade {t.trade:0.00})"; }))));
        roadCapital = CivUtility.Communities.Where(c => c.IsCapital).FirstOrDefault(cap => CivUtility.Communities.Any(t => t.Faction == cap.Faction && !t.IsCapital && !t.IsHamlet
            && Find.WorldGrid.ApproxDistanceInTiles(t.Tile, cap.Tile) is > 4f and < 25f));
        roadTown = roadCapital == null ? null : CivUtility.Communities.Where(t => t.Faction == roadCapital.Faction && !t.IsCapital && !t.IsHamlet)
            .OrderBy(t => Find.WorldGrid.ApproxDistanceInTiles(t.Tile, roadCapital.Tile)).FirstOrDefault(t => Find.WorldGrid.ApproxDistanceInTiles(t.Tile, roadCapital.Tile) > 4f);
        if (roadTown == null)
        {
            Log.Message(Line("road check: no town near a capital"));
            return;
        }
        for (int i = 0; i < 4; i++)
        {
            CivUtility.World.traffic.Note(roadTown.parent, roadCapital.parent);
        }
        int before = RoadLinks();
        bool sent = roadTown.TrySendRoadCrew(3f);
        // The other end sees the crew already out and leaves the route to it.
        bool otherEnd = roadCapital.TrySendRoadCrew(3f) && RoadBuilding.CrewOnRoute(roadTown.parent, roadCapital.parent)
                        && Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.Builds(roadTown.parent, roadCapital.parent)) > 1;
        List<PlanetTile> route = RoadBuilding.Route(roadTown.Tile, roadCapital.Tile);
        List<PlanetTile> back = RoadBuilding.Route(roadCapital.Tile, roadTown.Tile);
        back?.Reverse();
        bool same = route != null && back != null && route.SequenceEqual(back);
        Log.Message(Line($"road check: {roadTown.parent.Label} -> {roadCapital.parent.Label}, {route?.Count - 1} stretches apart, crew sent {sent}, second crew on the same route {otherEnd}, both ends follow the same tiles {same}, road links in the world {before}"));
    }

    private static Hamlet roadHamlet;

    /// <summary>The player orders one of their hamlets to build a path to the nearest other place it can reach.</summary>
    /// <summary>Every faction decides its towns' roles now, instead of waiting for its day of the month.</summary>
    private static void CheckRoles()
    {
        foreach (var group in CivUtility.Communities.Where(c => !c.IsHamlet && c.seeded).GroupBy(c => c.Faction).ToList())
        {
            FactionRoles.Review(group.Key, group.ToList());
        }
        var towns = CivUtility.Communities.Where(c => !c.IsHamlet).ToList();
        Log.Message(Line("roles: " + string.Join(", ", towns.GroupBy(c => c.role).Select(g => g.Key + "=" + g.Count()))
            + "; by faction: " + string.Join("; ", towns.GroupBy(c => c.Faction).Select(g => g.Key.def.defName + " " + string.Join("/", g.GroupBy(c => c.role).Select(r => r.Key.ToString().Substring(0, 3) + r.Count()))))));
    }

    /// <summary>A faction with towns left on their own asks for a seat; the nearest town able to sends the settlers.</summary>
    private static void CheckSeatPlanning()
    {
        foreach (var group in CivUtility.Communities.Where(c => !c.IsHamlet && c.seeded).GroupBy(c => c.Faction).ToList())
        {
            Regionals.Ensure(group.ToList());
        }
        var requests = CivUtility.World.seatRequests;
        Log.Message(Line($"seat requests: {requests.Count}"));
        foreach (Community town in CivUtility.Communities.Where(c => !c.IsHamlet && c.seeded && c.Laborers.Count() >= 4).OrderByDescending(c => c.Population).ToList())
        {
            if (!town.FoundSeatForTest())
            {
                continue;
            }
            Band settlers = Find.WorldObjects.AllWorldObjects.OfType<Band>().LastOrDefault(b => b.foundsSeat && b.Faction == town.Faction);
            Log.Message(Line($"seat settlers: {settlers?.pawns.Count} from {town.parent.Label} ({town.Faction.def.defName}): {Community.LastSeatOutcome}"));
            if (settlers == null)
            {
                continue;
            }
            settlers.ArriveNowForTest();
            Community seat = CivUtility.Communities.FirstOrDefault(c => c.plannedSeat && c.Faction == town.Faction);
            Community volunteerTown = seat == null ? null : CivUtility.Communities
                .Where(c => c.Faction == town.Faction && !c.IsHamlet && c.seeded && !c.Pulls && c.Laborers.Count() >= 4)
                .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(c.Tile, seat.Tile))
                .FirstOrDefault(c => c.VolunteerForTest());
            Log.Message(Line($"seat volunteers: {(volunteerTown == null ? "none in reach" : "sent from " + volunteerTown.parent.Label)}"));
            return;
        }
        Log.Message(Line("seat settlers: none sent (no request in reach of a town with people)"));
    }

    private static Hamlet routeHamlet;

    /// <summary>The player sets one hamlet to feed another place of theirs.</summary>
    private static void CheckSupplyRoute()
    {
        foreach (Hamlet hamlet in Find.WorldObjects.AllWorldObjects.OfType<Hamlet>().Where(h => h.Faction == Faction.OfPlayer && h.Community.Laborers.Count() > 2))
        {
            WorldObject target = Find.WorldObjects.AllWorldObjects.Where(o => o != hamlet && o.Faction == Faction.OfPlayer && (o is Hamlet || o is MapParent { HasMap: true }))
                .OrderBy(o => Find.WorldGrid.ApproxDistanceInTiles(hamlet.Tile, o.Tile)).FirstOrDefault();
            if (target == null)
            {
                continue;
            }
            routeHamlet = hamlet;
            hamlet.Community.food += hamlet.Community.DailyNeed * 60f;
            hamlet.Community.SetSupplyRoute(target);
            Log.Message(Line($"supply route: {hamlet.Label} -> {target.Label}"));
            return;
        }
        Log.Message(Line("supply route: no hamlet with workers"));
    }

    private static void CheckRoadOrder()
    {
        foreach (Hamlet hamlet in Find.WorldObjects.AllWorldObjects.OfType<Hamlet>().Where(h => h.Faction == Faction.OfPlayer && h.Community.Laborers.Count() > 2))
        {
            WorldObject target = Find.WorldObjects.AllWorldObjects
                .Where(o => o != hamlet && o is MapParent && (o is Hamlet || o is Settlement) && o.Faction != null && !o.Faction.HostileTo(Faction.OfPlayer))
                .OrderBy(o => Find.WorldGrid.ApproxDistanceInTiles(hamlet.Tile, o.Tile))
                .FirstOrDefault(o => Find.WorldGrid.ApproxDistanceInTiles(hamlet.Tile, o.Tile) <= 15f && RoadBuilding.Route(hamlet.Tile, o.Tile) != null);
            if (target == null)
            {
                continue;
            }
            roadHamlet = hamlet;
            hamlet.Community.OrderRoad(target, RoadBuilding.DirtPath);
            var (stretches, days) = RoadBuilding.Remaining(RoadBuilding.Route(hamlet.Tile, target.Tile), RoadBuilding.DirtPath);
            Log.Message(Line($"road order: {hamlet.Label} -> {target.Label}, {stretches} stretches, {days:0} worker-days, crew out {RoadBuilding.CrewOnRoute(hamlet, target)}"));
            return;
        }
        Log.Message(Line("road order: no hamlet with workers and a place within 15 tiles"));
    }

    private static void ReportRoads()
    {
        if (roadTown == null)
        {
            return;
        }
        List<PlanetTile> route = RoadBuilding.Route(roadTown.Tile, roadCapital.Tile);
        int built = 0;
        for (int i = 0; route != null && i < route.Count - 1; i++)
        {
            if (RoadBuilding.AtLeast(route[i], route[i + 1], RoadBuilding.DirtPath))
            {
                built++;
            }
        }
        if (roadHamlet != null)
        {
            WorldObject target = roadHamlet.Community.RoadOrderTarget;
            Log.Message(Line(target == null
                ? $"road order result: {roadHamlet.Label} finished or stopped"
                : $"road order result: {roadHamlet.Label} -> {target.Label}, {RoadBuilding.Remaining(RoadBuilding.Route(roadHamlet.Tile, target.Tile), RoadBuilding.DirtPath).stretches} stretches left"));
        }
        Log.Message(Line($"road result: {built}/{route?.Count - 1} stretches of {roadTown.parent.Label} -> {roadCapital.parent.Label} have a road; crews sent {CivUtility.RoadCrewsSent}, stretches built {CivUtility.RoadStretchesBuilt}, road links in the world {RoadLinks()}, crews out {Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.mission == BandMission.RoadWork)}"));
    }

    /// <summary>How clustered the factions came out: whether each settlement's nearest neighbour is its own kind.</summary>
    private static void CheckHomelands()
    {
        var surface = Find.WorldGrid.Surface;
        var onSurface = Find.WorldObjects.Settlements.Where(s => s.Tile.Layer == surface).ToList();
        var settlements = onSurface.Where(s => s.Faction != null && !s.Faction.IsPlayer).ToList();
        int ownNearest = 0;
        var ownDistances = new List<float>();
        foreach (Settlement settlement in settlements)
        {
            var others = settlements.Where(o => o != settlement).ToList();
            if (others.Count == 0)
            {
                continue;
            }
            Settlement nearest = others.MinBy(o => Find.WorldGrid.ApproxDistanceInTiles(settlement.Tile, o.Tile));
            if (nearest.Faction == settlement.Faction)
            {
                ownNearest++;
            }
            var own = others.Where(o => o.Faction == settlement.Faction).ToList();
            if (own.Count > 0)
            {
                ownDistances.Add(own.Min(o => Find.WorldGrid.ApproxDistanceInTiles(settlement.Tile, o.Tile)));
            }
        }
        int inReach = CivUtility.Communities.Count(c => !c.IsHamlet && !c.IsCapital && Capitals.Of(c.Faction) is Community cap && Find.WorldGrid.ApproxDistanceInTiles(c.Tile, cap.Tile) <= cap.Profile.pullRange);
        int towns = CivUtility.Communities.Count(c => !c.IsHamlet && !c.IsCapital);
        // Land nobody lives near: a sample of settleable tiles more than 15 tiles from any settlement.
        var sample = new List<PlanetTile>();
        for (int i = 0; i < surface.TilesCount && sample.Count < 1500; i += 37)
        {
            PlanetTile tile = new PlanetTile(i, surface);
            if (TileFinder.IsValidTileForNewSettlement(tile, null, false) && Find.WorldGrid[tile].PrimaryBiome.canBuildBase)
            {
                sample.Add(tile);
            }
        }
        var all = onSurface.Select(s => s.Tile).ToList();
        int empty = sample.Count(t => all.All(s => Find.WorldGrid.ApproxDistanceInTiles(t, s) > 15f));
        var imperial = settlements.Where(s => !s.Faction.def.royalTitleTags.NullOrEmpty()).ToList();
        if (imperial.Count > 1)
        {
            float spread = imperial.Average(s => imperial.Where(o => o != s).Min(o => Find.WorldGrid.ApproxDistanceInTiles(s.Tile, o.Tile)));
            Log.Message(Line($"HOMELANDS imperial settlements {imperial.Count}, avg distance to the nearest imperial one {spread:0.0} tiles; planet coverage {Find.World.info.planetCoverage:0.00}, reach scale {WorldScale.Factor:0.00}"));
        }
        Log.Message(Line($"HOMELANDS empty settleable land {100f * empty / Mathf.Max(sample.Count, 1):0}% of {sample.Count} sampled tiles"));
        Log.Message(Line($"HOMELANDS setting {RimCivMod.Settings.factionHomelands}: placed near kin {Patch_FactionHomelands.Clustered}, left where the game put them {Patch_FactionHomelands.Scattered}; nearest neighbour is own faction for {ownNearest}/{settlements.Count}; avg distance to nearest own settlement {(ownDistances.Count > 0 ? ownDistances.Average() : 0):0.0} tiles; towns within reach of their capital {inReach}/{towns}"));
    }

    /// <summary>Lists anyone held in two places at once, or dead and still counted.</summary>
    private static void ReportDuplicates(string label, List<Band> bands)
    {
        var places = new List<(Pawn pawn, string where)>();
        foreach (Community community in CivUtility.Communities)
        {
            places.AddRange(community.residents.Select(p => (p, "community " + community.parent.Label)));
        }
        foreach (Band band in bands.Where(b => b.mission != BandMission.Freed))
        {
            places.AddRange(band.pawns.Select(p => (p, $"band {band.mission} {band.Faction?.Name}")));
        }
        foreach (var group in places.GroupBy(p => p.pawn).Where(g => g.Count() > 1))
        {
            Log.Message(Line($"{label} DUPLICATE {group.Key.LabelShort}: {string.Join(" + ", group.Select(p => p.where))}"));
        }
        // Only meaningful in a world made this session: everyone in it should have come out of the factory.
        if (CivUtility.CreatedThisSession.Count > 0 && !GenCommandLine.CommandLineArgPassed("rimcivload"))
        {
            foreach (var (pawn, where) in places.Where(p => !CivUtility.CreatedThisSession.Contains(p.pawn)))
            {
                Log.Message(Line($"{label} UNMADE {pawn.LabelShort} ({pawn.kindDef?.defName}, {pawn.Faction?.Name}, age {pawn.ageTracker.AgeBiologicalYears}) in {where}"));
            }
        }
        foreach (var (pawn, where) in places.Where(p => p.pawn.Dead || p.pawn.Destroyed || p.pawn.Spawned || Find.WorldPawns.Contains(p.pawn)))
        {
            Log.Message(Line($"{label} ODD {pawn.LabelShort} in {where}: dead={pawn.Dead} destroyed={pawn.Destroyed} spawned={pawn.Spawned} worldPawn={Find.WorldPawns.Contains(pawn)} faction={pawn.Faction?.Name}"));
        }
    }

    internal static void ReportSettlerArrival(Community town)
    {
        if (running)
            Line($"SETTLED {town.parent.Label}: people={town.Population} food={town.food:0.00} nutrition, {town.FoodDays:0.00} days at arrival");
    }

    private static int CountPeople()
    {
        CivUtility.RefreshCommunities();
        return CivUtility.WorldPopulation + CivUtility.World.AwayCount + Find.WorldObjects.AllWorldObjects
            .OfType<Band>().Where(b => b.mission != BandMission.Freed).Sum(b => b.pawns.Count);
    }

    private static void Census(string label)
    {
        foreach (var group in CivUtility.Communities.GroupBy(c => c.Faction))
        {
            var pop = group.Sum(c => c.Population);
            Community capital = group.FirstOrDefault(c => c.IsCapital);
            string seat = capital == null ? "none" : $"{capital.parent.Label} pop={capital.Population}/{capital.Capacity} lvl={capital.level} imported={capital.FoodImportedPerDay:0.0}/d walls={capital.WallProgress:P0}";
            Log.Message(Line($"{label} {group.Key.Name} ({group.Key.def.defName}): settlements={group.Count()} pop={pop} food={group.Average(c => c.FoodDays):0}d wealth={group.Sum(c => c.Wealth):0} hungry={group.Count(c => c.hungryDays > 0)} capital {seat}"));
        }
        var bands = Find.WorldObjects.AllWorldObjects.OfType<Band>().ToList();
        CivUtility.RefreshCommunities();
        int inBands = bands.Where(b => b.mission != BandMission.Freed).Sum(b => b.pawns.Count);
        int colonists = hamletColonists;
        int accounted = CivUtility.WorldPopulation + inBands + CivUtility.World.AwayCount;
        int expected = startingPopulation + CivUtility.PeopleCreated - CivUtility.PeopleDied - CivUtility.PeopleLeft + colonists;
        if (accounted != CivUtility.World.CountedPopulation ||
            CivUtility.World.CanHaveMorePeople != (!RimCivMod.Settings.limitGrowth || accounted < CivUtility.WorldPopulationCap))
            throw new InvalidOperationException("Population limit disagrees with audit");
        if (expected != accounted)
        {
            ReportDuplicates(label, bands);
        }
        Log.Message(Line($"{label} AUDIT initial={startingPopulation} created={CivUtility.PeopleCreated} died={CivUtility.PeopleDied} left={CivUtility.PeopleLeft} joined={colonists} expected={expected} accounted={accounted} (communities {CivUtility.WorldPopulation}, bands {inBands}, away {CivUtility.World.AwayCount}) {(expected == accounted ? "OK" : "MISMATCH")}"));
        var towns = CivUtility.Communities.Where(c => !c.IsHamlet && !c.IsCapital).ToList();
        var seats = CivUtility.Communities.Where(c => c.IsCapital).ToList();
        int factionsWithTowns = CivUtility.Communities.Where(c => !c.IsHamlet).Select(c => c.Faction).Distinct().Count();
        Log.Message(Line($"{label} CAPITALS {seats.Count} for {factionsWithTowns} factions, two in one faction: {seats.GroupBy(c => c.Faction).Any(g => g.Count() > 1)}; avg capital pop {(seats.Count > 0 ? seats.Average(c => c.Population) : 0):0.0}, avg town pop {(towns.Count > 0 ? towns.Average(c => c.Population) : 0):0.0}, smallest town {(towns.Count > 0 ? towns.Min(c => c.Population) : 0)}; tributes sent {CivUtility.TributesSent} (delivered food {CivUtility.TributeFoodDelivered:0}, goods {CivUtility.TributeGoodsDelivered:0} silver), drifters {CivUtility.DriftersSent}, tribute bands now {bands.Count(b => b.mission == BandMission.Tribute)}"));
        var nonSeats = CivUtility.Communities.Where(c => !c.IsHamlet && !c.IsSeat).ToList();
        int inReachOfASeat = nonSeats.Count(t => CivUtility.Communities.Any(seat => seat.IsSeat && seat.Faction == t.Faction && Find.WorldGrid.ApproxDistanceInTiles(t.Tile, seat.Tile) <= seat.PullRange));
        var regionalSeats = CivUtility.Communities.Where(c => c.IsRegional).ToList();
        var placed = CivUtility.Communities.Where(c => !c.IsHamlet && c.seeded).ToList();
        Log.Message(Line($"{label} CROWDING above capacity x1.15: {placed.Count(c => c.Population > c.Capacity * 1.15f)}/{placed.Count}, migrants on the road {bands.Where(b => b.mission == BandMission.Migrate).Sum(b => b.pawns.Count)}, smallest regional {(regionalSeats.Count > 0 ? regionalSeats.Min(c => c.Population) : 0)}, towns with a role {CivUtility.Communities.Count(c => c.role != TownRole.Common)}"));
        var planned = CivUtility.Communities.Where(c => c.plannedSeat).ToList();
        Log.Message(Line($"{label} SEATS planned {planned.Count} (" + string.Join(", ", planned.Select(p => $"{p.parent.Label} {p.Population}p, serving {CivUtility.Communities.Count(t => !t.IsHamlet && !t.Pulls && t.Faction == p.Faction && Find.WorldGrid.ApproxDistanceInTiles(t.Tile, p.Tile) <= p.PullRange)} towns, imports {p.FoodImportedPerDay:0.0}")) + $"), open requests {CivUtility.World.seatRequests.Count}"));
        Log.Message(Line($"{label} REGIONALS {regionalSeats.Count} (" + string.Join(", ", regionalSeats.GroupBy(c => c.Faction.def.defName).Select(g => g.Key + "=" + g.Count())) + $"), avg pop {(regionalSeats.Count > 0 ? regionalSeats.Average(c => c.Population) : 0):0.0}, avg level {(regionalSeats.Count > 0 ? regionalSeats.Average(c => c.level) : 0):0.0}, food imported {(regionalSeats.Count > 0 ? regionalSeats.Average(c => c.FoodImportedPerDay) : 0):0.0}/day, researching {regionalSeats.Count(c => c.ResearchToday > 0f)}; towns in reach of a capital or regional city {inReachOfASeat}/{nonSeats.Count}"));
        var roleTowns = CivUtility.Communities.Where(c => !c.IsHamlet).ToList();
        var specialists = roleTowns.Where(c => c.IsSpecialist).ToList();
        Log.Message(Line($"{label} ROLES " + string.Join(", ", roleTowns.GroupBy(c => c.role).Select(g => g.Key + "=" + g.Count()))
            + $"; specialists avg food days {(specialists.Count > 0 ? specialists.Average(c => c.FoodDays) : 0):0.0}, hungry {specialists.Count(c => c.hungryDays > 0)}; food sent to them {CivUtility.SupplyFoodSent:0}; per town-day: "
            + string.Join(", ", CivUtility.RoleOutput.Select(r => $"{r.Key} food {(r.Value.days > 0 ? r.Value.food / r.Value.days : 0):0.0} materials {(r.Value.days > 0 ? r.Value.materials / r.Value.days : 0):0}"))
            + (routeHamlet != null ? $"; route {routeHamlet.Label} trips {CivUtility.RouteSends}, bands out {bands.Count(b => b.home == routeHamlet && (b.mission == BandMission.Supply || b.mission == BandMission.Convoy || b.mission == BandMission.Return))}" : "")));
        var caravans = bands.Where(b => b.mission == BandMission.Caravan).ToList();
        int fighters = CivUtility.Communities.Where(c => !c.IsHamlet).Sum(c => c.residents.Count(Arms.CanBearArms));
        int unarmed = CivUtility.Communities.Where(c => !c.IsHamlet).Sum(c => Arms.Unarmed(c.residents));
        int unarmored = CivUtility.Communities.Where(c => !c.IsHamlet).Sum(c => Arms.Unarmored(c.residents));
        string eras = string.Join(", ", CivUtility.Communities.Where(c => !c.IsHamlet).Select(c => c.Faction).Distinct().Select(f => f.def.defName + "=" + CivUtility.World.TechOf(f)));
        foreach (Community seat in CivUtility.Communities.Where(c => c.IsCapital))
        {
            TechLevel era = CivUtility.World.EraOf(seat.Faction, out float progress);
            float cost = Research.CostToLeave(era);
            string eta = seat.ResearchToday > 0.5f && cost < float.MaxValue ? $"{(1f - progress) * cost / seat.ResearchToday:0} days ({(1f - progress) * cost / seat.ResearchToday / 60f:0.0} years)" : "stalled";
            Log.Message(Line($"{label} RESEARCH {seat.Faction.def.defName}: {era} {progress:P0}, next costs {(cost < float.MaxValue ? cost.ToString("0") : "-")}, capital lvl {seat.level}/{(era < Research.Ceiling ? Research.LevelNeeded(era + 1) : 0)} (next level {seat.BuildShare:P0} built) pop {seat.Population}, caravan {(seat.Caravan != null ? seat.Caravan.pawns.Count.ToString() : "none")}, {seat.ResearchToday:0.0} points/day, next era in {eta}"));
        }
        var shops = CivUtility.Communities.Where(c => !c.IsHamlet).ToList();
        var busy = shops.Where(c => c.WorkshopJob != null).ToList();
        Log.Message(Line($"{label} JOBS {busy.Count}/{shops.Count} busy, avg done {(busy.Count > 0 ? busy.Average(c => c.WorkshopShare) : 0):P0}, workshop ticks/day avg {shops.Average(c => c.WorkshopTicksToday):0} (capitals {shops.Where(c => c.IsCapital).Select(c => c.WorkshopTicksToday).DefaultIfEmpty(0f).Average():0}); jobs: {string.Join(", ", busy.GroupBy(c => c.WorkshopJob.defName).OrderByDescending(g => g.Count()).Take(8).Select(g => $"{g.Key}x{g.Count()} ({Workshop.TicksPerUnit(g.First().WorkshopJob):0})"))}"));
        Log.Message(Line($"{label} WORKSHOPS made {CivUtility.GoodsMade} (firearms {CivUtility.FirearmsMade}, armour {CivUtility.ArmorMade}, against the rules {CivUtility.MadeAgainstRules}), armour worn {CivUtility.ArmorWorn}, fighters without armour {unarmored}; eras {eras}"));
        Log.Message(Line($"{label} ECONOMY weapons issued {CivUtility.WeaponsIssued}, unarmed fighters {unarmed}/{fighters}; caravans {caravans.Count} (crew {caravans.Sum(b => b.pawns.Count)}, unarmed crew {Arms.Unarmed(caravans.SelectMany(b => b.pawns))}, pack animals {caravans.Sum(b => b.livestock.Count)}, load {caravans.Sum(b => b.LoadMass):0}/{caravans.Sum(b => b.CarryCapacity):0} kg), stops made {CivUtility.CaravanStops}, goods left in towns {CivUtility.CaravanGoodsDelivered:0}; animals tamed {CivUtility.AnimalsTamed}, born {CivUtility.AnimalsBorn}, slaughtered {CivUtility.AnimalsSlaughtered}, kept {CivUtility.Communities.Where(c => !c.IsHamlet).Sum(c => c.livestock.Count)} (pack {CivUtility.Communities.Where(c => !c.IsHamlet).Sum(c => c.PackAnimals)})"));
        Log.Message(Line($"{label} TOTAL pop={CivUtility.WorldPopulation} bands={bands.Count} treaties={CivUtility.World.treaties.Count} mem={GC.GetTotalMemory(false) / 1048576}MB"));
        foreach (Community hamlet in CivUtility.Communities.Where(c => c.IsHamlet))
        {
            Log.Message(Line($"{label} hamlet {hamlet.parent.Label}: " + hamlet.CompInspectStringExtra().Replace("\n", " | ")));
        }
        foreach (Band band in bands)
        {
            Log.Message(Line($"{label}   band {band.mission} {band.Faction.Name}: {band.pawns.Count} people, tile {band.Tile} -> {band.destination}"));
        }
        Map home = Find.AnyPlayerHomeMap;
        var hostiles = home.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && p.HostileTo(Faction.OfPlayer)).ToList();
        int silver = home.listerThings.ThingsOfDef(ThingDefOf.Silver).Sum(t => t.stackCount);
        int pemmican = home.listerThings.ThingsOfDef(ThingDefOf.Pemmican).Sum(t => t.stackCount);
        int steel = home.listerThings.ThingsOfDef(ThingDefOf.Steel).Sum(t => t.stackCount);
        Log.Message(Line($"{label} home map: {home.mapPawns.FreeColonistsSpawnedCount} colonists, {hostiles.Count} hostile humans, silver {silver}, steel {steel}, pemmican {pemmican}"));
    }

    private static void CheckLand()
    {
        var byBiome = Find.WorldGrid.Surface.Tiles
            .Where(t => !t.WaterCovered && t.PrimaryBiome.canBuildBase)
            .GroupBy(t => t.PrimaryBiome.defName);
        foreach (var biome in byBiome)
        {
            double avg = biome.Take(200).Average(t => LandCapacity.BaseCapacity(t.tile));
            Log.Message(Line($"land {biome.Key}: avg capacity {avg:0.0} over {biome.Count()} tiles"));
        }
    }

    private static void CheckRealPeople()
    {
        Community sample = CivUtility.Communities.First();
        Pawn pawn = sample.residents.First();
        Log.Message(Line($"sample {sample.parent.Label}: {sample.Population} people, e.g. {pawn.Name} age {pawn.ageTracker.AgeBiologicalYears} kind {pawn.kindDef.defName} faction {pawn.Faction?.Name}"));
        bool anyInWorldPawns = CivUtility.Communities.SelectMany(c => c.residents).Any(p => Find.WorldPawns.Contains(p));
        Log.Message(Line("residents outside WorldPawns tick: " + !anyInWorldPawns));
    }

    private static void CheckDialog()
    {
        Pawn negotiator = PawnsFinder.AllMaps_FreeColonists.First();
        Faction faction = Find.FactionManager.AllFactionsVisible.First(DiplomacyDialog.CanNegotiate);
        DiaNode root = FactionDialogMaker.FactionDialogFor(negotiator, faction);
        DiaNode node = root.options.First(o => o.linkLateBind != null).linkLateBind();
        Log.Message(Line($"dialog for {faction.Name}: {node.options.Count} options"));
    }

    private static void CheckHamlet()
    {
        Map map = Find.AnyPlayerHomeMap;
        var colonists = map.mapPawns.FreeColonistsSpawned.Take(2).ToList();
        foreach (Pawn pawn in colonists)
        {
            pawn.DeSpawn();
        }
        Caravan caravan = CaravanMaker.MakeCaravan(colonists, Faction.OfPlayer, map.Tile, addToWorldPawnsIfNotAlready: true);
        Thing food = ThingMaker.MakeThing(ThingDefOf.Pemmican);
        food.stackCount = 200;
        CaravanInventoryUtility.GiveThing(caravan, food);
        if (TileFinder.TryFindPassableTileWithTraversalDistance(map.Tile, 3, 8, out PlanetTile tile, t => TileFinder.IsValidTileForNewSettlement(t)))
        {
            caravan.Tile = tile;
        }
        Hamlet hamlet = Hamlet.Found(caravan, colonists);
        hamletColonists += colonists.Count;
        Community community = hamlet.Community;
        // A quicktest colony is too small to staff a convoy, so grow this hamlet to a working size.
        for (int i = 0; i < 5; i++)
        {
            community.AddResidents(new[] { PopulationFactory.GenerateAdult(Faction.OfPlayer) });
        }
        community.stock.Add(ThingDefOf.Steel, 100f);
        community.policy.shipping = true;
        Log.Message(Line($"hamlet {hamlet.Label}: {community.Population} people, {community.food:0.0} nutrition, capacity {community.Capacity}"));
    }

    /// <summary>The same five people with the same food, left on different land.</summary>
    private static void CheckFoundingOnDifferentLand()
    {
        foreach (string biome in new[] { "TemperateForest", "Desert", "ExtremeDesert", "Tundra", "IceSheet" })
        {
            Tile tile = Find.WorldGrid.Surface.Tiles.FirstOrDefault(t => t.PrimaryBiome.defName == biome && TileFinder.IsValidTileForNewSettlement(t.tile));
            if (tile == null)
            {
                Log.Message(Line($"founding {biome}: no valid tile in this world"));
                continue;
            }
            var hamlet = (Hamlet)WorldObjectMaker.MakeWorldObject(RimCivDefOf.RimCiv_Hamlet);
            hamlet.Tile = tile.tile;
            hamlet.SetFaction(Faction.OfPlayer);
            hamlet.Name = biome;
            Find.WorldObjects.Add(hamlet);
            Community community = hamlet.Community;
            community.seeded = true;
            community.PrepareNewSettlement();
            for (int i = 0; i < 5; i++)
            {
                community.AddResidents(new[] { PopulationFactory.GenerateAdult(Faction.OfPlayer) });
            }
            community.food = 5 * Community.AdultNutritionPerDay * 20f;
            if (biome == "TemperateForest")
            {
                community.policy.focus = SettlementFocus.Materials;
            }
            foundings.Add(community);
            Log.Message(Line($"founding {biome}:\n  " + community.Land.Describe().Replace("\n", "\n  ")));
        }
    }

    private static Hamlet MakeDefendedHamlet(string name, PlanetTile tile)
    {
        var hamlet = (Hamlet)WorldObjectMaker.MakeWorldObject(RimCivDefOf.RimCiv_Hamlet);
        hamlet.Tile = tile;
        hamlet.SetFaction(Faction.OfPlayer);
        hamlet.Name = name;
        Find.WorldObjects.Add(hamlet);
        Community community = hamlet.Community;
        community.seeded = true;
        community.PrepareNewSettlement();
        for (int i = 0; i < 6; i++)
        {
            community.AddResidents(new[] { PopulationFactory.GenerateAdult(Faction.OfPlayer) });
        }
        community.food = 6 * Community.AdultNutritionPerDay * 20f;
        community.SetGarrison(community.residents.Take(3));
        Thing medicine = ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial);
        medicine.stackCount = 15;
        community.ReceiveSupplies(new[] { medicine });
        defended.Add(community);
        return hamlet;
    }

    /// <summary>One hamlet left to its garrison, one with a player caravan on the tile.</summary>
    private static void CheckHamletDefence()
    {
        Community attackers = CivUtility.Communities
            .Where(c => !c.IsHamlet && c.Faction.HostileTo(Faction.OfPlayer) && !CivUtility.World.HasTreaty(c.Faction, Faction.OfPlayer, t => t.preventsWar))
            .OrderByDescending(c => c.Workers.Count()).FirstOrDefault();
        List<Tile> tiles = Find.WorldGrid.Surface.Tiles.Where(t => t.PrimaryBiome.defName == "TemperateForest" && TileFinder.IsValidTileForNewSettlement(t.tile)).Skip(20).Take(40).ToList();
        if (attackers == null || tiles.Count < 40)
        {
            Log.Message(Line("defence: nobody hostile or no land to test on"));
            return;
        }
        Hamlet alone = MakeDefendedHamlet("Alone", tiles[0].tile);
        Hamlet backed = MakeDefendedHamlet("Backed", tiles[39].tile);
        Community community = alone.Community;
        Log.Message(Line($"defence start: {community.SoldierCount} soldiers, {community.Laborers.Count()} laborers, medicine {community.MedicineCount:0} = {community.MedicineDays:0} days"));

        Faction ally = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => DiplomacyDialog.CanNegotiate(f) && !f.HostileTo(Faction.OfPlayer) && CivUtility.Communities.Any(c => c.Faction == f && c.Workers.Count() >= 4));
        if (ally != null)
        {
            CivUtility.World.Sign(Faction.OfPlayer, ally, DefDatabase<TreatyDef>.GetNamed("RimCiv_DefensiveAlliance"));
        }
        Band first = attackers.MarchOn(community, 3);
        int aid = Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.mission == BandMission.Aid && b.target == alone);
        Log.Message(Line($"defence march: {first?.pawns.Count} fighters, about {first?.DaysToArrive:0} days, allies {ally?.Name ?? "none"} sent {aid} bands"));
        first?.ArriveNowForTest();

        Pawn scout = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        Pawn packAnimal = PawnGenerator.GeneratePawn(PawnKindDef.Named("Muffalo"), Faction.OfPlayer);
        Caravan caravan = CaravanMaker.MakeCaravan(new[] { scout, packAnimal }, Faction.OfPlayer, backed.Tile, addToWorldPawnsIfNotAlready: true);
        Band second = attackers.MarchOn(backed.Community, 3);
        Log.Message(Line($"defence caravan: {caravan.PawnsListForReading.Count} in caravan, {second?.pawns.Count} fighters coming"));
        second?.ArriveNowForTest();
    }

    /// <summary>The strongest faction's army against what one of its settlements could send alone.</summary>
    private static void CheckRally()
    {
        Community lead = CivUtility.Communities.Where(c => !c.IsHamlet && c.Faction.HostileTo(Faction.OfPlayer) && c.Fighters >= 3)
            .OrderByDescending(c => c.ArmyAvailable).FirstOrDefault();
        Community target = defended.FirstOrDefault(c => c.parent.Spawned);
        if (lead == null || target == null)
        {
            Log.Message(Line("rally: no army to raise"));
            return;
        }
        Log.Message(Line($"rally: {lead.parent.Label} of {lead.Faction.Name}, faction has {CivUtility.SettlementsOf(lead.Faction)} places, alone {lead.OwnWarband}, army {lead.ArmyAvailable}"));
        rallied = lead.MarchOn(target, lead.ArmyAvailable);
        var coming = Find.WorldObjects.AllWorldObjects.OfType<Band>().Where(b => b.mission == BandMission.Rally && b.Faction == lead.Faction).ToList();
        Log.Message(Line($"rally march: {rallied?.pawns.Count} at the muster, {coming.Sum(b => b.pawns.Count)} walking in from {coming.Count} places, marches in {rallied?.DaysToArrive:0.0} days"));
    }

    private static void CheckMaterials()
    {
        if (!EconomyDefs.IsRaw(ThingDefOf.WoodLog) || EconomyDefs.IsRaw(ThingDefOf.Silver) ||
            EconomyDefs.IsRaw(ThingDefOf.ComponentIndustrial) || EconomyDefs.IsRaw(ThingDefOf.Cloth) ||
            EconomyDefs.IsOre(ThingDefOf.WoodLog) || EconomyDefs.IsManufactured(ThingDefOf.WoodLog))
            throw new InvalidOperationException("Workshop material classification failed");
        Log.Message(Line("MATERIALS wood, currency and manufactured goods OK"));
        int tested = 0;
        foreach (var plan in WorkshopRecipe.ByProduct.Values.SelectMany(options => options))
        {
            var sample = new Stockpile();
            foreach (var input in plan.Inputs) sample.Add(input.Key, input.Value);
            ThingDef missing = plan.Inputs.Last().Key;
            sample.Take(missing, 1f);
            float before = sample.TotalCount;
            if (plan.TryPay(sample) || sample.TotalCount != before)
                throw new InvalidOperationException("Partial payment for " + plan.Source.defName);
            sample.Add(missing, 1f);
            if (!plan.TryPay(sample) || sample.TotalCount != 0f || plan.Batch < 1 || plan.Work <= 0f)
                throw new InvalidOperationException("Incorrect cost for " + plan.Source.defName);
            tested++;
        }
        Log.Message(Line($"RECIPES {tested} complete and insufficient payment checks OK"));
    }

    private static void CheckRelief()
    {
        if (Community.ReliefDeficit(5f, 10f, 30f) != 0f || Community.ReliefDeficit(5f, 10f, 12f) != 18f ||
            Community.SupplyLoad(3f, 20f, 50f, 1f, 1f) != 3f ||
            Community.SupplyLoad(50f, 2f, 50f, 1f, 1f) != 2f ||
            Community.SupplyLoad(50f, 20f, 10f, 0.5f, 2f) != 2.5f ||
            Community.SupplyLoad(50f, 20f, 10f, 1f, 0f) != 0f)
            throw new InvalidOperationException("Food shipment exceeded available surplus, need or capacity");
        Log.Message(Line("RELIEF reserve, incoming, shortage and mass checks OK"));
    }

    internal static void CheckShipment(Band band, float spare, float wanted)
    {
        if (!running) return;
        if (band.food <= 0f || band.food > spare + 0.001f || band.food > wanted + 0.001f ||
            band.LoadMass > band.CarryCapacity + 0.001f)
            throw new InvalidOperationException("Invalid supply load");
    }

    private static void CheckStrategy()
    {
        if (FactionStrategy.Caution(1f, 1f) <= FactionStrategy.Caution(1f, 0f))
            throw new InvalidOperationException("Recent losses did not increase caution");

        int sources = 0;
        float packedDays = ExpansionPlan.Provisions(3) / (3 * Community.AdultNutritionPerDay);
        int tooFar = Mathf.CeilToInt(packedDays / Band.EstimatedTravelDays(1)) + 1;
        foreach (Community origin in CivUtility.Communities.Where(c => !c.IsHamlet && c.CanFoundWith(3)))
        {
            if (ExpansionPlan.CanSupport(origin, origin.Tile, 3, tooFar))
                throw new InvalidOperationException("Settlers approved without enough food for travel");
            float stock = origin.food;
            try
            {
                origin.food = ExpansionPlan.Provisions(3);
                if (origin.CanFoundWith(3))
                    throw new InvalidOperationException("Settlers would leave the community without food");
                origin.food = 0f;
                if (origin.OwnWarband > 0)
                    throw new InvalidOperationException("Unprovisioned march approved");
            }
            finally { origin.food = stock; }
            sources++;
        }
        Log.Message(Line($"STRATEGY loss caution OK; checked home reserves, travel food and recruitment for {sources} eligible sources"));
    }

    /// <summary>What each faction wants, and where its best-placed settlement would send settlers.</summary>
    private static void CheckExpansion()
    {
        foreach (var group in CivUtility.Communities.Where(c => !c.IsHamlet).GroupBy(c => c.Faction).Take(5))
        {
            Community parent = group.OrderByDescending(c => c.Population).First();
            var clock = Stopwatch.StartNew();
            bool ok = ExpansionPlan.TryChoose(parent, 5, out PlanetTile site, out ExpansionGoal goal, out int candidates);
            string where = ok ? $"capacity {TileProfile.Get(site).capacity}, {TileProfile.Get(site).biome.defName}, ores {TileProfile.Get(site).ores.Count}, {Find.WorldGrid.TraversalDistanceBetween(parent.Tile, site)} tiles" : "nowhere";
            Log.Message(Line($"expansion {group.Key.Name}: goal {goal}, {candidates} candidates, chose {where} in {clock.ElapsedMilliseconds}ms"));
        }
    }

    private static void CheckContracts()
    {
        Faction partner = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => DiplomacyDialog.CanNegotiate(f) && !f.HostileTo(Faction.OfPlayer)
            && CivUtility.Communities.Any(c => c.Faction == f && c.Workers.Count() >= 6 && c.stock.Count(ThingDefOf.WoodLog) >= 20f));
        Map map = Find.AnyPlayerHomeMap;
        if (partner == null || map == null)
        {
            Log.Message(Line("contract: no trade partner"));
            return;
        }
        Log.Message(Line($"contract: {map.listerThings.ThingsOfDef(ThingDefOf.Silver).Count(t => t.IsForbidden(Faction.OfPlayer))} of {map.listerThings.ThingsOfDef(ThingDefOf.Silver).Count} silver stacks are forbidden"));
        foreach (Thing silver in map.listerThings.ThingsOfDef(ThingDefOf.Silver))
        {
            silver.SetForbidden(false, warnOnFail: false);
        }
        CivUtility.World.Sign(Faction.OfPlayer, partner, DefDatabase<TreatyDef>.GetNamed("RimCiv_TradeAgreement"));
        CivUtility.World.contracts.Add(new TradeContract { partner = partner, good = ThingDefOf.WoodLog, count = 40, intervalDays = 10, payment = ThingDefOf.Silver, destination = map.Parent });
        Log.Message(Line($"contract with {partner.Name}: wood {map.listerThings.ThingsOfDef(ThingDefOf.WoodLog).Sum(t => t.stackCount)}, silver {map.listerThings.ThingsOfDef(ThingDefOf.Silver).Sum(t => t.stackCount)}, price {CivUtility.World.contracts[0].PricePerDelivery}"));
    }

    private static void CheckWalls()
    {
        walled = foundings.FirstOrDefault(c => c.parent.Label == "TemperateForest");
        if (walled != null)
        {
            walled.policy.walls = WallPlan.Palisade;
            walled.stock.Add(ThingDefOf.WoodLog, 100f);
        }
        Community finished = defended.FirstOrDefault();
        Log.Message(Line($"walls: bonus before {finished?.WallBonus:0.00}"));
        finished?.FinishWallsForTest();
        Log.Message(Line($"walls: bonus finished {finished?.WallBonus:0.00}, needed {finished?.WallCellsNeeded:0} cells"));
    }

    private static void CheckEras()
    {
        Faction faction = CivUtility.Communities.Where(c => !c.IsHamlet).Select(c => c.Faction).Distinct().OrderBy(f => f.def.techLevel).FirstOrDefault();
        if (faction == null)
        {
            return;
        }
        TechLevel before = CivUtility.World.TechOf(faction);
        float power = CivUtility.World.TechPower(faction);
        CivUtility.World.AddLearning(faction, 20000f);
        Log.Message(Line($"era {faction.Name}: {before} power {power:0.0} -> {CivUtility.World.TechOf(faction)} power {CivUtility.World.TechPower(faction):0.0}, goods {string.Join(",", TechGoods.For(before).Take(5).Select(d => d.defName))} -> {TechGoods.For(CivUtility.World.TechOf(faction)).Count} kinds"));
    }

    private static void CheckMerchants()
    {
        Map map = Find.AnyPlayerHomeMap;
        var traders = CivUtility.Communities.Where(c => !c.IsHamlet && !c.Faction.HostileTo(Faction.OfPlayer) && !c.Faction.def.visitorTraderKinds.NullOrEmpty() && c.Workers.Count() >= 4)
            .OrderByDescending(c => c.Wealth).Take(8).ToList();
        Community seller = traders.FirstOrDefault();
        Community buyer = traders.FirstOrDefault(c => c.Faction != seller?.Faction && !c.Faction.HostileTo(seller.Faction));
        if (seller == null)
        {
            Log.Message(Line("merchant: nobody to send"));
            return;
        }
        seller.stock.Add(ThingDefOf.MedicineHerbal, 10f);
        Band toPlayer = seller.SendMerchantsTo(map.Parent);
        Log.Message(Line($"merchant to player from {seller.parent.Label}: {toPlayer?.pawns.Count} people, cargo {string.Join(",", toPlayer?.cargo.items.Select(i => i.Key.defName + "=" + i.Value.ToString("0")) ?? new string[0])}"));
        toPlayer?.ArriveNowForTest();
        merchantHome = seller;
        merchantGoodsBefore = seller.Wealth;
        if (buyer != null)
        {
            float wealth = buyer.Wealth;
            Band toBuyer = buyer == seller ? null : seller.SendMerchantsTo(buyer.parent);
            Log.Message(Line($"merchant to {buyer.parent.Label}: {toBuyer?.pawns.Count} people, carrying {toBuyer?.cargo.MarketValue:0} silver of goods, buyer wealth {wealth:0}"));
            toBuyer?.ArriveNowForTest();
        }
    }

    /// <summary>Wars on several fronts make a rival cheaper, then free, then make it come to the player and pay.</summary>
    private static void CheckPressure()
    {
        Faction player = Faction.OfPlayer;
        Pressure pressure = CivUtility.World.pressure;
        TreatyDef pact = DefDatabase<TreatyDef>.GetNamed("RimCiv_NonAggression");
        TreatyDef alliance = DefDatabase<TreatyDef>.GetNamed("RimCiv_DefensiveAlliance");
        var major = Find.FactionManager.AllFactionsListForReading.Where(f => DiplomacyDialog.CanNegotiate(f) && CivUtility.Communities.Any(c => c.Faction == f && c.seeded)).ToList();
        Faction rival = major.FirstOrDefault(f => f.HostileTo(player) && CivUtility.World.GetTreaty(player, f, pact) == null);
        Faction friend = major.FirstOrDefault(f => !f.HostileTo(player) && f != rival && CivUtility.World.GetTreaty(player, f, alliance) == null);
        Faction spare = major.FirstOrDefault(f => f != rival && f != friend && !f.HostileTo(player) && CivUtility.World.GetTreaty(player, f, alliance) == null);
        if (rival == null || friend == null)
        {
            Log.Message(Line($"pressure: nobody to test (rival {rival?.Name}, friend {friend?.Name})"));
            return;
        }
        Log.Message(Line($"pressure calm: {rival.Name} urgency {pressure.Of(rival):0.00}, pact price {PactTerms.Price(pact, rival, null)}, needs goodwill {PactTerms.NeededGoodwill(pact, rival)}"));

        var others = major.Where(f => f != rival && f != friend).Take(3).ToList();
        if (others.Count < 3)
        {
            Log.Message(Line($"pressure: only {others.Count} other factions in this world, skipped"));
            return;
        }
        pressure.Record(rival, others[0], 0, false);
        pressure.Check();
        Log.Message(Line($"pressure one war: urgency {pressure.Of(rival):0.00}, pact price {PactTerms.Price(pact, rival, null)}"));
        pressure.Record(rival, others[1], 0, false);
        pressure.Check();
        Log.Message(Line($"pressure two wars: urgency {pressure.Of(rival):0.00}, pact price {PactTerms.Price(pact, rival, null)}, letters {Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_PactOffer>().Count()}"));

        Community store = CivUtility.Communities.First(c => c.Faction == rival && c.seeded);
        store.stock.Add(ThingDefOf.Silver, 2000f);
        pressure.Record(rival, others[2], 40, true);
        pressure.Check();
        var offer = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_PactOffer>().FirstOrDefault(l => l.relatedFaction == rival);
        Log.Message(Line($"pressure three wars: urgency {pressure.Of(rival):0.00}, offer {offer?.treaty.defName}, price {offer?.price}, arrest risk {Emissary.ArrestChance(rival):P0}, text: {offer?.Text.ToString().Replace("\n", " ")}"));
        if (offer != null)
        {
            int before = Find.AnyPlayerHomeMap.listerThings.ThingsOfDef(ThingDefOf.Silver).Sum(t => t.stackCount);
            offer.Choices.First().action();
            Band carrier = Find.WorldObjects.AllWorldObjects.OfType<Band>().LastOrDefault(b => b.mission == BandMission.Trade && b.Faction == rival);
            float carried = carrier?.cargo.Count(ThingDefOf.Silver) ?? 0f;
            carrier?.ArriveNowForTest();
            int after = Find.AnyPlayerHomeMap.listerThings.ThingsOfDef(ThingDefOf.Silver).Sum(t => t.stackCount);
            Log.Message(Line($"offer accepted: treaty {CivUtility.World.GetTreaty(player, rival, pact) != null}, hostile {rival.HostileTo(player)}, letter gone {!Find.LetterStack.LettersListForReading.Contains(offer)}, carried {carried:0}, home silver {before}->{after}"));
        }

        friend.TryAffectGoodwillWith(player, 30 - friend.GoodwillWith(player), canSendMessage: false, canSendHostilityLetter: false);
        Log.Message(Line($"friend at 30 calm: alliance needs {PactTerms.NeededGoodwill(alliance, friend)}"));
        foreach (Faction enemy in others)
        {
            pressure.Record(friend, enemy, 40, true);
        }
        pressure.Check();
        var call = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_PactOffer>().FirstOrDefault(l => l.relatedFaction == friend);
        Log.Message(Line($"friend in trouble: urgency {pressure.Of(friend):0.00}, alliance needs {PactTerms.NeededGoodwill(alliance, friend)}, offer {call?.treaty.defName}, price {call?.price}"));
        if (spare != null)
        {
            foreach (Faction enemy in others.Where(f => f != spare).Append(rival))
            {
                pressure.Record(spare, enemy, 40, true);
            }
            pressure.Check();
            Log.Message(Line($"offers left for the save: {Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_PactOffer>().Count()}"));
        }
    }

    /// <summary>With storyteller raids off, only the world attacks; other threats ease off during a war.</summary>
    private static void CheckHomeFront()
    {
        Map map = Find.AnyPlayerHomeMap;
        HomeFront front = CivUtility.World.homeFront;
        RimCivMod.Settings.worldRaidsOnly = true;
        RimCivMod.Settings.homeRaidDays = 3f;
        front.graceDays = 0;
        int raids = Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.mission == BandMission.Raid);
        bool human = IncidentDefOf.RaidEnemy.Worker.TryExecute(new IncidentParms { target = map, points = 500f, faction = RaidFactionForTest(map) });
        int after = Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.mission == BandMission.Raid);
        Log.Message(Line($"storyteller human raid with the setting on: fired={human}, raid bands {raids}->{after}, sources in reach {CivUtility.RaidSources(map).Count()}"));

        bool sent = front.TryAttack();
        int total = Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.mission == BandMission.Raid);
        Log.Message(Line($"world attack: sent={sent}, raid bands {after}->{total}, under attack={front.UnderAttack}, attacks so far {front.attacksSent}"));

        RimCivMod.Settings.warRelief = 1f;
        bool threat = DefDatabase<IncidentDef>.GetNamed("Infestation").Worker.TryExecute(new IncidentParms { target = map, points = 500f });
        RimCivMod.Settings.warRelief = 0.5f;
        Log.Message(Line($"infestation at full relief during a war: fired={threat}"));
    }

    private static Faction RaidFactionForTest(Map map) => CivUtility.RaidSources(map).Select(c => c.Faction).FirstOrDefault();

    private static Caravan MakeEnvoys(PlanetTile tile, int silver)
    {
        Pawn speaker = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        while (speaker.skills.GetSkill(SkillDefOf.Social).TotallyDisabled)
        {
            Log.Message(Line($"envoy: generated {speaker.LabelShort}, who can't talk; trying another"));
            Find.WorldPawns.PassToWorld(speaker, PawnDiscardDecideMode.Discard);
            speaker = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        }
        Pawn packAnimal = PawnGenerator.GeneratePawn(PawnKindDef.Named("Muffalo"), Faction.OfPlayer);
        Caravan caravan = CaravanMaker.MakeCaravan(new[] { speaker, packAnimal }, Faction.OfPlayer, tile, addToWorldPawnsIfNotAlready: true);
        Thing money = ThingMaker.MakeThing(ThingDefOf.Silver);
        money.stackCount = silver;
        CaravanInventoryUtility.GiveThing(caravan, money);
        return caravan;
    }

    /// <summary>A caravan negotiates and pays on the spot; a hostile settlement seizes an envoy.</summary>
    private static void CheckEnvoys()
    {
        Faction player = Faction.OfPlayer;
        envoyTarget = Find.WorldObjects.Settlements.FirstOrDefault(s => s.Faction != player && DiplomacyDialog.CanNegotiate(s.Faction) && !s.Faction.HostileTo(player)
            && s.GetComponent<Community>()?.seeded == true && !s.HasMap);
        if (envoyTarget != null)
        {
            envoys = MakeEnvoys(envoyTarget.Tile, 3000);
            envoyTreaty = DefDatabase<TreatyDef>.GetNamed("RimCiv_NonAggression");
            envoyStoreBefore = envoyTarget.GetComponent<Community>().stock.Count(ThingDefOf.Silver);
            int offered = CaravanArrivalAction_Negotiate.GetFloatMenuOptions(envoys, envoyTarget).Count();
            Emissary.Arrive(envoys, envoyTarget);
            bool opened = Find.WindowStack.WindowOfType<Dialog_Negotiation>() != null;
            var talk = new Negotiation(Emissary.Negotiator(envoys), envoyTarget.Faction, new Purse(envoys), envoys.Tile, envoyTarget.GetComponent<Community>());
            DiaNode node = DiplomacyDialog.Root(talk, null);
            DiaOption propose = node.options.First(o => Traverse.Create(o).Field("text").GetValue<string>().Contains(envoyTreaty.LabelCap));
            propose.action();
            Log.Message(Line($"envoy at {envoyTarget.Label}: menu options {offered}, dialog {opened}, {node.options.Count} options, purse {talk.purse.Value:0}, pay window {Find.WindowStack.WindowOfType<Dialog_Pay>() != null}"));
        }

        Community camp = CivUtility.Communities.FirstOrDefault(c => !c.IsHamlet && c.seeded && c.parent is Settlement && c.Faction.HostileTo(player) && DiplomacyDialog.CanNegotiate(c.Faction));
        if (camp == null)
        {
            Log.Message(Line("envoy: no hostile settlement to visit"));
            return;
        }
        var hostile = (Settlement)camp.parent;
        Caravan flag = MakeEnvoys(hostile.Tile, 200);
        Faction enemy = camp.Faction;
        enemy.TryAffectGoodwillWith(player, -100 - enemy.GoodwillWith(player), canSendMessage: false, canSendHostilityLetter: false);
        string refused = CaravanArrivalAction_Negotiate.GetFloatMenuOptions(flag, hostile).First().Label;
        enemy.TryAffectGoodwillWith(player, PactTerms.LowestGoodwill(enemy) - enemy.GoodwillWith(player), canSendMessage: false, canSendHostilityLetter: false);
        string allowed = CaravanArrivalAction_Negotiate.GetFloatMenuOptions(flag, hostile).First().Label;
        Log.Message(Line($"envoy to {enemy.Name}: at -100 '{refused}'; at {enemy.GoodwillWith(player)} '{allowed}', risk {Emissary.ArrestChance(enemy):P0}"));
        float silver = camp.stock.Count(ThingDefOf.Silver);
        int held = camp.captives.Count;
        int animals = camp.livestock.Count;
        Emissary.Seize(flag, camp);
        Log.Message(Line($"envoy seized: caravan destroyed={flag.Destroyed}, captives {held}->{camp.captives.Count}, livestock {animals}->{camp.livestock.Count}, silver {silver:0}->{camp.stock.Count(ThingDefOf.Silver):0}, prisoner={camp.captives.Last().IsPrisoner}"));
    }

    private static void FinishEnvoys()
    {
        var pay = Find.WindowStack.WindowOfType<Dialog_Pay>();
        if (pay != null)
        {
            Community host = envoyTarget.GetComponent<Community>();
            float before = new Purse(envoys).Value;
            pay.SelectEnoughForTest();
            pay.Confirm();
            Treaty signed = CivUtility.World.GetTreaty(Faction.OfPlayer, envoyTarget.Faction, envoyTreaty);
            Log.Message(Line($"envoy paid: treaty={signed != null}, caravan {before:0}->{new Purse(envoys).Value:0}, {envoyTarget.Label} silver {envoyStoreBefore:0}->{host.stock.Count(ThingDefOf.Silver):0}"));
            CivUtility.World.Break(signed, Faction.OfPlayer);
        }
        CloseTestWindows();

        Map map = Find.AnyPlayerHomeMap;
        Pawn visitor = map.mapPawns.AllPawnsSpawned.FirstOrDefault(FloatMenuOptionProvider_Diplomacy.IsVisitor);
        Pawn speaker = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => !p.skills.GetSkill(SkillDefOf.Social).TotallyDisabled && !p.Downed);
        Log.Message(Line($"visitor to talk to: {visitor?.LabelShort ?? "none"}, speaker {speaker?.LabelShort ?? "none"}"));
        if (visitor != null && speaker != null)
        {
            Job job = JobMaker.MakeJob(RimCivDefOf.RimCiv_TalkToVisitor, visitor);
            job.playerForced = true;
            speaker.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            visitorCalled = true;
        }
    }

    private static void ReportVisitorTalk()
    {
        if (visitorCalled)
        {
            Log.Message(Line($"visitor talk: dialog open={Find.WindowStack.WindowOfType<Dialog_Negotiation>() != null}"));
        }
        CloseTestWindows();
    }

    private static void CloseTestWindows()
    {
        foreach (Window window in Find.WindowStack.Windows.Where(w => w is Dialog_Negotiation || w is Dialog_MessageBox || w is Dialog_Pay).ToList())
        {
            window.Close(false);
        }
    }

    private static void ReportContracts(int day)
    {
        if (walled != null)
        {
            Log.Message(Line($"walls day{day}: {walled.WallProgress:P0} built, wood {walled.stock.Count(ThingDefOf.WoodLog):0}, bonus {walled.WallBonus:0.00}"));
        }
        foreach (Pawn seller in Find.AnyPlayerHomeMap.mapPawns.AllPawnsSpawned.Where(p => p.trader?.traderKind != null))
        {
            Log.Message(Line($"merchant day{day} on map: {seller.LabelShort}, canTrade={seller.trader.CanTradeNow}, goods {string.Join(",", seller.trader.Goods.Select(t => t.def.defName + "=" + t.stackCount))}"));
        }
        if (merchantHome != null)
        {
            Log.Message(Line($"merchant day{day}: {merchantHome.parent.Label} wealth {merchantHome.Wealth:0} (was {merchantGoodsBefore:0}), people {merchantHome.Population}, away {CivUtility.World.AwayCount}"));
        }
        int made = CivUtility.Communities.Sum(c => c.stock.items.Count(i => TechGoods.IsManufactured(i.Key) && i.Value >= 1f));
        Log.Message(Line($"workshops day{day}: {made} stocks of made goods in the world; walls planned in {CivUtility.Communities.Count(c => c.policy.walls != WallPlan.None)} places"));
        Map map = Find.AnyPlayerHomeMap;
        foreach (Band band in Find.WorldObjects.AllWorldObjects.OfType<Band>().Where(b => b.mission == BandMission.Trade).ToList())
        {
            Log.Message(Line($"contract day{day}: {band.pawns.Count} porters from {band.home?.Label}, cargo {string.Join(",", band.cargo.items.Select(i => i.Key.defName + "=" + i.Value.ToString("0")))}"));
            band.ArriveNowForTest();
        }
        foreach (Band band in Find.WorldObjects.AllWorldObjects.OfType<Band>().Where(b => b.mission == BandMission.Return && b.tradeGood != null))
        {
            Log.Message(Line($"contract day{day}: going home with {string.Join(",", band.cargo.items.Select(i => i.Key.defName + "=" + i.Value.ToString("0")))}"));
        }
        Log.Message(Line($"contract day{day}: map wood {map.listerThings.ThingsOfDef(ThingDefOf.WoodLog).Sum(t => t.stackCount)}, silver {map.listerThings.ThingsOfDef(ThingDefOf.Silver).Sum(t => t.stackCount)}, contracts {CivUtility.World.contracts.Count}"));
    }

    private static void ReportBattlefield(int hour)
    {
        foreach (Map map in Find.Maps.Where(m => m.Parent is CaravansBattlefield))
        {
            var humans = map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike).ToList();
            int enemies = humans.Count(p => p.HostileTo(Faction.OfPlayer) && !p.Downed);
            int downed = humans.Count(p => p.Downed);
            Log.Message(Line($"defence hour{hour} battlefield: {map.mapPawns.FreeColonistsSpawnedCount} colonists, {enemies} enemies standing, {downed} downed, lords {map.lordManager.lords.Count}, won={((CaravansBattlefield)map.Parent).WonBattle}, size {map.Size.x}"));
        }
        Log.Message(Line($"defence hour{hour}: maps {Find.Maps.Count}, player caravans {Find.WorldObjects.Caravans.Count(c => c.IsPlayerControlled)}"));
        foreach (Pawn seller in Find.AnyPlayerHomeMap.mapPawns.AllPawnsSpawned.Where(p => p.trader?.traderKind != null))
        {
            Log.Message(Line($"merchant hour{hour}: {seller.LabelShort} of {seller.Faction?.Name}, canTrade={seller.trader.CanTradeNow}, lord {seller.GetLord()?.LordJob?.GetType().Name}, goods {string.Join(",", seller.trader.Goods.Select(t => t.def.defName + "=" + t.stackCount))}"));
        }
        Log.Message(Line($"merchant hour{hour}: bands {Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.mission == BandMission.Merchant)}"));
    }

    /// <summary>Ransoms the first captive, then plants another in the base the test is about to attack.</summary>
    private static void ReportCaptives(int day)
    {
        foreach (Band band in Find.WorldObjects.AllWorldObjects.OfType<Band>().Where(b => b.captives.Count > 0 || b.livestock.Count > 0 || b.mission == BandMission.Freed).ToList())
        {
            Log.Message(Line($"captive day{day} band {band.mission}: {band.pawns.Count} people, {band.captives.Count} captives, {band.livestock.Count} animals"));
            band.ArriveNowForTest();
            band.SkipToHome();
        }
        var held = CivUtility.World.AllCaptives.ToList();
        Log.Message(Line($"captive day{day}: {held.Count} held: {string.Join(", ", held.Select(c => c.pawn.LabelShort + " at " + c.holder.parent.Label + " ransom " + Community.RansomFor(c.pawn)))}"));
        if (held.Count > 0 && !ransomDone)
        {
            ransomDone = true;
            var first = held[0];
            float silver = first.holder.stock.Count(ThingDefOf.Silver);
            first.holder.stock.Add(ThingDefOf.Silver, Community.RansomFor(first.pawn));
            first.holder.Ransom(first.pawn, Find.AnyPlayerHomeMap);
            Log.Message(Line($"captive ransom: {first.pawn.LabelShort} freed, {first.holder.parent.Label} silver {silver:0} -> {first.holder.stock.Count(ThingDefOf.Silver):0}, prisoner={first.pawn.IsPrisoner}"));
        }
    }

    private static void ReportDefence(int day)
    {
        ReportCaptives(day);
        foreach (Community c in defended)
        {
            string state = c.parent.Spawned ? $"pop={c.Population} soldiers={c.SoldierCount} medicine={c.MedicineCount:0.0} food={c.FoodDays:0} goods={c.Wealth:0}" : "GONE";
            Log.Message(Line($"defence day{day} {c.parent.Label}: {state}"));
        }
        Log.Message(Line("defence letters: " + string.Join(" | ", Find.LetterStack.LettersListForReading.Select(l => l.Label.ToString()).Where(l => l.Contains("Alone") || l.Contains("Backed")))));
    }

    private static void ReportFoundings(int day)
    {
        ReportDefence(day);
        ReportContracts(day);
        if (rallied != null)
        {
            Log.Message(Line($"rally day{day}: {rallied.pawns.Count} in the army, mustering={rallied.Mustering}, spawned={rallied.Spawned}"));
        }
        if (day == 2)
        {
            // Exhausts the forest's ore, so its Materials focus has to go and find some.
            Community miners = foundings.FirstOrDefault(c => c.policy.focus == SettlementFocus.Materials);
            if (miners != null)
            {
                foreach (TileProfile.OreDeposit ore in miners.Land.ores)
                {
                    CivUtility.World.AddMined(miners.Tile, ore.thing, ore.reserve);
                }
            }
        }
        foreach (Band band in Find.WorldObjects.AllWorldObjects.OfType<Band>().Where(b => b.mission == BandMission.Expedition || b.mission == BandMission.Convoy))
        {
            Log.Message(Line($"day{day} {band.mission}: {band.pawns.Count} people at {band.Tile} -> {band.destination}, food {band.food:0}, cargo {string.Join(",", band.cargo.items.Select(i => i.Key.defName + "=" + i.Value.ToString("0")))}"));
        }
        if (day == 24)
        {
            Community desert = foundings.FirstOrDefault(c => c.parent.Label == "Desert" && c.parent.Spawned);
            if (desert != null)
            {
                Thing aid = ThingMaker.MakeThing(ThingDefOf.Pemmican);
                aid.stackCount = 300;
                float before = desert.FoodDays;
                desert.ReceiveSupplies(new[] { aid });
                Log.Message(Line($"aid to Desert: foodDays {before:0} -> {desert.FoodDays:0}"));
            }
        }
        if (day > 12 && day % 8 != 0)
        {
            return;
        }
        foreach (Community c in foundings)
        {
            string state = c.parent.Spawned ? $"pop={c.Population} foodDays={c.FoodDays:0} made={c.FoodMadePerDay:0.0} need={c.DailyNeed:0.0} [{c.FoodBreakdown}] sown={c.SownCells:0} nextHarvest={c.NextHarvestDays:0} hungry={c.hungryDays} wellbeing={c.wellbeing:0.00} lvl={c.level} stock={string.Join(",", c.stock.items.Select(i => i.Key.defName + "=" + i.Value.ToString("0")))}" : "GONE";
            Log.Message(Line($"day{day} {c.parent.Label}: {state}"));
        }
    }

    private static void CheckTreaties()
    {
        var world = CivUtility.World;
        Map map = Find.AnyPlayerHomeMap;
        Faction hostile = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => DiplomacyDialog.CanNegotiate(f) && f.HostileTo(Faction.OfPlayer) && CivUtility.SettlementsOf(f) > 0);
        TreatyDef pact = DefDatabase<TreatyDef>.GetNamed("RimCiv_NonAggression");
        if (hostile != null)
        {
            world.Sign(Faction.OfPlayer, hostile, pact);
            bool raidBlocked = !CivUtility.TrySendRaid(map, hostile, 800f);
            Log.Message(Line($"pact with {hostile.Name}: stillHostile={hostile.HostileTo(Faction.OfPlayer)} goodwill={hostile.GoodwillWith(Faction.OfPlayer)} raidBlocked={raidBlocked}"));
            int before = hostile.GoodwillWith(Faction.OfPlayer);
            world.Break(world.GetTreaty(Faction.OfPlayer, hostile, pact), Faction.OfPlayer);
            Log.Message(Line($"pact broken: goodwill {before}->{hostile.GoodwillWith(Faction.OfPlayer)} treaties={world.treaties.Count}"));
        }

        Community source = CivUtility.Communities.Where(c => !c.IsHamlet && !c.Faction.HostileTo(Faction.OfPlayer) && c.seeded && c.Population >= 6)
            .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(map.Tile, c.Tile)).FirstOrDefault();
        if (source != null)
        {
            world.Sign(Faction.OfPlayer, source.Faction, DefDatabase<TreatyDef>.GetNamed("RimCiv_MigrationAccord"));
            var leaving = source.TakeAdults(2);
            Band.Depart(BandMission.Immigrate, leaving, source, map.Parent, 0f);
            Log.Message(Line($"immigrants: {leaving.Count} left {source.parent.Label} ({source.Faction.Name}) for the player"));
        }
    }

    private static void CheckRaid()
    {
        Map map = Find.AnyPlayerHomeMap;
        Faction hostile = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer) && CivUtility.SettlementsOf(f) > 0);
        if (hostile == null)
        {
            Log.Message(Line("raid: no hostile faction with settlements"));
            return;
        }
        int before = CivUtility.WorldPopulation;
        var parms = new IncidentParms { target = map, faction = hostile, points = 800f };
        bool ok = IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
        int bands = Find.WorldObjects.AllWorldObjects.OfType<Band>().Count(b => b.mission == BandMission.Raid);
        int walking = Find.WorldObjects.AllWorldObjects.OfType<Band>().Where(b => b.mission == BandMission.Raid).Sum(b => b.pawns.Count);
        Log.Message(Line($"raid via {hostile.Name}: executed={ok} raidBands={bands} walking={walking} pop {before}->{CivUtility.WorldPopulation}"));
    }

    private static void CheckSettlementAttack()
    {
        Community target = CivUtility.Communities.Where(c => !c.IsHamlet && c.Faction.HostileTo(Faction.OfPlayer)).OrderByDescending(c => c.Population).FirstOrDefault();
        if (target == null)
        {
            Log.Message(Line("attack: no hostile community"));
            return;
        }
        Pawn prisoner = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        prisoner.guest?.SetGuestStatus(target.Faction, GuestStatus.Prisoner);
        target.TakeCaptive(prisoner);
        Log.Message(Line($"attack: {prisoner.LabelShort} held at {target.parent.Label}, prisoner={prisoner.IsPrisoner}"));
        checkedPrisoner = prisoner;
        int before = target.Population;
        float storedValue = target.Wealth;
        int fighting = target.residents.Count(p => p.ageTracker.AgeBiologicalYears >= 13);
        var parent = (MapParent)target.parent;
        // A small field limit, so even a test-sized settlement has to fight in waves.
        SiegeWaves.maxOnField = 6;
        Map map = GetOrGenerateMapUtility.GetOrGenerateMap(parent.Tile, Find.World.info.initialMapSize, parent.def);
        var onMap = map.mapPawns.SpawnedPawnsInFaction(target.Faction).ToList();
        Log.Message(Line($"attack stock: {storedValue:0} silver of goods before, {target.Wealth:0} left off-map"));
        Log.Message(Line($"attack {parent.Label} (capital {target.IsCapital}): residents {before} (fighting age {fighting}) -> left at home {target.Population}, spawned on map {onMap.Count}, reserves {SiegeWaves.Reserves(target).Count}"));
        foreach (Pawn pawn in onMap.Take(3))
        {
            Log.Message(Line($"  defender {pawn.Name} age {pawn.ageTracker.AgeBiologicalYears}"));
        }
        foreach (Pawn pawn in onMap.Where(p => p.RaceProps.Humanlike))
        {
            pawn.Kill(null);
        }
        int reservesBefore = SiegeWaves.Reserves(target).Count;
        SettlementDefeatUtility.CheckDefeated((Settlement)parent);
        int fresh = map.mapPawns.SpawnedPawnsInFaction(target.Faction).Count(p => p.RaceProps.Humanlike && !p.Dead);
        Log.Message(Line($"siege wave: first wave dead, reserves {reservesBefore} -> {SiegeWaves.Reserves(target).Count}, fresh defenders {fresh}, settlement still there {parent.Spawned}"));
        SiegeWaves.maxOnField = 40;
    }
}
