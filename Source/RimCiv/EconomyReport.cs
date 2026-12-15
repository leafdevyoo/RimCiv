using System;
using System.IO;
using System.Linq;
using System.Text;
using Verse;

namespace RimCiv;

// One snapshot per loaded world when statistics are enabled. This is definition coverage,
// independent of whether any particular town has the climate, deposits, skills or stock.
internal static class EconomyReport
{
    internal static void Write()
    {
        try
        {
            var csv = new StringBuilder("package,kind,defName,classification,detail\n");
            void Row(Def def, string kind, string classification, string detail = null)
            {
                csv.AppendLine(string.Join(",", new[] { def.modContentPack?.PackageId, kind, def.defName,
                    classification, detail }.Select(DecisionLog.Quote)));
            }
            foreach (ThingDef d in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (d.plant != null && (d.plant.Sowable || d.plant.harvestedThingDef != null))
                    Row(d, "crop", EconomyDefs.CropExclusion(d.plant) ?? "candidate", d.plant.harvestedThingDef?.defName);
                if (d.building?.isResourceRock == true)
                    Row(d, "deposit", EconomyDefs.Deposits.Contains(d) ? "candidate" : "noYieldOrFrequency",
                        d.building.mineableThing?.defName);
                if (d.category == ThingCategory.Item)
                    Row(d, "item", EconomyDefs.IsRaw(d) ? "raw" : EconomyDefs.IsManufactured(d) ? "manufactured" :
                        d == RimWorld.ThingDefOf.Silver ? "currency" : "protected", EconomyDefs.IsOre(d) ? "mined" : null);
            }
            foreach (PawnKindDef k in DefDatabase<PawnKindDef>.AllDefsListForReading)
                if (k.race?.race?.Animal == true)
                    Row(k, "animal", k.RaceProps.packAnimal ? "pack" :
                        EconomyDefs.HerdCandidate(k.RaceProps, true) ? "pasture" : "noHerdRole", k.race.defName);
            foreach (RecipeDef r in DefDatabase<RecipeDef>.AllDefsListForReading)
            {
                if (r.products == null || r.products.Count == 0) continue;
                try
                {
                    Row(r, "recipe", "observed", string.Join("+", r.products.Select(p => p.count + " " + p.thingDef.defName))
                        + " / " + r.workerClass?.Name + " / " + r.IngredientValueGetter.GetType().Name
                        + " / " + string.Join("+", r.AllRecipeUsers.Select(u => u.defName)));
                }
                catch (Exception) { Row(r, "recipe", "unresolved"); }
            }
            string folder = Path.GetDirectoryName(WorldStats.FilePath);
            Directory.CreateDirectory(folder);
            string seed = GenText.SanitizeFilename(Find.World.info.seedString ?? "world");
            File.WriteAllText(Path.Combine(folder, "economy-" + seed + ".csv"), csv.ToString());
        }
        catch (Exception ex) { Log.Warning("[RimCiv] Economy report unavailable: " + ex.Message); }
    }
}
