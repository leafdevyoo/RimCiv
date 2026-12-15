using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>Remembers people who left for a map, so survivors can go back to their community.</summary>
public class AwayRecord : IExposable
{
    public Pawn pawn;
    public WorldObject home;
    public bool merchant;

    public void ExposeData()
    {
        Scribe_References.Look(ref pawn, "pawn", true);
        Scribe_References.Look(ref home, "home");
        Scribe_Values.Look(ref merchant, "merchant");
    }
}

public class WorldComponent_RimCiv : WorldComponent
{
    private const float SeedBudgetMs = 5f;
    private const int MaxChronicle = 200;
    private const float LearningFromContact = 300f;
    private const int BattleCheckTicks = 250;
    private const int SeedRecheckTicks = 60;

    private bool allSeeded;

    public List<Treaty> treaties = new List<Treaty>();
    public List<TradeContract> contracts = new List<TradeContract>();
    public List<string> chronicle = new List<string>();

    private List<AwayRecord> away = new List<AwayRecord>();
    private Dictionary<string, float> mined = new Dictionary<string, float>();
    private Dictionary<string, float> techProgress = new Dictionary<string, float>();
    private List<HamletBattle> battles = new List<HamletBattle>();
    public Pressure pressure = new Pressure();
    public HomeFront homeFront = new HomeFront();
    public List<string> capitalsFounded = new List<string>();
    public List<string> rolesReviewed = new List<string>();

    /// <summary>Factions that want a seat founded for towns left on their own: faction id to the tile at the heart of them.</summary>
    public Dictionary<string, int> seatRequests = new Dictionary<string, int>();
    public Dictionary<string, int> seatRequestFailed = new Dictionary<string, int>();
    public Dictionary<string, int> seatRequestSince = new Dictionary<string, int>();
    private Dictionary<string, int> foodFailures = new Dictionary<string, int>();

    private static string FoodRegion(Faction faction, PlanetTile tile) => faction.GetUniqueLoadID() + ":" + tile.tileId;

    public void RememberFoodFailure(Faction faction, PlanetTile tile)
    {
        // Share the observation with nearby candidates, even across biome borders.
        tile.Layer.Filler.FloodFill(tile, x => Find.WorldGrid.ApproxDistanceInTiles(tile, x) <= 5f,
            (PlanetTile nearby, int distance) =>
            {
                string key = FoodRegion(faction, nearby);
                foodFailures.TryGetValue(key, out int previous);
                foodFailures[key] = Mathf.Min(6, previous + 1);
                return false;
            });
    }

    public int FoodRisk(Faction faction, PlanetTile tile) =>
        foodFailures.TryGetValue(FoodRegion(faction, tile), out int losses) ? losses : 0;

    internal List<RecentClash> recentClashes = new List<RecentClash>();

    public void MarkClash(PlanetTile tile)
    {
        int expires = Find.TickManager.TicksGame + GenDate.TicksPerDay;
        RecentClash clash = recentClashes.Find(c => c.tile == tile);
        if (clash == null) recentClashes.Add(new RecentClash { tile = tile, expires = expires });
        else clash.expires = expires;
    }

    public RoadTraffic traffic = new RoadTraffic();

    public WorldComponent_RimCiv(World world) : base(world)
    {
    }

    public int CountedPopulation => CivUtility.WorldPopulation + AwayCount +
        Find.WorldObjects.AllWorldObjects.OfType<Band>().Where(b => b.mission != BandMission.Freed).Sum(b => b.pawns.Count);

    public bool CanHaveMorePeople => !RimCivMod.Settings.limitGrowth || CountedPopulation < CivUtility.WorldPopulationCap;

    private int lastLimitNotice = -GenDate.TicksPerDay * 10;

    public void NotifyBlockedBirth()
    {
        int now = Find.TickManager.TicksGame;
        if (now - lastLimitNotice < GenDate.TicksPerDay * 10) return;
        lastLimitNotice = now;
        Messages.Message("RimCiv.BlockedBirth".Translate(), MessageTypeDefOf.NeutralEvent);
    }

    internal readonly DecisionLog Decisions = new DecisionLog();

    public override void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving) Decisions.Flush();
        Scribe_Values.Look(ref lastLimitNotice, "lastLimitNotice", -GenDate.TicksPerDay * 10);
        Scribe_Collections.Look(ref treaties, "treaties", LookMode.Deep);
        Scribe_Collections.Look(ref chronicle, "chronicle", LookMode.Value);
        Scribe_Collections.Look(ref away, "away", LookMode.Deep);
        Scribe_Collections.Look(ref mined, "mined", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref contracts, "contracts", LookMode.Deep);
        Scribe_Collections.Look(ref techProgress, "techProgress", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref battles, "battles", LookMode.Deep);
        Scribe_Deep.Look(ref pressure, "pressure");
        Scribe_Deep.Look(ref homeFront, "homeFront");
        Scribe_Collections.Look(ref capitalsFounded, "capitalsFounded", LookMode.Value);
        Scribe_Collections.Look(ref rolesReviewed, "rolesReviewed", LookMode.Value);
        Scribe_Collections.Look(ref seatRequests, "seatRequests", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref seatRequestFailed, "seatRequestFailed", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref seatRequestSince, "seatRequestSince", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref foodFailures, "foodFailures", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref recentClashes, "recentClashes", LookMode.Deep);
        Scribe_Deep.Look(ref traffic, "traffic");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            foodFailures ??= new Dictionary<string, int>();
            recentClashes ??= new List<RecentClash>();
            traffic ??= new RoadTraffic();
            capitalsFounded ??= new List<string>();
            rolesReviewed ??= new List<string>();
            seatRequests ??= new Dictionary<string, int>();
            seatRequestFailed ??= new Dictionary<string, int>();
            seatRequestSince ??= new Dictionary<string, int>();
            battles ??= new List<HamletBattle>();
            pressure ??= new Pressure();
            homeFront ??= new HomeFront();
            techProgress ??= new Dictionary<string, float>();
            treaties ??= new List<Treaty>();
            contracts ??= new List<TradeContract>();
            contracts.RemoveAll(c => c.partner == null || c.good == null || c.payment == null || c.destination == null);
            chronicle ??= new List<string>();
            away ??= new List<AwayRecord>();
            mined ??= new Dictionary<string, float>();
            away.RemoveAll(r => r.pawn == null);
            treaties.RemoveAll(t => t.def == null || t.a == null || t.b == null);
        }
    }

    public override void WorldComponentTick()
    {
        int now = Find.TickManager.TicksGame;
        SeedWithinBudget();
        if (now % BattleCheckTicks == 0)
        {
            battles.RemoveAll(b => b.Check());
        }
        if (now % GenDate.TicksPerDay == 0)
        {
            DailyWorld();
        }
        SelfTest.Tick();
    }

    public override void WorldComponentUpdate()
    {
        SelfTest.Update();
    }

    /// <summary>Once everyone is seeded this only looks again now and then: listing the communities means walking every world object.</summary>
    private void SeedWithinBudget()
    {
        if (allSeeded && Find.TickManager.TicksGame % SeedRecheckTicks != 0)
        {
            return;
        }
        allSeeded = false;
        var clock = Stopwatch.StartNew();
        bool capitalsChosen = false;
        foreach (Community community in CivUtility.Communities)
        {
            // A capital's founding generation is bigger, so it has to be chosen before anyone is born there.
            if (!community.seeded && !capitalsChosen)
            {
                Capitals.EnsureAll();
                capitalsChosen = true;
            }
            while (!community.seeded)
            {
                community.SeedStep();
                if (clock.Elapsed.TotalMilliseconds > SeedBudgetMs)
                {
                    return;
                }
            }
        }
        allSeeded = true;
    }

    public void Chronicle(string entry)
    {
        chronicle.Add(GenDate.DateShortStringAt(Find.TickManager.TicksAbs, Vector2.zero) + ": " + entry);
        if (chronicle.Count > MaxChronicle)
        {
            chronicle.RemoveAt(0);
        }
    }

    public int AwayCount => away.Count;

    /// <summary>How much of a resource has been dug out of a tile. Deposits run out for everyone.</summary>
    public float Mined(PlanetTile tile, ThingDef def)
    {
        return mined.TryGetValue(tile.tileId + ":" + def.defName, out float amount) ? amount : 0f;
    }

    public void AddMined(PlanetTile tile, ThingDef def, float amount)
    {
        mined[tile.tileId + ":" + def.defName] = Mined(tile, def) + amount;
    }

    public void MarkAway(Pawn pawn, WorldObject home, bool merchant = false)
    {
        away.Add(new AwayRecord { pawn = pawn, home = home, merchant = merchant });
    }

    public void ForgetAway(Pawn pawn)
    {
        away.RemoveAll(r => r.pawn == pawn);
    }

    public void TrackBattle(HamletBattle battle)
    {
        battles.Add(battle);
    }

    /// <summary>Anyone the game's raiders carried off ends up held somewhere real, not in a list nobody can reach.</summary>
    private void HoldKidnapped()
    {
        foreach (Faction faction in Find.FactionManager.AllFactionsListForReading.Where(f => !f.IsPlayer && f.kidnapped != null))
        {
            Community holder = CivUtility.Communities.Where(c => c.Faction == faction && c.seeded).RandomElementWithFallback();
            if (holder == null)
            {
                continue;
            }
            foreach (Pawn pawn in faction.kidnapped.KidnappedPawnsListForReading.Where(p => p.Faction == Faction.OfPlayer && !p.Dead).ToList())
            {
                faction.kidnapped.RemoveKidnappedPawn(pawn);
                Find.WorldPawns.RemovePawn(pawn);
                holder.TakeCaptive(pawn);
            }
        }
    }

    public IEnumerable<(Pawn pawn, Community holder)> AllCaptives => CivUtility.Communities.SelectMany(c => c.captives.Select(p => (p, c)));

    private bool economyReported;

    private void DailyWorld()
    {
        Capitals.Daily();
        FactionRoles.Daily();
        HoldKidnapped();
        ExpireTreaties();
        ReclaimSurvivors();
        RunContracts();
        NpcDiplomacy();
        pressure.Daily();
        homeFront.Daily();
        traffic.Daily();
        Community.DailyImmigration();
        recentClashes.RemoveAll(c => c.expires <= Find.TickManager.TicksGame);
        if (!economyReported && RimCivMod.Settings.recordStats)
        {
            economyReported = true;
            EconomyReport.Write();
        }
        WorldStats.EndOfDay();
        Decisions.Flush();
    }

    public TechLevel TechOf(Faction faction) => EraOf(faction, out _);

    public float ResearchPoints(Faction faction) => techProgress.TryGetValue(faction.GetUniqueLoadID(), out float amount) ? amount : 0f;

    /// <summary>The era research has brought a faction to, and how far it is through the next one (0 to 1).</summary>
    public TechLevel EraOf(Faction faction, out float progress)
    {
        TechLevel tech = faction.def.techLevel;
        float learned = techProgress.TryGetValue(faction.GetUniqueLoadID(), out float amount) ? amount : 0f;
        while (learned >= Research.CostToLeave(tech))
        {
            learned -= Research.CostToLeave(tech);
            tech++;
        }
        float cost = Research.CostToLeave(tech);
        progress = cost >= float.MaxValue ? 1f : learned / cost;
        return tech;
    }

    public void AddLearning(Faction faction, float amount)
    {
        TechLevel before = TechOf(faction);
        string key = faction.GetUniqueLoadID();
        techProgress[key] = (techProgress.TryGetValue(key, out float learned) ? learned : 0f) + amount;
        TechLevel after = TechOf(faction);
        if (after != before)
        {
            Chronicle("RimCiv.Chronicle.Era".Translate(faction.Name, after.ToStringHuman()));
        }
    }

    public void LearnFromContact(Faction first, Faction second)
    {
        TechLevel a = TechOf(first);
        TechLevel b = TechOf(second);
        if (a != b)
        {
            AddLearning(a < b ? first : second, LearningFromContact);
        }
    }

    public float TechPower(Faction faction)
    {
        if (faction == null)
        {
            return 1f;
        }
        switch (TechOf(faction))
        {
            case TechLevel.Medieval:
                return 1.1f;
            case TechLevel.Industrial:
                return 1.3f;
            case TechLevel.Spacer:
            case TechLevel.Ultra:
            case TechLevel.Archotech:
                return 1.5f;
            default:
                return 1f;
        }
    }

    /// <summary>
    /// Pawns who walked into a map and walked back out are ordinary world pawns by now.
    /// Whoever is still free and on their faction goes home instead of vanishing from the census.
    /// </summary>
    private void ReclaimSurvivors()
    {
        for (int i = away.Count - 1; i >= 0; i--)
        {
            AwayRecord record = away[i];
            Pawn pawn = record.pawn;
            if (pawn.Dead || pawn.Destroyed || pawn.IsPrisoner || pawn.IsSlave)
            {
                away.RemoveAt(i);
                CivUtility.PeopleLeft++;
                continue;
            }
            if (pawn.Spawned || !Find.WorldPawns.Contains(pawn))
            {
                continue;
            }
            away.RemoveAt(i);
            Community home = record.home?.GetComponent<Community>();
            if (home == null || !home.Active || home.Faction != pawn.Faction)
            {
                home = pawn.Faction == null ? null : CivUtility.NearestCommunityOf(pawn.Faction, record.home?.Tile ?? PlanetTile.Invalid);
            }
            if (home != null)
            {
                Find.WorldPawns.RemovePawn(pawn);
                home.residents.Add(pawn);
                home.ReceiveReturning(pawn, record.merchant);
            }
        }
    }

    public bool HasTreaty(Faction first, Faction second, Func<TreatyDef, bool> kind)
    {
        for (int i = 0; i < treaties.Count; i++)
        {
            if (treaties[i].Between(first, second) && kind(treaties[i].def))
            {
                return true;
            }
        }
        return false;
    }

    public Treaty GetTreaty(Faction first, Faction second, TreatyDef def)
    {
        return treaties.FirstOrDefault(t => t.def == def && t.Between(first, second));
    }

    public IEnumerable<Treaty> TreatiesOf(Faction faction) => treaties.Where(t => t.Involves(faction));

    public void Sign(Faction first, Faction second, TreatyDef def)
    {
        treaties.Add(new Treaty
        {
            def = def,
            a = first,
            b = second,
            signedTick = Find.TickManager.TicksGame,
            expiresTick = def.durationDays > 0 ? Find.TickManager.TicksGame + def.durationDays * GenDate.TicksPerDay : -1
        });
        if (def.ceasefire && first.HostileTo(second))
        {
            int needed = Mathf.Max(0, DiplomacyTuning.BecomeNeutralThreshold - first.GoodwillWith(second));
            first.TryAffectGoodwillWith(second, needed, canSendMessage: false, canSendHostilityLetter: false, RimCivDefOf.RimCiv_TreatySigned);
        }
        if (def.goodwillOnSign != 0)
        {
            first.TryAffectGoodwillWith(second, def.goodwillOnSign, canSendMessage: false, canSendHostilityLetter: false, RimCivDefOf.RimCiv_TreatySigned);
        }
        Chronicle("RimCiv.Chronicle.Signed".Translate(first.Name, second.Name, def.label));
    }

    public void Break(Treaty treaty, Faction breaker)
    {
        treaties.Remove(treaty);
        breaker.TryAffectGoodwillWith(treaty.Other(breaker), -treaty.def.breakPenalty, reason: RimCivDefOf.RimCiv_TreatyBroken);
        Chronicle("RimCiv.Chronicle.Broken".Translate(breaker.Name, treaty.Other(breaker).Name, treaty.def.label));
    }

    private void ExpireTreaties()
    {
        for (int i = treaties.Count - 1; i >= 0; i--)
        {
            Treaty treaty = treaties[i];
            bool expired = !treaty.Permanent && Find.TickManager.TicksGame >= treaty.expiresTick;
            bool atWar = treaty.def.preventsWar && treaty.a.HostileTo(treaty.b);
            if (expired || atWar)
            {
                treaties.RemoveAt(i);
                Chronicle("RimCiv.Chronicle.Expired".Translate(treaty.a.Name, treaty.b.Name, treaty.def.label));
                if (treaty.Involves(Faction.OfPlayer))
                {
                    Messages.Message("RimCiv.TreatyExpired".Translate(treaty.def.label, treaty.Other(Faction.OfPlayer).Name), MessageTypeDefOf.NeutralEvent);
                }
            }
        }
    }

    private void RunContracts()
    {
        int now = Find.TickManager.TicksGame;
        for (int i = contracts.Count - 1; i >= 0; i--)
        {
            TradeContract contract = contracts[i];
            if (!contract.StillValid)
            {
                contracts.RemoveAt(i);
                Messages.Message("RimCiv.Contract.Ended".Translate(contract.partner.Name, contract.good.label), MessageTypeDefOf.NeutralEvent);
                continue;
            }
            if (now >= contract.nextTick)
            {
                contract.nextTick = now + contract.intervalDays * GenDate.TicksPerDay;
                contract.Dispatch();
            }
        }
    }

    /// <summary>Factions that share a border get on each other's nerves; some of them sign treaties.</summary>
    private void NpcDiplomacy()
    {
        var factions = Find.FactionManager.AllFactionsListForReading
            .Where(f => !f.IsPlayer && !f.defeated && !f.Hidden && f.def.humanlikeFaction && !f.def.permanentEnemy)
            .ToList();
        if (factions.Count < 2 || !factions.TryRandomElement(out Faction first))
        {
            return;
        }
        Faction second = factions.Where(f => f != first).RandomElement();

        if (Rand.Chance(0.1f) && BordersTouch(first, second) && !HasTreaty(first, second, t => t.allowsBorders))
        {
            first.TryAffectGoodwillWith(second, -3, canSendMessage: false, canSendHostilityLetter: false);
        }
        // Whichever side is in trouble comes to the table sooner, and settles for worse.
        Faction urgent = pressure.Of(first) >= pressure.Of(second) ? first : second;
        if (!Rand.Chance(0.05f + 0.4f * pressure.Of(urgent)))
        {
            return;
        }
        var offers = DefDatabase<TreatyDef>.AllDefsListForReading
            .Where(d => d.aiSignChance > 0f && GetTreaty(first, second, d) == null && d.Applies(first, second) && first.GoodwillWith(second) >= PactTerms.NeededGoodwill(d, urgent))
            .ToList();
        if (offers.TryRandomElementByWeight(d => d.aiSignChance, out TreatyDef offer))
        {
            Sign(first, second, offer);
        }
    }

    private static bool BordersTouch(Faction first, Faction second)
    {
        var theirs = CivUtility.Communities.Where(c => c.Faction == second).ToList();
        return CivUtility.Communities.Any(mine => mine.Faction == first
            && theirs.Any(other => Find.WorldGrid.ApproxDistanceInTiles(mine.Tile, other.Tile) < 12f));
    }
}
