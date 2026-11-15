using RimWorld;
using Verse;

namespace RimCiv;

/// <summary>A kind of agreement. All behaviour is switched on by these flags, so treaties are data.</summary>
public class TreatyDef : Def
{
    public int minGoodwill = -100;
    public int durationDays;
    public int baseCost;
    public int goodwillOnSign;
    public int breakPenalty = 20;
    public bool ceasefire;
    public bool preventsWar;
    public bool allowsBorders;
    public bool tradeRoute;
    public bool defensive;
    public bool migration;
    public float aiSignChance = 1f;

    /// <summary>Whether two factions can sign this now. A ceasefire only ends a war: at peace it would do nothing.</summary>
    public bool Applies(Faction first, Faction second) => !ceasefire || first.HostileTo(second);
}

/// <summary>A signed agreement between two factions.</summary>
public class Treaty : IExposable
{
    public TreatyDef def;
    public Faction a;
    public Faction b;
    public int signedTick;
    public int expiresTick = -1;

    public bool Involves(Faction faction) => a == faction || b == faction;

    public bool Between(Faction first, Faction second) => Involves(first) && Involves(second);

    public Faction Other(Faction faction) => a == faction ? b : a;

    public bool Permanent => expiresTick < 0;

    public int DaysLeft => Permanent ? -1 : (expiresTick - Find.TickManager.TicksGame) / GenDate.TicksPerDay;

    public void ExposeData()
    {
        Scribe_Defs.Look(ref def, "def");
        Scribe_References.Look(ref a, "a");
        Scribe_References.Look(ref b, "b");
        Scribe_Values.Look(ref signedTick, "signedTick");
        Scribe_Values.Look(ref expiresTick, "expiresTick", -1);
    }
}
