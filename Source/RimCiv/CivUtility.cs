using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

[DefOf]
public static class RimCivDefOf
{
    public static WorldObjectDef RimCiv_Band;
    public static WorldObjectDef RimCiv_Hamlet;
    public static JobDef RimCiv_TalkToVisitor;
    public static LetterDef RimCiv_PactOffer;
    public static HistoryEventDef RimCiv_TreatySigned;
    public static HistoryEventDef RimCiv_TreatyBroken;

    static RimCivDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(RimCivDefOf));
    }
}

public static class CivUtility
{
    private const int MinDistanceBetweenSettlements = 5;
    private const int MinLandForSettlement = 8;

    private static readonly List<Community> communities = new List<Community>();
    private static int communitiesTick = -1;

    /// <summary>Session counters for <see cref="SelfTest"/>'s conservation audit.</summary>
    public static int PeopleCreated;
    public static int PeopleDied;
    public static int PeopleLeft;

    /// <summary>For the test's audit: who the factory made since the game started, to find anyone counted who wasn't.</summary>
    public static readonly HashSet<Pawn> CreatedThisSession = new HashSet<Pawn>();
    public static int TributesSent;
    public static int DriftersSent;
    public static float TributeFoodDelivered;
    public static float TributeGoodsDelivered;
    public static int WeaponsIssued;
    public static int ArmorWorn;
    public static int GoodsMade;
    public static int FirearmsMade;
    public static int ArmorMade;
    public static int MadeAgainstRules;
    public static int RoadCrewsSent;
    public static int RoadStretchesBuilt;
    public static float SupplyFoodSent;
    public static int RouteSends;
    public static readonly Dictionary<TownRole, (int days, float food, float materials)> RoleOutput = new Dictionary<TownRole, (int, float, float)>();

    /// <summary>For the test: what towns of each role produced, a day at a time.</summary>
    public static void NoteRoleDay(TownRole role, float food, float materials)
    {
        RoleOutput.TryGetValue(role, out var sum);
        RoleOutput[role] = (sum.days + (food > 0f ? 1 : 0), sum.food + food, sum.materials + materials);
    }
    public static int CaravanStops;
    public static float CaravanGoodsDelivered;
    public static int AnimalsTamed;
    public static int AnimalsBorn;
    public static int AnimalsSlaughtered;

    public static WorldComponent_RimCiv World => Find.World.GetComponent<WorldComponent_RimCiv>();

    /// <summary>Every active community in the world. Rebuilt at most once per tick.</summary>
    public static List<Community> Communities
    {
        get
        {
            int now = Find.TickManager.TicksGame;
            if (communitiesTick != now)
            {
                RefreshCommunities();
                communitiesTick = now;
            }
            return communities;
        }
    }

    public static void RefreshCommunities()
    {
        communities.Clear();
        List<WorldObject> objects = Find.WorldObjects.AllWorldObjects;
        for (int i = 0; i < objects.Count; i++)
        {
            Community community = objects[i].GetComponent<Community>();
            if (community != null && community.Active)
            {
                communities.Add(community);
            }
        }
    }

    public static int SettlementsOf(Faction faction) => Communities.Count(c => c.Faction == faction);

    public static int WorldPopulation => Communities.Sum(c => c.Population);

    /// <summary>The limit grows with the world: a big map with many settlements gets room for all of them.</summary>
    public static int WorldPopulationCap => RimCivMod.Settings.peoplePerSettlement * Communities.Count;

    public static Community NearestCommunityOf(Faction faction, PlanetTile tile)
    {
        // A destroyed home can lose its tile reference before its residents return.
        if (!tile.Valid)
        {
            return Communities.FirstOrDefault(c => c.Faction == faction && c.Tile.Layer == Find.WorldGrid.Surface);
        }
        Community best = null;
        float bestDistance = float.MaxValue;
        foreach (Community community in Communities)
        {
            if (community.Faction == faction && community.Tile.Layer == tile.Layer)
            {
                float distance = Find.WorldGrid.ApproxDistanceInTiles(tile, community.Tile);
                if (distance < bestDistance)
                {
                    best = community;
                    bestDistance = distance;
                }
            }
        }
        return best;
    }

    public static Map NearestPlayerHome(PlanetTile tile)
    {
        Map best = null;
        float bestDistance = float.MaxValue;
        foreach (Map map in Find.Maps)
        {
            if (map.IsPlayerHome && map.Tile.Layer == tile.Layer)
            {
                float distance = Find.WorldGrid.ApproxDistanceInTiles(tile, map.Tile);
                if (distance < bestDistance)
                {
                    best = map;
                    bestDistance = distance;
                }
            }
        }
        return best;
    }

    public static bool WillingToSupply(Faction giver, Faction receiver)
    {
        return giver == receiver || World.HasTreaty(giver, receiver, t => t.tradeRoute || t.defensive);
    }

    public static bool IsGoodSite(PlanetTile tile)
    {
        if (!TileFinder.IsValidTileForNewSettlement(tile) || LandCapacity.Capacity(tile) < MinLandForSettlement)
        {
            return false;
        }
        foreach (Settlement settlement in Find.WorldObjects.Settlements)
        {
            if (settlement.Tile.Layer == tile.Layer && Find.WorldGrid.ApproxDistanceInTiles(tile, settlement.Tile) < MinDistanceBetweenSettlements)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Kills a pawn that isn't on any map, the way the game kills its own world pawns.</summary>
    public static void KillOffscreen(Pawn pawn)
    {
        PeopleDied++;
        Faction faction = pawn.Faction;
        WorldStats.Add(faction, WorldStats.Deaths);
        if (!Find.WorldPawns.Contains(pawn))
        {
            Find.WorldPawns.PassToWorld(pawn);
        }
        // The world reassigns colonists who aren't in a caravan; this one dies as one of yours.
        if (pawn.Faction != faction)
        {
            pawn.SetFaction(faction);
        }
        pawn.Kill(null);
    }

    public static void ReplaceWithRuin(WorldObject place)
    {
        if (place is Settlement && !((MapParent)place).HasMap)
        {
            WorldObject ruin = WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.DestroyedSettlement);
            ruin.Tile = place.Tile;
            ruin.SetFaction(place.Faction);
            place.Destroy();
            Find.WorldObjects.Add(ruin);
            return;
        }
        place.Destroy();
    }

    /// <summary>The place is gone but its people aren't: they leave for the nearest friendly community.</summary>
    public static void Evacuate(Community community)
    {
        community.HandOverCaptives();
        if (community.Population == 0)
        {
            return;
        }
        var people = community.residents.ToList();
        community.residents.Clear();
        if (community.Faction == null)
        {
            people.ForEach(p => Find.WorldPawns.PassToWorld(p));
            return;
        }
        if (community.Faction.IsPlayer)
        {
            CaravanMaker.MakeCaravan(people, community.Faction, community.Tile, addToWorldPawnsIfNotAlready: true);
            return;
        }
        Community refuge = NearestCommunityOf(community.Faction, community.Tile);
        if (refuge == null)
        {
            people.ForEach(p => Find.WorldPawns.PassToWorld(p));
            return;
        }
        Band.Depart(BandMission.Migrate, people, refuge.parent, community.Tile, community.Faction, refuge.parent, community.food);
    }

    /// <summary>Hostile bands that end up on the same tile fight it out.</summary>
    public static void ResolveEncounters(Band band)
    {
        foreach (WorldObject other in Find.WorldObjects.ObjectsAt(band.Tile).ToList())
        {
            if (other is Band enemy && enemy != band && enemy.pawns.Count > 0 && band.pawns.Count > 0
                && band.Faction.HostileTo(enemy.Faction) && !band.Faction.IsPlayer && !enemy.Faction.IsPlayer)
            {
                World.MarkClash(band.Tile);
                BandBattle.Resolve(new BattleSide(band.pawns), new BattleSide(enemy.pawns), out bool _);
            }
        }
    }

    /// <summary>
    /// Sends a real warband at a player map instead of letting a raid appear at the edge.
    /// Returns false when no faction has anyone to send.
    /// </summary>
    public static bool TrySendRaid(Map map, Faction preferred, float points)
    {
        Community source = Communities
            .Where(c => c.seeded && (preferred == null || c.Faction == preferred) && CanRaid(c, map))
            .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(map.Tile, c.Tile))
            .FirstOrDefault();
        if (source == null)
        {
            return false;
        }
        int size = Mathf.Clamp(Mathf.RoundToInt(points / 85f), 3, source.ArmyAvailable);
        List<Pawn> warband = source.TakeAdults(Mathf.Min(size, source.OwnWarband), fightersOnly: true);
        if (warband.Count == 0)
        {
            return false;
        }
        Band band = Band.Depart(BandMission.Raid, warband, source, map.Parent, source.TakeFood(warband.Count * Community.AdultNutritionPerDay * 10f));
        int total = warband.Count + source.CallInTroops(band, size - warband.Count);
        World.homeFront.NoteAttack();
        WorldStats.Add(source.Faction, WorldStats.RaidsOnPlayer);
        int tiles = Find.WorldGrid.TraversalDistanceBetween(source.Tile, map.Tile);
        Find.LetterStack.ReceiveLetter("RimCiv.Letter.RaidDeparted".Translate(),
            "RimCiv.Letter.RaidDepartedDesc".Translate(source.Faction.NameColored, total, source.parent.Label, map.Parent.Label, tiles),
            LetterDefOf.ThreatSmall, band);
        SendAllies(map.Parent, source.Faction);
        return true;
    }

    public static IEnumerable<Community> RaidSources(Map map) => Communities.Where(c => c.seeded && CanRaid(c, map));

    /// <summary>Tells the player what is coming for a hamlet and calls in allies.</summary>
    public static void WarnOfAttack(Band band, Community hamlet, int fighters)
    {
        Find.LetterStack.ReceiveLetter("RimCiv.Letter.HamletThreat".Translate(hamlet.parent.Label),
            "RimCiv.Letter.HamletThreatDesc".Translate(band.Faction.NameColored, fighters, band.home.Label, hamlet.parent.Label, band.DaysToArrive.ToString("0"), hamlet.SoldierCount, hamlet.Workers.Count()),
            LetterDefOf.ThreatBig, new LookTargets(new GlobalTargetInfo[] { band, hamlet.parent }));
        SendAllies(hamlet.parent, band.Faction);
    }

    private static bool CanRaid(Community community, Map map)
    {
        Faction faction = community.Faction;
        return community.Tile.Layer == map.Tile.Layer && !community.IsHamlet && !faction.IsPlayer && faction.HostileTo(Faction.OfPlayer)
               && (FactionStrategy.Aim(faction) != WarAim.Protect || FactionStrategy.Threatens(Faction.OfPlayer, faction))
               && !World.HasTreaty(faction, Faction.OfPlayer, t => t.preventsWar)
               && community.OwnWarband > 0 && community.ArmyAvailable >= 3
               && Find.WorldReachability.CanReach(community.Tile, map.Tile)
               && Find.WorldGrid.ApproxDistanceInTiles(community.Tile, map.Tile) < 70f;
    }

    private static void SendAllies(WorldObject place, Faction attacker)
    {
        foreach (Treaty treaty in World.TreatiesOf(Faction.OfPlayer).Where(t => t.def.defensive).ToList())
        {
            Faction ally = treaty.Other(Faction.OfPlayer);
            if (ally == attacker)
            {
                continue;
            }
            Community source = Communities
                .Where(c => c.Faction == ally && c.seeded && c.Workers.Count() >= 4 && Find.WorldReachability.CanReach(c.Tile, place.Tile))
                .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(place.Tile, c.Tile))
                .FirstOrDefault();
            if (source != null)
            {
                List<Pawn> helpers = source.TakeAdults(Mathf.CeilToInt(source.Workers.Count() * 0.3f), fightersOnly: true);
                if (helpers.Count > 0)
                {
                    Band.Depart(BandMission.Aid, helpers, source, place, source.TakeFood(helpers.Count * Community.AdultNutritionPerDay * 10f));
                    Messages.Message("RimCiv.AidDeparted".Translate(ally.Name, helpers.Count), MessageTypeDefOf.PositiveEvent);
                }
            }
        }
    }
}
