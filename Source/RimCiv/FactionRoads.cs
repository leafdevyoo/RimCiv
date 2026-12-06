using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>A trip a band made between two communities: roads go where people actually travel.</summary>
public class TripRecord : IExposable
{
    public WorldObject from;
    public WorldObject to;
    public int tick;

    public void ExposeData()
    {
        Scribe_References.Look(ref from, "from");
        Scribe_References.Look(ref to, "to");
        Scribe_Values.Look(ref tick, "tick");
    }
}

/// <summary>Remembers a month of trips between communities, so roads follow real traffic.</summary>
public class RoadTraffic : IExposable
{
    private const int MemoryDays = 30;

    private List<TripRecord> trips = new List<TripRecord>();

    public bool roadsDirty;

    public void ExposeData()
    {
        Scribe_Collections.Look(ref trips, "trips", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            trips ??= new List<TripRecord>();
            trips.RemoveAll(t => t.from == null || t.to == null);
        }
    }

    public void Note(WorldObject from, WorldObject to)
    {
        if (from != null && to != null && from != to)
        {
            trips.Add(new TripRecord { from = from, to = to, tick = Find.TickManager.TicksGame });
        }
    }

    /// <summary>Trips in either direction between this place and each other place, busiest first.</summary>
    public List<(WorldObject other, int trips)> RoutesFrom(WorldObject place)
    {
        return trips.Where(t => t.from == place || t.to == place)
            .GroupBy(t => t.from == place ? t.to : t.from)
            .Select(g => (g.Key, g.Count()))
            .OrderByDescending(r => r.Item2)
            .ToList();
    }

    public int Count => trips.Count;

    public void Daily()
    {
        int oldest = Find.TickManager.TicksGame - MemoryDays * GenDate.TicksPerDay;
        trips.RemoveAll(t => t.tick < oldest || t.from == null || t.to == null || !t.from.Spawned || !t.to.Spawned);
        if (roadsDirty)
        {
            // Redrawn once a day, however many stretches were finished.
            Find.World.renderer.SetDirty<WorldDrawLayer_Roads>(Find.WorldGrid.Surface);
            roadsDirty = false;
        }
    }
}

/// <summary>
/// Road crews: a few real people from a town who walk out along a busy route and build it a stretch at a
/// time, with days of labour per tile (more in rough country) and stone for a stone road. They use the game's
/// own road data, so roads from other mods and these are the same thing on the map.
/// </summary>
public partial class Band
{
    private const int StretchesPerTrip = 8;
    private const float StoneBlocksPerStretch = 25f;

    private List<PlanetTile> roadPath = new List<PlanetTile>();
    private int roadIndex;
    private RoadDef roadDef;
    private int stretchesLeft;

    private void ExposeRoads()
    {
        Scribe_Collections.Look(ref roadPath, "roadPath", LookMode.Value);
        Scribe_Values.Look(ref roadIndex, "roadIndex");
        Scribe_Defs.Look(ref roadDef, "roadDef");
        Scribe_Values.Look(ref stretchesLeft, "stretchesLeft");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            roadPath ??= new List<PlanetTile>();
        }
    }

    public bool Builds(WorldObject a, WorldObject b) => mission == BandMission.RoadWork && ((home == a && target == b) || (home == b && target == a));

    public static Band SendRoadCrew(Community from, WorldObject to, RoadDef def, List<PlanetTile> path, int start, List<Pawn> crew)
    {
        Band band = Depart(BandMission.RoadWork, crew, from, to, 0f);
        band.roadPath = path;
        band.roadIndex = start;
        band.roadDef = def;
        band.stretchesLeft = StretchesPerTrip;
        if (def == RoadBuilding.StoneRoad && from.Land.stone != null)
        {
            band.cargo.Add(from.Land.stone, from.stock.Take(from.Land.stone, StoneBlocksPerStretch * StretchesPerTrip));
        }
        band.SetDestination(path[start]);
        return band;
    }

    /// <summary>At the start of the next stretch: the crew sets to work.</summary>
    private void StartStretch()
    {
        if (roadIndex >= roadPath.Count - 1 || stretchesLeft <= 0 || pawns.Count == 0)
        {
            GoHome();
            return;
        }
        float work = RoadBuilding.WorkFor(roadDef, roadPath[roadIndex + 1]);
        float perDay = pawns.Count * RoadBuilding.WorkTicksPerDay;
        workTicksLeft = Mathf.CeilToInt(work / perDay * GenDate.TicksPerDay);
    }

    private void FinishStretch()
    {
        if (roadDef == RoadBuilding.StoneRoad)
        {
            ThingDef stone = cargo.items.Keys.FirstOrDefault(d => d.IsStuff && d.stuffProps.categories.Contains(StuffCategoryDefOf.Stony));
            if (stone == null || cargo.Take(stone, StoneBlocksPerStretch) < StoneBlocksPerStretch)
            {
                GoHome();
                return;
            }
        }
        Find.WorldGrid.OverlayRoad(roadPath[roadIndex], roadPath[roadIndex + 1], roadDef);
        CivUtility.World.traffic.roadsDirty = true;
        CivUtility.RoadStretchesBuilt++;
        WorldStats.Add(Faction, WorldStats.RoadStretches);
        roadIndex++;
        stretchesLeft--;
        // Skip what is already good enough, then walk on to the next stretch to build.
        while (roadIndex < roadPath.Count - 1 && RoadBuilding.AtLeast(roadPath[roadIndex], roadPath[roadIndex + 1], roadDef))
        {
            roadIndex++;
        }
        if (roadIndex >= roadPath.Count - 1 || stretchesLeft <= 0)
        {
            GoHome();
            return;
        }
        SetDestination(roadPath[roadIndex]);
    }
}

/// <summary>Road kinds and what they cost to build.</summary>
public static class RoadBuilding
{
    public const float WorkTicksPerDay = 6300f;

    public static RoadDef DirtPath => DefDatabase<RoadDef>.GetNamedSilentFail("DirtPath");

    public static RoadDef DirtRoad => DefDatabase<RoadDef>.GetNamedSilentFail("DirtRoad");

    public static RoadDef StoneRoad => DefDatabase<RoadDef>.GetNamedSilentFail("StoneRoad");

    /// <summary>Worker-ticks for one stretch: a path is two days' work for one person on flat ground.</summary>
    public static float WorkFor(RoadDef def, PlanetTile into)
    {
        float baseWork = def == StoneRoad ? 50000f : def == DirtRoad ? 25000f : 12600f;
        return baseWork * Mathf.Max(1f, WorldPathGrid.CalculatedMovementDifficultyAt(into, false));
    }

    public static bool AtLeast(PlanetTile from, PlanetTile to, RoadDef def)
    {
        RoadDef existing = Find.WorldGrid.GetRoadDef(from, to, false);
        return existing != null && existing.priority >= def.priority;
    }

    /// <summary>The road a route has earned: a path for regular traffic, a dirt road for busy, stone for the busiest if there is stone.</summary>
    public static RoadDef Earned(int trips, Community builder, float threshold)
    {
        if (trips >= threshold * 5f && builder.Land.stone != null && builder.stock.Count(builder.Land.stone) >= 200f && StoneRoad != null)
        {
            return StoneRoad;
        }
        if (trips >= threshold * 2.5f && DirtRoad != null)
        {
            return DirtRoad;
        }
        return trips >= threshold ? DirtPath : null;
    }

    /// <summary>
    /// The walking route between two places, starting at the builder's end. It is always worked out in the same
    /// direction, so crews from either end follow the same tiles and never build two roads side by side.
    /// </summary>
    public static List<PlanetTile> Route(PlanetTile builder, PlanetTile other)
    {
        bool forward = builder.tileId <= other.tileId;
        PlanetTile from = forward ? builder : other;
        PlanetTile to = forward ? other : builder;
        using WorldPath path = from.Layer.Pather.FindPath(from, to, null);
        if (!path.Found)
        {
            return null;
        }
        // NodesReversed runs from the destination back to the start.
        var nodes = path.NodesReversed.ToList();
        if (forward)
        {
            nodes.Reverse();
        }
        return nodes;
    }

    /// <summary>Whether a crew is already out building between these two places, from either end.</summary>
    public static bool CrewOnRoute(WorldObject a, WorldObject b)
    {
        return Find.WorldObjects.AllWorldObjects.OfType<Band>().Any(band => band.Builds(a, b));
    }

    /// <summary>The first stretch of a route that lacks the road wanted, or -1 if it is all built.</summary>
    public static int FirstGap(List<PlanetTile> path, RoadDef def)
    {
        for (int i = 0; i < path.Count - 1; i++)
        {
            if (!AtLeast(path[i], path[i + 1], def))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Stretches still missing, and the worker-days they take.</summary>
    public static (int stretches, float workerDays) Remaining(List<PlanetTile> path, RoadDef def)
    {
        int stretches = 0;
        float work = 0f;
        for (int i = 0; i < path.Count - 1; i++)
        {
            if (!AtLeast(path[i], path[i + 1], def))
            {
                stretches++;
                work += WorkFor(def, path[i + 1]);
            }
        }
        return (stretches, work / WorkTicksPerDay);
    }
}

/// <summary>When a town spends people on a road. It comes after food, defence and founding new settlements.</summary>
public partial class Community
{
    private const float RoadCooldownDays = 20f;
    private const int RoadCrew = 3;
    private const int HandsKeptForRoads = 4;
    private const float RoadFoodDays = 20f;
    private const float RoadMaxUrgency = 0.3f;
    private const float RoadTripsNeeded = 3f;
    private const float NoSiteMemoryDays = 10f;

    private int lastRoadTick = -999999;
    private int lastNoSiteTick = -999999;

    /// <summary>
    /// People are saved for settlers while this place could found a new settlement soon, unless it looked for a
    /// site lately and found none.
    /// </summary>
    private bool SavingForSettlers => Population >= 9 && Workers.Count() >= 6 && FoodDays >= 15f && Population >= Capacity * 0.5f
                                      && CooledDown(lastSettlerTick, 25f) && CooledDown(lastNoSiteTick, NoSiteMemoryDays)
                                      && CivUtility.SettlementsOf(Faction) < 20 && RimCivMod.Settings.expansionRate > 0f;

    private void NoteNoSite()
    {
        lastNoSiteTick = Find.TickManager.TicksGame;
    }

    public WorldObject corridorStart;
    public WorldObject corridorEnd;

    private IEnumerable<(WorldObject other, int trips)> PlannedLinks()
    {
        foreach (Community post in CivUtility.Communities.Where(c => c.Faction == Faction
            && c.corridorStart?.Spawned == true && c.corridorEnd?.Spawned == true))
        {
            foreach (WorldObject end in new[] { post.corridorStart, post.corridorEnd })
            {
                if (end.Faction != Faction) continue;
                if (this == post) yield return (end, 0);
                else if (end == parent) yield return (post.parent, 0);
            }
        }
    }

    private void PlanRoadWork()
    {
        if (!RimCivMod.Settings.factionRoads || IsHamlet || !CooledDown(lastRoadTick, RoadCooldownDays / Temperament.Of(Faction).roads)
            || hungryDays > 0 || FoodDays < RoadFoodDays || Laborers.Count() < RoadCrew + HandsKeptForRoads
            || CivUtility.World.pressure.Of(Faction) >= RoadMaxUrgency || SavingForSettlers)
        {
            return;
        }
        TrySendRoadCrew(RoadTripsNeeded / Temperament.Of(Faction).roads);
    }

    /// <summary>The busiest route from here that still lacks the road its traffic has earned.</summary>
    public bool TrySendRoadCrew(float tripsNeeded)
    {
        foreach (var (other, trips) in PlannedLinks().Concat(CivUtility.World.traffic.RoutesFrom(parent)))
        {
            Community there = other?.GetComponent<Community>();
            if (there == null || !there.Active || there.IsHamlet || Faction.HostileTo(there.Faction))
            {
                continue;
            }
            RoadDef earned = trips == 0 ? RoadBuilding.DirtRoad : RoadBuilding.Earned(trips, this, tripsNeeded);
            if (earned == null)
            {
                break;
            }
            // One crew per route: if the other end is already at it, this one leaves it to them.
            if (RoadBuilding.CrewOnRoute(parent, there.parent))
            {
                continue;
            }
            List<PlanetTile> path = RoadBuilding.Route(Tile, there.Tile);
            if (path == null || path.Count < 2)
            {
                continue;
            }
            int start = RoadBuilding.FirstGap(path, earned);
            if (start < 0)
            {
                continue;
            }
            List<Pawn> crew = TakeAdults(RoadCrew);
            if (crew.Count == 0)
            {
                return false;
            }
            lastRoadTick = Find.TickManager.TicksGame;
            CivUtility.RoadCrewsSent++;
            Band.SendRoadCrew(this, there.parent, earned, path, start, crew);
            return true;
        }
        return false;
    }

    private const int PlayerRoadCrew = 2;
    private const float PlayerRoadCooldownDays = 1f;
    private const float StonePerStretchNeeded = 25f;

    private WorldObject roadOrderTarget;
    private RoadDef roadOrderDef;
    private int lastStoneWarningTick = -999999;

    public WorldObject RoadOrderTarget => roadOrderTarget;

    public RoadDef RoadOrderDef => roadOrderDef;

    /// <summary>The player's order to one of their hamlets: keep sending crews until the road is built.</summary>
    public void OrderRoad(WorldObject target, RoadDef def)
    {
        roadOrderTarget = target;
        roadOrderDef = def;
        lastRoadTick = -999999;
        RunRoadOrder();
    }

    public void CancelRoadOrder()
    {
        roadOrderTarget = null;
        roadOrderDef = null;
    }

    private void RunRoadOrder()
    {
        if (roadOrderTarget == null || roadOrderDef == null)
        {
            return;
        }
        if (!roadOrderTarget.Spawned)
        {
            CancelRoadOrder();
            return;
        }
        if (RoadBuilding.CrewOnRoute(parent, roadOrderTarget) || !CooledDown(lastRoadTick, PlayerRoadCooldownDays) || Laborers.Count() <= PlayerRoadCrew)
        {
            return;
        }
        List<PlanetTile> path = RoadBuilding.Route(Tile, roadOrderTarget.Tile);
        int start = path == null ? -1 : RoadBuilding.FirstGap(path, roadOrderDef);
        if (start < 0)
        {
            Messages.Message("RimCiv.Road.Done".Translate(roadOrderDef.label, parent.Label, roadOrderTarget.Label), parent, MessageTypeDefOf.PositiveEvent);
            CancelRoadOrder();
            return;
        }
        if (roadOrderDef == RoadBuilding.StoneRoad && (Land.stone == null || stock.Count(Land.stone) < StonePerStretchNeeded))
        {
            if (CooledDown(lastStoneWarningTick, 10f))
            {
                lastStoneWarningTick = Find.TickManager.TicksGame;
                Messages.Message("RimCiv.Road.NoStone".Translate(parent.Label), parent, MessageTypeDefOf.NeutralEvent);
            }
            return;
        }
        List<Pawn> crew = TakeAdults(PlayerRoadCrew);
        if (crew.Count == 0)
        {
            return;
        }
        lastRoadTick = Find.TickManager.TicksGame;
        CivUtility.RoadCrewsSent++;
        Band.SendRoadCrew(this, roadOrderTarget, roadOrderDef, path, start, crew);
    }

    private void ExposeRoadWork()
    {
        Scribe_Values.Look(ref lastRoadTick, "lastRoadTick", -999999);
        Scribe_Values.Look(ref lastNoSiteTick, "lastNoSiteTick", -999999);
        Scribe_References.Look(ref roadOrderTarget, "roadOrderTarget");
        Scribe_Defs.Look(ref roadOrderDef, "roadOrderDef");
        Scribe_Values.Look(ref lastStoneWarningTick, "lastStoneWarningTick", -999999);
    }
}
