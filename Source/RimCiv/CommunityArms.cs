using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace RimCiv;

/// <summary>
/// Weapons in store are handed out to the people who can use them: the unarmed first, then whoever
/// carries the worst. A weapon goes from the store into a real pawn's hands, so it is there when the
/// settlement is attacked; the one it replaces goes back into the store.
/// </summary>
public static class Arms
{
    private const float UpgradeMargin = 1.2f;

    private static readonly Dictionary<ThingDef, float> values = new Dictionary<ThingDef, float>();

    public static bool IsArm(ThingDef def) => def.IsWeapon && def.equipmentType == EquipmentType.Primary && !def.destroyOnDrop;

    public static float Value(ThingDef def)
    {
        if (!values.TryGetValue(def, out float value))
        {
            value = def.GetStatValueAbstract(StatDefOf.MarketValue, GenStuff.DefaultStuffFor(def));
            values[def] = value;
        }
        return value;
    }

    public static bool CanBearArms(Pawn pawn)
    {
        return pawn.RaceProps.Humanlike && !pawn.Dead && pawn.equipment != null && pawn.ageTracker.AgeBiologicalYears >= 13
               && !pawn.WorkTagIsDisabled(WorkTags.Violent)
               // A bonded blade isn't traded for a better rifle.
               && pawn.equipment.Primary?.TryGetComp<CompBladelinkWeapon>() == null;
    }

    public static float Carried(Pawn pawn) => pawn.equipment.Primary == null ? 0f : Value(pawn.equipment.Primary.def);

    public static int Unarmed(IEnumerable<Pawn> pawns) => pawns.Count(p => CanBearArms(p) && p.equipment.Primary == null);

    /// <summary>Fighters with nothing, or with a weapon worth less than half of the one on offer.</summary>
    public static int Outclassed(IEnumerable<Pawn> pawns, float onOffer) => onOffer <= 0f ? 0 : pawns.Count(p => CanBearArms(p) && Carried(p) < onOffer * 0.5f);

    public static float Best(Stockpile stock) => stock.items.Keys.Where(IsArm).Select(Value).DefaultIfEmpty(0f).Max();

    public static bool HasArmor(Pawn pawn) => pawn.apparel != null && pawn.apparel.WornApparel.Any(a => Workshop.IsArmor(a.def));

    public static int Unarmored(IEnumerable<Pawn> pawns) => pawns.Count(p => CanBearArms(p) && !HasArmor(p));

    /// <summary>Fighters without armour put on what is in store, if it fits over what they already wear.</summary>
    public static int DressFrom(Stockpile stock, IEnumerable<Pawn> pawns)
    {
        List<ThingDef> armor = stock.items.Keys.Where(Workshop.IsArmor).OrderByDescending(d => d.BaseMarketValue).ToList();
        if (armor.Count == 0)
        {
            return 0;
        }
        int dressed = 0;
        foreach (Pawn pawn in pawns.Where(p => CanBearArms(p) && p.apparel != null && !HasArmor(p)).ToList())
        {
            ThingDef fit = armor.FirstOrDefault(d => stock.Count(d) >= 1f && ApparelUtility.HasPartsToWear(pawn, d) && pawn.apparel.CanWearWithoutDroppingAnything(d));
            if (fit == null)
            {
                continue;
            }
            stock.Take(fit, 1f);
            pawn.apparel.Wear((Apparel)ThingMaker.MakeThing(fit, GenStuff.DefaultStuffFor(fit)), dropReplacedApparel: false);
            dressed++;
        }
        CivUtility.ArmorWorn += dressed;
        return dressed;
    }

    /// <summary>Weapons first, then armour.</summary>
    public static void Equip(Stockpile stock, IEnumerable<Pawn> pawns)
    {
        List<Pawn> list = pawns.ToList();
        Faction faction = list.FirstOrDefault()?.Faction;
        WorldStats.Add(faction, WorldStats.WeaponsIssued, ArmFrom(stock, list));
        WorldStats.Add(faction, WorldStats.ArmorWorn, DressFrom(stock, list));
    }

    /// <summary>Arms whoever needs it most from the store. Returns how many changed weapons.</summary>
    public static int ArmFrom(Stockpile stock, IEnumerable<Pawn> pawns)
    {
        List<ThingDef> weapons = stock.items.Keys.Where(IsArm).OrderByDescending(Value).ToList();
        if (weapons.Count == 0)
        {
            return 0;
        }
        int changed = 0;
        foreach (Pawn pawn in pawns.Where(CanBearArms).OrderBy(Carried).ToList())
        {
            ThingDef best = weapons.FirstOrDefault(d => stock.Count(d) >= 1f);
            if (best == null)
            {
                break;
            }
            if (Value(best) <= Carried(pawn) * UpgradeMargin)
            {
                continue;
            }
            stock.Take(best, 1f);
            ThingWithComps old = pawn.equipment.Primary;
            if (old != null)
            {
                pawn.equipment.Remove(old);
                stock.Add(old.def, 1f);
                old.Destroy();
            }
            pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(best, GenStuff.DefaultStuffFor(best)));
            changed++;
        }
        CivUtility.WeaponsIssued += changed;
        return changed;
    }
}
