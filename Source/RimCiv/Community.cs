using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

public class CompProperties_Community : WorldObjectCompProperties
{
    public CompProperties_Community()
    {
        compClass = typeof(Community);
    }
}

/// <summary>
/// The people living in a settlement or hamlet, and what they have in store. Residents are
/// real pawns held outside WorldPawns, so they cost nothing per tick; they are advanced once
/// per day in <see cref="DailyUpdate"/>.
/// </summary>
public partial class Community : WorldObjectComp
{
    public const float AdultNutritionPerDay = 1.6f;
    public const float ChildNutritionPerDay = 0.8f;
    public const int MaxStoredFoodDays = 60;
    private const float ShareOfTroopsLent = 0.4f;
    private const int HomeGuard = 3;
    private const float RallyRadius = 40f;

    public List<Pawn> residents = new List<Pawn>();
    public float food;
    public bool seeded;
    public int hungryDays;

    private int seedTarget;
    private int nextDayTick = -1;
    private int lastMigrationTick = -999999;
    private int lastSettlerTick = -999999;
    private int lastWarTick = -999999;
    private int lastSupplyTick = -999999;
    private int lastConvoyTick = -999999;

    public int Population => residents.Count;

    public PlanetTile Tile => parent.Tile;

    public Faction Faction => parent.Faction;

    public bool IsHamlet => parent is Hamlet;

    /// <summary>False on the player's own colonies, which are played directly.</summary>
    public bool Active => parent.Spawned && Faction != null && Faction.def.humanlikeFaction && (IsHamlet || !Faction.IsPlayer);

    private bool PlayerIsThere => parent is MapParent { HasMap: true };

    public IEnumerable<Pawn> Workers => residents.Where(IsWorker);

    public static bool IsWorker(Pawn pawn)
    {
        return pawn.ageTracker.AgeBiologicalYears >= 13 && !pawn.Dead && !pawn.Downed;
    }

    public int Capacity => Mathf.Min(LandCapacity.Capacity(Tile, this) + ImportedCapacity, Housing);

    public float DailyNeed => residents.Sum(p => p.ageTracker.Adult ? AdultNutritionPerDay : ChildNutritionPerDay) + captives.Count * AdultNutritionPerDay;

    public float FoodDays => DailyNeed > 0f ? food / DailyNeed : 0f;

    public override void PostExposeData()
    {
        Scribe_Collections.Look(ref residents, "residents", LookMode.Deep);
        Scribe_Values.Look(ref food, "food");
        Scribe_Values.Look(ref seeded, "seeded");
        Scribe_Values.Look(ref seedTarget, "seedTarget");
        Scribe_Values.Look(ref hungryDays, "hungryDays");
        Scribe_Values.Look(ref nextDayTick, "nextDayTick", -1);
        Scribe_Values.Look(ref lastMigrationTick, "lastMigrationTick", -999999);
        Scribe_Values.Look(ref lastSettlerTick, "lastSettlerTick", -999999);
        Scribe_Values.Look(ref lastWarTick, "lastWarTick", -999999);
        Scribe_Values.Look(ref lastSupplyTick, "lastSupplyTick", -999999);
        Scribe_Values.Look(ref lastConvoyTick, "lastConvoyTick", -999999);
        ExposeImmigration();
        ExposeWork();
        ExposeGarrison();
        ExposeWalls();
        ExposeTrade();
        ExposeCaptives();
        ExposeRank();
        ExposeCaravan();
        ExposeRoadWork();
        ExposeRole();
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            residents ??= new List<Pawn>();
            residents.RemoveAll(p => p == null);
        }
    }

    public override void CompTickInterval(int delta)
    {
        int now = Find.TickManager.TicksGame;
        if (now < nextDayTick || !Active || !seeded)
        {
            return;
        }
        if (nextDayTick < 0)
        {
            nextDayTick = now + Rand.Range(0, GenDate.TicksPerDay);
        }
        else if (now >= nextDayTick)
        {
            nextDayTick += GenDate.TicksPerDay;
            if (!PlayerIsThere)
            {
                DailyUpdate();
            }
        }
    }

    /// <summary>
    /// Generates one more member of the founding generation of a settlement that predates
    /// the mod. The world component calls this under a time budget.
    /// </summary>
    public void SeedStep()
    {
        if (seeded)
        {
            return;
        }
        if (seedTarget <= 0)
        {
            seedTarget = PopulationFactory.FoundingPopulation(this);
        }
        if (Population >= seedTarget)
        {
            FinishSeeding();
            return;
        }
        seedTarget--;
        Pawn pawn = PopulationFactory.GenerateAdult(Faction);
        if (pawn != null)
        {
            residents.Add(pawn);
            seedTarget++;
        }
    }

    private void FinishSeeding()
    {
        seeded = true;
        var couples = PopulationFactory.FormCouples(residents.ToList());
        foreach (var (wife, husband) in couples)
        {
            if (PopulationFactory.RollIsChild() || PopulationFactory.RollIsChild())
            {
                Pawn child = PopulationFactory.GenerateChild(Faction, wife, husband);
                if (child != null)
                {
                    residents.Add(child);
                }
            }
        }
        EstablishAsOldSettlement();
        // The wall goes round the town as it stands once settled, not the hut it started as.
        if (IsCapital)
        {
            FortifyAsFounded();
        }
    }

    /// <summary>Immediately finishes seeding, for when someone needs this community's people right now.</summary>
    public void EnsureSeeded()
    {
        while (!seeded && Active)
        {
            SeedStep();
        }
    }

    public void DailyUpdate()
    {
        foreach (Pawn pawn in residents.Concat(captives).Concat(livestock))
        {
            pawn.TickMothballed(GenDate.TicksPerDay);
        }
        UpdateCaptiveMemories();
        DoDailyWork();
        Consume();
        Mortality();
        Couples();
        Births();
        if (Population == 0)
        {
            Collapse();
            return;
        }
        if (!IsHamlet) PlanCorridorSupply();
        DecisionLog.Snapshot? before = DecisionLog.Capture(this);
        Band relief = SendSupplies();
        if (before.HasValue)
            DecisionLog.Record(this, "relief", LastRelief.Result.ToString(), relief, relief?.food, before);
        if (IsHamlet)
        {
            WarnIfStarving();
            SendConvoyHome();
            RunRoadOrder();
            RunSupplyRoute();
        }
        else
        {
            ChooseAiWalls();
            Arms.Equip(stock, residents);
            SendTribute();
            DriftToCapital();
            MigrateIfPressed();
            DecisionLog.Snapshot? origin = DecisionLog.Capture(this);
            string expansion = FoundNewSettlement();
            DecisionLog.Record(this, "expansion", expansion, before: origin);
            WageWar();
            SendMerchants();
            SendFoodTraders();
            FeedSpecialists();
            PlanRoadWork();
        }
    }

    private void Consume()
    {
        float need = DailyNeed;
        food -= need;
        if (food < 0f)
        {
            food = 0f;
            hungryDays++;
        }
        else
        {
            hungryDays = Mathf.Max(0, hungryDays - 1);
        }
        food = Mathf.Min(food, need * MaxStoredFoodDays);
        UseGarrisonMedicine();
    }

    private void Mortality()
    {
        for (int i = residents.Count - 1; i >= 0; i--)
        {
            Pawn pawn = residents[i];
            if (Rand.Chance(DailyDeathChance(pawn)))
            {
                residents.RemoveAt(i);
                string name = pawn.LabelShort;
                CivUtility.KillOffscreen(pawn);
                if (IsHamlet)
                {
                    Messages.Message("RimCiv.ResidentDied".Translate(name, parent.Label), parent, MessageTypeDefOf.NegativeEvent);
                }
            }
        }
    }

    private float DailyDeathChance(Pawn pawn)
    {
        float lifeScale = 80f / Mathf.Max(pawn.RaceProps.lifeExpectancy, 1f);
        float age = pawn.ageTracker.AgeBiologicalYearsFloat * lifeScale;
        float yearly = 0.002f + 0.0006f * Mathf.Exp(0.075f * (age - 18f));
        float daily = yearly / GenDate.DaysPerYear * (1.5f - wellbeing);
        if (hungryDays > 5)
        {
            daily += 0.004f * hungryDays;
        }
        if (IsSoldier(pawn) && MedicineCount <= 0f)
        {
            daily += UntreatedDailyDeathChance;
        }
        return daily;
    }

    private void Couples()
    {
        if (!Rand.Chance(1f / GenDate.DaysPerTwelfth))
        {
            return;
        }
        var singles = residents.Where(p => p.ageTracker.AgeBiologicalYears >= 18 && p.GetFirstSpouse() == null).ToList();
        Pawn woman = singles.Where(p => p.gender == Gender.Female).RandomElementWithFallback();
        Pawn man = singles.Where(p => p.gender == Gender.Male).RandomElementWithFallback();
        if (woman != null && man != null)
        {
            woman.relations.AddDirectRelation(PawnRelationDefOf.Spouse, man);
        }
    }

    private void Births()
    {
        float chance = 0.4f / GenDate.DaysPerYear * RimCivMod.Settings.birthRate;
        chance *= FoodDays >= 5f ? 0.5f + wellbeing : 0.15f;
        chance *= Population < Capacity ? 1f : 0.1f;
        var mothers = residents.Where(p => p.gender == Gender.Female && p.ageTracker.AgeBiologicalYears is >= 16 and <= 45).ToList();
        foreach (Pawn mother in mothers)
        {
            Pawn father = mother.GetFirstSpouse();
            if (father == null || father.gender != Gender.Male || !residents.Contains(father) || !Rand.Chance(chance))
            {
                continue;
            }
            if (!CivUtility.World.CanHaveMorePeople)
            {
                WorldStats.Add(Faction, WorldStats.BlockedBirths);
                CivUtility.World.NotifyBlockedBirth();
                continue;
            }
            Pawn baby = PopulationFactory.GenerateNewborn(mother, father);
            if (baby != null)
            {
                residents.Add(baby);
                WorldStats.Add(Faction, WorldStats.Births);
                if (IsHamlet)
                {
                    Messages.Message("RimCiv.ResidentBorn".Translate(baby.LabelShort, parent.Label), parent, MessageTypeDefOf.PositiveEvent);
                }
            }
        }
    }

    private bool CooledDown(int lastTick, float days)
    {
        return Find.TickManager.TicksGame - lastTick >= days * GenDate.TicksPerDay;
    }

    /// <summary>
    /// Takes up to <paramref name="count"/> adults out of the community, keeping a couple
    /// together when one is picked. The caller owns them from then on.
    /// </summary>
    public List<Pawn> TakeAdults(int count, bool fightersOnly = false)
    {
        var picked = new List<Pawn>();
        var candidates = residents.Where(p => p.ageTracker.AgeBiologicalYears >= 16 && IsWorker(p) && !IsSoldier(p)
                                              && (!fightersOnly || !p.WorkTagIsDisabled(WorkTags.Violent)))
            .InRandomOrder().ToList();
        foreach (Pawn pawn in candidates)
        {
            if (picked.Count >= count)
            {
                break;
            }
            if (picked.Contains(pawn))
            {
                continue;
            }
            picked.Add(pawn);
            Pawn spouse = pawn.GetFirstSpouse();
            if (!fightersOnly && picked.Count < count && spouse != null && candidates.Contains(spouse) && !picked.Contains(spouse))
            {
                picked.Add(spouse);
            }
        }
        foreach (Pawn pawn in picked)
        {
            residents.Remove(pawn);
        }
        return picked;
    }

    public void AddResidents(IEnumerable<Pawn> pawns)
    {
        residents.AddRange(pawns);
    }

    public float TakeFood(float wanted)
    {
        float taken = Mathf.Min(food, wanted);
        food -= taken;
        return taken;
    }

    private void MigrateIfPressed()
    {
        int capacity = Capacity;
        if ((Population <= capacity * 1.15f && hungryDays <= 6) || !CooledDown(lastMigrationTick, 5f))
        {
            VolunteerForSeat();
            return;
        }
        // The capital takes in the hungry first, if it is within reach.
        Community destination = CivUtility.Communities
            .Where(c => c != this && c.Faction == Faction && c.seeded && c.Population < c.Capacity * 0.8f)
            .OrderBy(c => !c.Pulls || Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile) > c.PullRange ? 2 : c.plannedSeat && !c.IsSeat ? 0 : 1)
            .ThenBy(c => Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile))
            .FirstOrDefault();
        if (destination == null)
        {
            return;
        }
        List<Pawn> leaving = TakeAdults(Rand.RangeInclusive(1, 3));
        if (leaving.Count == 0)
        {
            return;
        }
        lastMigrationTick = Find.TickManager.TicksGame;
        Band.Depart(BandMission.Migrate, leaving, this, destination.parent, TakeFood(leaving.Count * AdultNutritionPerDay * 5f));
    }

    private const float VolunteerChance = 0.08f;
    private const float VolunteerCooldownDays = 15f;
    private const int VolunteerMinPopulation = 8;

    /// <summary>
    /// A seat being founded draws people from the towns around it before it is full: a town that is
    /// doing well sends one or two of its adults on their own feet. Nobody is made; the town is smaller.
    /// </summary>
    private void VolunteerForSeat()
    {
        if (IsSeat || plannedSeat || Population < VolunteerMinPopulation || Population < Capacity * 0.7f || FoodDays < 15f
            || !CooledDown(lastMigrationTick, VolunteerCooldownDays) || !Rand.Chance(VolunteerChance))
        {
            return;
        }
        Community seat = PlannedSeatNear();
        if (seat == null)
        {
            return;
        }
        List<Pawn> leaving = TakeAdults(Rand.RangeInclusive(1, 2));
        if (leaving.Count == 0)
        {
            return;
        }
        lastMigrationTick = Find.TickManager.TicksGame;
        Band.Depart(BandMission.Migrate, leaving, this, seat.parent, TakeFood(leaving.Count * AdultNutritionPerDay * 5f));
    }

    private Community PlannedSeatNear() => CivUtility.Communities
        .Where(c => c.plannedSeat && !c.IsSeat && c.Faction == Faction && c.seeded && c.Population < c.Capacity * 0.9f
                    && Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile) <= c.PullRange)
        .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile))
        .FirstOrDefault();

    /// <summary>For the test: lets this town send volunteers to a planned seat now, if one is near.</summary>
    public bool VolunteerForTest()
    {
        Community seat = PlannedSeatNear();
        if (seat == null)
        {
            return false;
        }
        List<Pawn> leaving = TakeAdults(2);
        if (leaving.Count == 0)
        {
            return false;
        }
        lastMigrationTick = Find.TickManager.TicksGame;
        Band.Depart(BandMission.Migrate, leaving, this, seat.parent, TakeFood(leaving.Count * AdultNutritionPerDay * 5f));
        return true;
    }

    private Band SendSupplies()
    {
        float days = FoodDays;
        if (days < 30f)
        {
            LastRelief = new ReliefDecision(ReliefResult.Reserve, days);
            return null;
        }
        int workers = Workers.Count();
        if (workers < 6)
        {
            LastRelief = new ReliefDecision(ReliefResult.Workers, workers);
            return null;
        }
        if (!CooledDown(lastSupplyTick, 10f))
        {
            LastRelief = new ReliefDecision(ReliefResult.Waiting);
            return null;
        }
        Community hungry = CivUtility.Communities
            .Where(c => c != this && c.seeded && c.FoodDays < 8f && CivUtility.WillingToSupply(Faction, c.Faction)
                        && Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile) < 35f)
            .OrderBy(c => c.FoodDays)
            .FirstOrDefault();
        if (hungry == null)
        {
            LastRelief = new ReliefDecision(ReliefResult.NoTarget);
            return null;
        }
        List<Pawn> porters = TakeAdults(2);
        if (porters.Count == 0)
        {
            LastRelief = new ReliefDecision(ReliefResult.NoPorters);
            return null;
        }
        lastSupplyTick = Find.TickManager.TicksGame;
        float sent = TakeFood(food * 0.3f);
        Band band = Band.Depart(BandMission.Supply, porters, this, hungry.parent, sent);
        LastRelief = new ReliefDecision(ReliefResult.Sent, sent, hungry.parent.Label);
        return band;
    }

    /// <summary>
    /// A new settlement is a group of people who pack up and walk. It needs a parent that can
    /// spare them, stores to feed them, and land worth settling; money alone does nothing.
    /// </summary>
    private string FoundNewSettlement()
    {
        float rate = RimCivMod.Settings.expansionRate;
        if (rate <= 0f) return "Disabled";
        if (Population < 9) return "Population";
        if (Workers.Count() < 6) return "Workers";
        if (FoodDays < 15f) return "Food";
        if (Wealth < 300f) return "Wealth";
        if (!CooledDown(lastSettlerTick, 30f)) return "Cooldown";
        if (Population < Capacity * 0.5f) return "RoomAtHome";
        if (!Rand.Chance(0.03f * rate * Temperament.Of(Faction).expansion * (SeatWanted(out _) ? SeatUrgency : 1f)))
            return "NoRoll";
        int leaving = Mathf.Clamp(Population / 3, 3, 6);
        while (leaving >= 3 && !CanFoundWith(leaving)) leaving--;
        if (leaving < 3) return "CannotSpareSettlers";
        if (CivUtility.SettlementsOf(Faction) >= 20)
        {
            return "FactionLimit";
        }
        if (TryFoundSeat(leaving))
        {
            return "SeatDeparted";
        }
        if (!ExpansionPlan.TryChoose(this, leaving, out PlanetTile site, out ExpansionGoal goal, out int _, out WorldObject partner))
        {
            NoteNoSite();
            return "NoSite";
        }
        lastSettlerTick = Find.TickManager.TicksGame;
        List<Pawn> settlers = TakeAdults(leaving);
        if (settlers.Count < 3)
        {
            AddResidents(settlers);
            return "TooFewSettlers";
        }
        Band band = Band.Depart(BandMission.Settle, settlers, this, null, TakeFood(ExpansionPlan.Provisions(settlers.Count)));
        band.foundsFoodTown = goal == ExpansionGoal.Food;
        band.corridorPartner = partner;
        band.SetDestination(site);
        stock.MoveShareTo(band.cargo, 0.3f);
        CivUtility.World.Chronicle("RimCiv.Chronicle.Settlers".Translate(Faction.Name, parent.Label, settlers.Count, ("RimCiv.Goal." + goal).Translate()));
        return "Departed";
    }

    private const float SeatUrgency = 3f;
    /// <summary>For the test: what the last attempt to found a seat came to.</summary>
    public static string LastSeatOutcome = "";
    private const float SeatSendRange = 40f;
    private const int SeatMinLand = 12;
    private const int SeatSearchTiles = 16;

    /// <summary>Whether the faction wants a seat founded within this town's reach, and where.</summary>
    private bool SeatWanted(out PlanetTile heart)
    {
        heart = PlanetTile.Invalid;
        if (!CivUtility.World.seatRequests.TryGetValue(Faction.GetUniqueLoadID(), out int tileId))
        {
            return false;
        }
        heart = new PlanetTile(tileId, Find.WorldGrid.Surface);
        return Find.WorldGrid.ApproxDistanceInTiles(Tile, heart) <= SeatSendRange * WorldScale.Factor;
    }

    /// <summary>For the test: sends seat settlers now if the faction asked for a seat within reach.</summary>
    public bool FoundSeatForTest() => SeatWanted(out _) && TryFoundSeat(3);

    /// <summary>Settlers for a new regional seat: the best land near the towns that need one.</summary>
    private bool TryFoundSeat(int leaving)
    {
        if (!SeatWanted(out PlanetTile heart) || !CanFoundWith(leaving))
        {
            return false;
        }
        PlanetTile best = PlanetTile.Invalid;
        int bestLand = SeatMinLand - 1;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            if (TileFinder.TryFindPassableTileWithTraversalDistance(heart, 2, SeatSearchTiles, out PlanetTile tile, t => CivUtility.IsGoodSite(t), tileFinderMode: TileFinderMode.Random))
            {
                // The land of the tile itself: a city draws on its region's food, not only on its own fields.
                int land = LandCapacity.BaseCapacity(tile);
                if (ExpansionPlan.CanSupport(this, tile, leaving) && land - CivUtility.World.FoodRisk(Faction, tile) > bestLand)
                {
                    best = tile;
                    bestLand = land - CivUtility.World.FoodRisk(Faction, tile);
                }
            }
        }
        if (!best.Valid)
        {
            // No land good enough near them: the request lapses, and the faction waits before asking again.
            CivUtility.World.seatRequests.Remove(Faction.GetUniqueLoadID());
            CivUtility.World.seatRequestFailed[Faction.GetUniqueLoadID()] = Find.TickManager.TicksGame;
            LastSeatOutcome = "no land for a city near them";
            return true;
        }
        lastSettlerTick = Find.TickManager.TicksGame;
        List<Pawn> settlers = TakeAdults(leaving);
        if (settlers.Count < 3)
        {
            AddResidents(settlers);
            LastSeatOutcome = "not enough adults to spare";
            return true;
        }
        Band band = Band.Depart(BandMission.Settle, settlers, this, null, TakeFood(ExpansionPlan.Provisions(settlers.Count)));
        band.SetDestination(best);
        band.foundsSeat = true;
        LastSeatOutcome = $"settlers sent to land for {bestLand}";
        stock.MoveShareTo(band.cargo, 0.3f);
        CivUtility.World.seatRequests.Remove(Faction.GetUniqueLoadID());
        CivUtility.World.Chronicle("RimCiv.Chronicle.SeatSettlers".Translate(Faction.Name, parent.Label, settlers.Count));
        return true;
    }

    private void WageWar()
    {
        float rate = RimCivMod.Settings.warIntensity;
        if (rate <= 0f || !CooledDown(lastWarTick, 45f) || !Rand.Chance(0.01f * rate * Temperament.Of(Faction).war))
        {
            return;
        }
        if (Population < 9 || Fighters < 5 || FoodDays < 10f)
        {
            return;
        }
        // Only worth marching on a place this army has a real chance against.
        if (OwnWarband == 0) return;
        WarAim aim = FactionStrategy.Aim(Faction);
        int warbandSize = ArmyAvailable;
        float campaignPower = CampaignPowerEstimate();
        float risk = CivUtility.World.pressure.DefensiveRisk(Faction, Population);
        float caution = FactionStrategy.Caution(Temperament.Of(Faction).war, risk);
        Community target = CivUtility.Communities
            .Where(c => c.seeded && c.Faction != Faction && Faction.HostileTo(c.Faction)
                        && (aim != WarAim.Protect || FactionStrategy.Threatens(c.Faction, Faction))
                        && (c.IsHamlet || CivUtility.SettlementsOf(c.Faction) > 1) && !CivUtility.World.HasTreaty(Faction, c.Faction, t => t.preventsWar)
                        && Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile) < 30f)
            .Where(c => Find.WorldReachability.CanReach(Tile, c.Tile))
            .Where(c => FactionStrategy.CanWin(campaignPower, c, caution))
            .OrderByDescending(c => FactionStrategy.Priority(this, c, aim))
            .FirstOrDefault();
        if (target != null)
        {
            MarchOn(target, warbandSize, aim);
        }
    }

    /// <summary>Sends a warband at a target. A player's hamlet sees it mustering, in time to answer.</summary>
    public Band MarchOn(Community target, int warbandSize, WarAim aim = WarAim.Legacy)
    {
        WorldStats.Add(Faction, WorldStats.WarsStarted);
        lastWarTick = Find.TickManager.TicksGame;
        List<Pawn> warband = TakeAdults(Mathf.Min(warbandSize, OwnWarband), fightersOnly: true);
        if (warband.Count == 0)
        {
            return null;
        }
        Band band = Band.Depart(BandMission.War, warband, this, target.parent, TakeFood(warband.Count * AdultNutritionPerDay * 10f));
        band.warAim = aim;
        if (aim != WarAim.Legacy) CivUtility.World.Chronicle("RimCiv.Campaign".Translate(Faction.Name, target.parent.Label, ("RimCiv.Aim." + aim).Translate()));
        int total = warband.Count + CallInTroops(band, warbandSize - warband.Count);
        CivUtility.World.Chronicle("RimCiv.Chronicle.War".Translate(Faction.Name, target.Faction.Name, target.parent.Label, total));
        if (target.IsHamlet)
        {
            band.Muster();
            CivUtility.WarnOfAttack(band, target, total);
        }
        return band;
    }

    public int Fighters => Workers.Count(p => !p.WorkTagIsDisabled(WorkTags.Violent) && !IsSoldier(p));

    public int OwnWarband => AvailableForMarch(0.6f);

    /// <summary>What a neighbour can lend without leaving itself defenceless or starving the march.</summary>
    private int TroopsToSpare => AvailableForMarch(ShareOfTroopsLent);

    private IEnumerable<Community> ArmyNeighbours => CivUtility.Communities
        .Where(c => c != this && c.Faction == Faction && c.seeded && !c.IsHamlet && (c.lastWarTick < 0 || c.CooledDown(c.lastWarTick, 45f))
                    && Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile) < RallyRadius)
        .OrderBy(c => Find.WorldGrid.ApproxDistanceInTiles(Tile, c.Tile));

    /// <summary>A real army: this place's warband plus what nearby settlements of the faction can lend.</summary>
    public int ArmyAvailable => OwnWarband + ArmyNeighbours.Sum(c => c.TroopsToSpare);

    /// <summary>Neighbours send fighters to join the army before it marches, and are that much weaker until they return.</summary>
    public int CallInTroops(Band army, int wanted)
    {
        int called = 0;
        foreach (Community neighbour in ArmyNeighbours.ToList())
        {
            if (called >= wanted)
            {
                break;
            }
            List<Pawn> troops = neighbour.TakeAdults(Mathf.Min(neighbour.TroopsToSpare, wanted - called), fightersOnly: true);
            if (troops.Count == 0)
            {
                continue;
            }
            neighbour.lastWarTick = Find.TickManager.TicksGame;
            Band rally = Band.Depart(BandMission.Rally, troops, neighbour, parent, neighbour.TakeFood(troops.Count * AdultNutritionPerDay * 10f));
            army.WaitFor(rally);
            called += troops.Count;
        }
        return called;
    }

    /// <summary>Everyone is gone: the place stops existing as a community.</summary>
    private void Collapse()
    {
        WorldStats.Add(Faction, WorldStats.Collapsed);
        if (!parent.Spawned)
        {
            return;
        }
        if (hungryDays > 5 && Faction != null)
        {
            CivUtility.World.RememberFoodFailure(Faction, Tile);
        }
        CivUtility.World.Chronicle("RimCiv.Chronicle.Collapsed".Translate(parent.Label, Faction.Name));
        CivUtility.ReplaceWithRuin(parent);
    }

    public override void PostPostRemove()
    {
        base.PostPostRemove();
        if (IsCapital && Faction != null)
        {
            Capitals.Lost(this);
        }
        CivUtility.Evacuate(this);
    }

    public override string CompInspectStringExtra()
    {
        if (!Active)
        {
            return null;
        }
        if (!seeded)
        {
            return "RimCiv.Inspect.Unseeded".Translate();
        }
        var text = new StringBuilder();
        if (IsCapital)
        {
            text.Append("RimCiv.Inspect.Capital".Translate(Faction.Name));
            text.AppendLine();
        }
        else if (IsRegional)
        {
            text.Append("RimCiv.Inspect.Regional".Translate(Faction.Name));
            text.AppendLine();
        }
        else if (plannedSeat)
        {
            text.Append("RimCiv.Inspect.PlannedSeat".Translate(Faction.Name));
            text.AppendLine();
        }
        int adults = residents.Count(p => p.ageTracker.Adult);
        text.Append("RimCiv.Inspect.Population".Translate(Population, adults, Capacity));
        text.AppendLine();
        text.Append("RimCiv.Inspect.Stores".Translate(FoodDays.ToString("0"), Wealth.ToString("0")));
        text.AppendLine();
        text.Append("RimCiv.Inspect.Output".Translate(FoodPerDayLabel, DailyNeed.ToString("0.0")));
        text.AppendLine();
        text.Append("RimCiv.Inspect.Level".Translate(level, wellbeing.ToStringPercent()));
        if (policy.walls != WallPlan.None)
        {
            text.AppendLine();
            text.Append("RimCiv.Inspect.Walls".Translate(("RimCiv.Walls." + policy.walls).Translate(), WallProgress.ToStringPercent()));
        }
        int soldiers = SoldierCount;
        if (soldiers > 0)
        {
            text.AppendLine();
            text.Append("RimCiv.Inspect.Garrison".Translate(soldiers, MedicineCount.ToString("0"), MedicineDays.ToString("0")));
        }
        if (hungryDays > 0)
        {
            text.AppendLine();
            text.Append("RimCiv.Inspect.Hungry".Translate(hungryDays));
        }
        if (role != TownRole.Common)
        {
            text.AppendLine();
            text.Append("RimCiv.Inspect.Role".Translate(("RimCiv.Role." + role).Translate()));
        }
        if (supplyRouteTarget != null)
        {
            text.AppendLine();
            text.Append("RimCiv.Inspect.SupplyRoute".Translate(supplyRouteTarget.Label));
        }
        if (roadOrderTarget != null && roadOrderDef != null)
        {
            text.AppendLine();
            text.Append("RimCiv.Inspect.RoadOrder".Translate(roadOrderDef.label, roadOrderTarget.Label));
        }
        if (corridorStart?.Spawned == true && corridorEnd?.Spawned == true)
            text.AppendLine().Append("RimCiv.Corridor".Translate(corridorStart.Label, corridorEnd.Label));
        return text.ToString();
    }
}
