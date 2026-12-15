using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

public partial class Community
{
    // A planning hint for gathering and tribute, never available stock. Consider one unfunded
    // batch per depleted product, and only if one missing ingredient would unlock the job.
    private Dictionary<ThingDef, float> WorkshopShortages()
    {
        var wanted = new Dictionary<ThingDef, float>();
        if (IsHamlet || workshopJob != null || WorkshopGoodsValue >= Population * WorkshopGoodsValuePerPerson)
            return wanted;

        TechLevel era = CivUtility.World.TechOf(Faction);
        foreach (var pair in WorkshopRecipe.ByProduct)
        {
            if (stock.Count(pair.Key) >= 1f || !Workshop.CanMake(this, pair.Key)) continue;
            ThingDef best = null;
            float units = 0f;
            foreach (var option in pair.Value)
            {
                if (!option.AllowedAt(this, era)) continue;
                ThingDef missing = null;
                float gap = 0f;
                int missingKinds = 0;
                foreach (var input in option.Inputs)
                {
                    float deficit = input.Value - stock.Count(input.Key);
                    if (deficit <= 0f) continue;
                    if (++missingKinds > 1) break;
                    missing = input.Key;
                    gap = deficit;
                }
                if (missingKinds > 1 || !option.Skilled(this)) continue;
                if (missing == null)
                {
                    // An affordable alternative already exists.
                    best = null;
                    break;
                }
                if (best == null || gap * missing.BaseMarketValue < units * best.BaseMarketValue)
                {
                    best = missing;
                    units = gap;
                }
            }
            if (best != null && (!wanted.TryGetValue(best, out float prior) || units > prior)) wanted[best] = units;
        }
        if (wanted.Count == 0) return wanted;
        foreach (var band in Find.WorldObjects.AllWorldObjects.OfType<Band>())
        {
            if (band.mission != BandMission.Tribute || band.target != parent) continue;
            foreach (var item in band.cargo.items)
                if (wanted.TryGetValue(item.Key, out float gap))
                {
                    if (item.Value >= gap) wanted.Remove(item.Key);
                    else wanted[item.Key] = gap - item.Value;
                }
        }
        return wanted;
    }

    // Food keeps its existing share. Load only the requested units before the usual value/mass sort.
    private void LoadWorkshopInputs(Band band, Community destination, ref float capacity)
    {
        if (destination == null || capacity <= 0f) return;
        foreach (var item in destination.WorkshopShortages())
        {
            ThingDef d = item.Key;
            if (d == ThingDefOf.Silver || d.IsMedicine || stock.Count(d) < 1f) continue;
            float needed = Mathf.Ceil(item.Value) - band.cargo.Count(d);
            float mass = d.GetStatValueAbstract(StatDefOf.Mass);
            if (needed <= 0f || mass <= 0f) continue;
            // Do not apply the building reserve to an input construction never uses.
            float available = d == ThingDefOf.Steel || d == ThingDefOf.WoodLog || d == Land.stone || d == WallMaterial
                ? SpareRaw(d) : stock.Count(d);
            float units = Mathf.Floor(Mathf.Min(available, Mathf.Min(needed, capacity / mass)));
            if (units < 1f) continue;
            band.cargo.Add(d, stock.Take(d, units));
            capacity -= units * mass;
            DecisionLog.Record(this, "workshopCargo", d.defName, band);
        }
    }
}
