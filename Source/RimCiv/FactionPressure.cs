using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>A battle one side remembers: who hit them, what it cost, and whether a settlement fell.</summary>
public class WarRecord : IExposable
{
    public Faction victim;
    public Faction enemy;
    public int lost;
    public bool fell;
    public int tick;

    public void ExposeData()
    {
        Scribe_References.Look(ref victim, "victim");
        Scribe_References.Look(ref enemy, "enemy");
        Scribe_Values.Look(ref lost, "lost");
        Scribe_Values.Look(ref fell, "fell");
        Scribe_Values.Look(ref tick, "tick");
    }
}

/// <summary>
/// How badly each faction needs peace, measured from what actually happened to it: enemies fighting
/// it at once, people lost, settlements fallen. Checked every few days, and after any battle.
/// </summary>
public class Pressure : IExposable
{
    private const int MemoryDays = 30;
    private const int CheckEveryDays = 5;
    private const int OfferCooldownDays = 20;
    private const float OfferAt = 0.5f;

    private List<WarRecord> records = new List<WarRecord>();
    private Dictionary<string, float> urgency = new Dictionary<string, float>();
    private Dictionary<string, int> lastOffer = new Dictionary<string, int>();
    private bool dirty;
    private int lastCheckTick = -999999;

    public void ExposeData()
    {
        Scribe_Collections.Look(ref records, "records", LookMode.Deep);
        Scribe_Collections.Look(ref urgency, "urgency", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref lastOffer, "lastOffer", LookMode.Value, LookMode.Value);
        Scribe_Values.Look(ref dirty, "dirty");
        Scribe_Values.Look(ref lastCheckTick, "lastCheckTick", -999999);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            records ??= new List<WarRecord>();
            urgency ??= new Dictionary<string, float>();
            lastOffer ??= new Dictionary<string, int>();
            records.RemoveAll(r => r.victim == null || r.enemy == null);
        }
    }

    public float Of(Faction faction) => urgency.TryGetValue(faction.GetUniqueLoadID(), out float value) ? value : 0f;

    // A declaration of hostility by itself contributes nothing. Records expire on the same
    // horizon as diplomacy, and a small village feels a casualty more than a large capital.
    public float DefensiveRisk(Faction faction, int population)
    {
        int oldest = Find.TickManager.TicksGame - MemoryDays * GenDate.TicksPerDay;
        int costlyBattles = 0, lost = 0, falls = 0;
        foreach (WarRecord record in records)
        {
            if (record.victim != faction || record.tick < oldest || (record.lost == 0 && !record.fell)) continue;
            costlyBattles++;
            lost += record.lost;
            if (record.fell) falls++;
        }
        return Mathf.Clamp01((costlyBattles - 1) * 0.10f + lost / (float)Mathf.Max(1, population + lost) + falls * 0.25f);
    }

    public void Record(Faction victim, Faction enemy, int lost, bool fell)
    {
        records.Add(new WarRecord { victim = victim, enemy = enemy, lost = lost, fell = fell, tick = Find.TickManager.TicksGame });
        dirty = true;
    }

    public void Daily()
    {
        if (dirty || Find.TickManager.TicksGame - lastCheckTick >= CheckEveryDays * GenDate.TicksPerDay)
        {
            Check();
        }
    }

    public void Check()
    {
        dirty = false;
        lastCheckTick = Find.TickManager.TicksGame;
        int oldest = lastCheckTick - MemoryDays * GenDate.TicksPerDay;
        records.RemoveAll(r => r.tick < oldest);
        foreach (Faction faction in Find.FactionManager.AllFactionsListForReading.Where(f => !f.defeated && DiplomacyDialog.CanNegotiate(f)).ToList())
        {
            float value = Measure(faction);
            urgency[faction.GetUniqueLoadID()] = value;
            if (value >= OfferAt)
            {
                TryOffer(faction);
            }
        }
    }

    public List<Faction> EnemiesOf(Faction faction)
    {
        var enemies = records.Where(r => r.victim == faction).Select(r => r.enemy).ToList();
        enemies.AddRange(Find.WorldObjects.AllWorldObjects.OfType<Band>()
            .Where(b => b.mission == BandMission.War && b.target?.Faction == faction).Select(b => b.Faction));
        return enemies.Where(e => e != faction).Distinct().ToList();
    }

    private float Measure(Faction faction)
    {
        int population = CivUtility.Communities.Where(c => c.Faction == faction).Sum(c => c.Population);
        var own = records.Where(r => r.victim == faction).ToList();
        int enemies = EnemiesOf(faction).Count;
        float war = enemies >= 3 ? 0.6f : enemies == 2 ? 0.35f : enemies == 1 ? 0.1f : 0f;
        int lost = own.Sum(r => r.lost);
        float losses = lost == 0 ? 0f : 0.6f * Mathf.Min(1f, 3f * lost / (population + lost));
        float fallen = Mathf.Min(0.4f, 0.2f * own.Count(r => r.fell));
        return Mathf.Clamp01(war + losses + fallen);
    }

    /// <summary>Peace for those at the player's throat, an alliance for those who already like the player.</summary>
    public static TreatyDef Wanted(Faction faction)
    {
        var open = DefDatabase<TreatyDef>.AllDefsListForReading
            .Where(d => CivUtility.World.GetTreaty(Faction.OfPlayer, faction, d) == null && d.Applies(faction, Faction.OfPlayer)
                        && faction.GoodwillWith(Faction.OfPlayer) >= PactTerms.NeededGoodwill(d, faction))
            .ToList();
        if (faction.HostileTo(Faction.OfPlayer))
        {
            return open.FirstOrDefault(d => d.ceasefire);
        }
        return open.FirstOrDefault(d => d.defensive);
    }

    private void TryOffer(Faction faction)
    {
        string id = faction.GetUniqueLoadID();
        int now = Find.TickManager.TicksGame;
        if (lastOffer.TryGetValue(id, out int last) && now - last < OfferCooldownDays * GenDate.TicksPerDay)
        {
            return;
        }
        TreatyDef def = Wanted(faction);
        if (def == null)
        {
            return;
        }
        lastOffer[id] = now;
        int price = PactTerms.Price(def, faction, null);
        string enemies = string.Join(", ", EnemiesOf(faction).Select(e => e.Name));
        string terms = price < 0 ? "RimCiv.Offer.TheyPay".Translate(-price) : "RimCiv.Offer.Free".Translate();
        var letter = (ChoiceLetter_PactOffer)LetterMaker.MakeLetter("RimCiv.Offer.Label".Translate(faction.Name),
            "RimCiv.Offer.Text".Translate(faction.NameColored, enemies, def.LabelCap, terms, def.description), RimCivDefOf.RimCiv_PactOffer, faction);
        letter.treaty = def;
        letter.price = price;
        letter.StartTimeout(5 * GenDate.TicksPerDay);
        Find.LetterStack.ReceiveLetter(letter);
        CivUtility.World.Chronicle("RimCiv.Chronicle.Offer".Translate(faction.Name, def.label));
    }
}

/// <summary>What a treaty costs right now. The same terms apply whoever asks first.</summary>
public static class PactTerms
{
    private const int MaxGoodwillEase = 40;

    private static float Urgency(Faction faction) => CivUtility.World.pressure.Of(faction);

    public static int NeededGoodwill(TreatyDef def, Faction faction)
    {
        return def.minGoodwill - Mathf.RoundToInt(Urgency(faction) * MaxGoodwillEase);
    }

    public static int LowestGoodwill(Faction faction) => DefDatabase<TreatyDef>.AllDefsListForReading.Min(d => NeededGoodwill(d, faction));

    public static int RichestStore(Faction faction)
    {
        return Mathf.FloorToInt(CivUtility.Communities.Where(c => c.Faction == faction && c.seeded).Select(c => c.stock.Count(ThingDefOf.Silver)).DefaultIfEmpty(0f).Max());
    }

    /// <summary>
    /// Silver the player pays: the full price at peace, nothing at half urgency, and below zero the
    /// faction is the one paying, out of what it really has. A good talker gets the better of it either way.
    /// </summary>
    public static int Price(TreatyDef def, Faction faction, Pawn negotiator)
    {
        float skill = negotiator == null ? 0f : Mathf.Clamp(negotiator.skills.GetSkill(SkillDefOf.Social).Level * 0.02f, 0f, 0.4f);
        float share = 1f - 2f * Urgency(faction);
        if (share >= 0f)
        {
            return Mathf.RoundToInt(def.baseCost * share * (1f - skill));
        }
        return -Mathf.Min(Mathf.RoundToInt(def.baseCost * -share * (1f + skill)), RichestStore(faction));
    }

    public static void Conclude(TreatyDef def, Faction faction, int price)
    {
        CivUtility.World.Sign(Faction.OfPlayer, faction, def);
        if (price < 0)
        {
            SendPayment(faction, -price);
        }
    }

    /// <summary>The money comes the way everything else does: someone real carries it from a real store.</summary>
    private static void SendPayment(Faction faction, int amount)
    {
        Community source = CivUtility.Communities.Where(c => c.Faction == faction && c.seeded && c.stock.Count(ThingDefOf.Silver) >= 1f && c.Workers.Any())
            .OrderByDescending(c => c.stock.Count(ThingDefOf.Silver)).FirstOrDefault();
        WorldObject destination = source == null ? null : Destination(source);
        List<Pawn> porters = destination == null ? null : source.TakeAdults(1);
        if (porters.NullOrEmpty())
        {
            Messages.Message("RimCiv.Offer.NoPayment".Translate(faction.Name), MessageTypeDefOf.NeutralEvent);
            return;
        }
        Band band = Band.Depart(BandMission.PactPayment, porters, source, destination, source.TakeFood(Community.AdultNutritionPerDay * 10f));
        band.cargo.Add(ThingDefOf.Silver, source.stock.Take(ThingDefOf.Silver, amount));
        Messages.Message("RimCiv.Offer.PaymentSent".Translate(faction.Name, Mathf.FloorToInt(band.cargo.Count(ThingDefOf.Silver)), destination.Label), band, MessageTypeDefOf.PositiveEvent);
    }

    private static WorldObject Destination(Community source)
    {
        Map home = CivUtility.NearestPlayerHome(source.Tile);
        if (home != null)
        {
            return home.Parent;
        }
        return CivUtility.Communities.FirstOrDefault(c => c.IsHamlet && c.Faction == Faction.OfPlayer)?.parent;
    }
}

/// <summary>A faction in trouble comes to the player first. The offer only stands for a few days.</summary>
public class ChoiceLetter_PactOffer : ChoiceLetter
{
    public TreatyDef treaty;
    public int price;

    public override bool CanDismissWithRightClick => false;

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            if (ArchivedOnly)
            {
                yield return Option_Close;
                yield break;
            }
            Faction faction = relatedFaction;
            var accept = new DiaOption("RimCiv.Offer.Accept".Translate())
            {
                action = () =>
                {
                    PactTerms.Conclude(treaty, faction, price);
                    Find.LetterStack.RemoveLetter(this);
                },
                resolveTree = true
            };
            if (CivUtility.World.GetTreaty(Faction.OfPlayer, faction, treaty) != null)
            {
                accept.Disable("RimCiv.Offer.AlreadySigned".Translate());
            }
            yield return accept;
            yield return Option_Reject;
            yield return Option_Postpone;
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Defs.Look(ref treaty, "treaty");
        Scribe_Values.Look(ref price, "price");
    }
}
