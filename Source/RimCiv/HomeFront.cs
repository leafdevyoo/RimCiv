using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimCiv;

/// <summary>
/// The player's home seen from the world. With storyteller raids off, enemy factions decide on their
/// own when to march on it; and whichever way a war comes, the other threats ease off while it lasts.
/// </summary>
public class HomeFront : IExposable
{
    private const int RecoveryDays = 5;
    private const float MaxDailyChance = 0.5f;

    public int graceDays = 15;
    public int attacksSent;
    private int lastAttackTick = -1;

    public void ExposeData()
    {
        Scribe_Values.Look(ref attacksSent, "attacksSent");
        Scribe_Values.Look(ref lastAttackTick, "lastAttackTick", -1);
    }

    public void NoteAttack()
    {
        attacksSent++;
        lastAttackTick = Find.TickManager.TicksGame;
    }

    private float DaysSinceAttack => (float)(Find.TickManager.TicksGame - System.Math.Max(lastAttackTick, 0)) / GenDate.TicksPerDay;

    private static bool WarbandOnTheWay => Find.WorldObjects.AllWorldObjects.OfType<Band>()
        .Any(b => (b.mission == BandMission.Raid || b.mission == BandMission.War) && b.target?.Faction == Faction.OfPlayer);

    /// <summary>A warband coming, enemies on the map, or the days right after, while the colony picks itself up.</summary>
    public bool UnderAttack
    {
        get
        {
            bool recovering = lastAttackTick >= 0 && DaysSinceAttack < RecoveryDays;
            return recovering || WarbandOnTheWay || Find.Maps.Any(m => m.IsPlayerHome && GenHostility.AnyHostileActiveThreatToPlayer(m));
        }
    }

    /// <summary>The longer it's been quiet, the likelier someone comes, so the mean gap stays near the chosen number of days.</summary>
    public void Daily()
    {
        // Only a raid on this colony holds back the next one: a slow march on a far hamlet shouldn't silence the front for weeks.
        bool raidComing = Find.WorldObjects.AllWorldObjects.OfType<Band>().Any(b => b.mission == BandMission.Raid && b.target?.Faction == Faction.OfPlayer);
        if (!RimCivMod.Settings.worldRaidsOnly || RimCivMod.Settings.warIntensity <= 0f || GenDate.DaysPassed < graceDays || raidComing)
        {
            return;
        }
        float gap = RimCivMod.Settings.homeRaidDays / UnityEngine.Mathf.Max(RimCivMod.Settings.warIntensity, 0.1f);
        float chance = UnityEngine.Mathf.Lerp(0f, MaxDailyChance, UnityEngine.Mathf.InverseLerp(gap * 0.5f, gap * 1.5f, DaysSinceAttack));
        if (Rand.Chance(chance))
        {
            TryAttack();
        }
    }

    /// <summary>Those with the most people to spare come first. Anyone already fighting on other fronts has less reason to open a new one.</summary>
    public bool TryAttack()
    {
        Map home = Find.Maps.Where(m => m.IsPlayerHome).RandomElementWithFallback();
        if (home == null)
        {
            return false;
        }
        var candidates = CivUtility.RaidSources(home).GroupBy(c => c.Faction).ToList();
        if (!candidates.TryRandomElementByWeight(g => g.Sum(c => c.Fighters) * (1.01f - CivUtility.World.pressure.Of(g.Key)), out IGrouping<Faction, Community> attackers))
        {
            return false;
        }
        return CivUtility.TrySendRaid(home, attackers.Key, StorytellerUtility.DefaultThreatPointsNow(home));
    }
}
