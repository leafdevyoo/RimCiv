using System.Collections.Generic;
using RimWorld;
using Verse;

namespace RimCiv;

/// <summary>
/// A faction's character: how keen it is to found settlements, go to war, build roads and trade. Read from the
/// kind of faction, then varied a little per faction, so two tribes in the same world don't act alike. It only
/// weights the same rules; nothing a faction does depends on it alone.
/// </summary>
public class Temperament
{
    private const float Variation = 0.15f;

    public string kind;
    public float expansion = 1f;
    public float war = 1f;
    public float roads = 1f;
    public float trade = 1f;

    private static readonly Dictionary<Faction, Temperament> cache = new Dictionary<Faction, Temperament>();
    private static readonly Temperament Neutral = new Temperament { kind = "Civil" };

    public static Temperament Of(Faction faction)
    {
        if (faction == null)
        {
            return Neutral;
        }
        if (!cache.TryGetValue(faction, out Temperament temperament))
        {
            temperament = Make(faction);
            cache[faction] = temperament;
        }
        return temperament;
    }

    private static Temperament Make(Faction faction)
    {
        FactionDef def = faction.def;
        Temperament t;
        if (def.permanentEnemy || def.defName.Contains("Pirate"))
        {
            t = new Temperament { kind = "Raider", expansion = 0.7f, war = 1.6f, roads = 0.2f, trade = 0.4f };
        }
        else if (!def.royalTitleTags.NullOrEmpty())
        {
            t = new Temperament { kind = "Imperial", expansion = 0.8f, war = 1f, roads = 1.5f, trade = 1.2f };
        }
        else if (def.techLevel <= TechLevel.Neolithic)
        {
            t = new Temperament { kind = "Tribal", expansion = 1.3f, war = 1.1f, roads = 0.5f, trade = 0.8f };
        }
        else if (def.techLevel == TechLevel.Medieval)
        {
            t = new Temperament { kind = "Feudal", expansion = 1.1f, war = 1.2f, roads = 1f, trade = 1f };
        }
        else
        {
            t = new Temperament { kind = "Civil", expansion = 1f, war = 0.7f, roads = 1.3f, trade = 1.3f };
        }
        // Seeded by the faction, so it keeps its character across saves.
        Rand.PushState(faction.loadID * 7919 + 13);
        t.expansion *= Rand.Range(1f - Variation, 1f + Variation);
        t.war *= Rand.Range(1f - Variation, 1f + Variation);
        t.roads *= Rand.Range(1f - Variation, 1f + Variation);
        t.trade *= Rand.Range(1f - Variation, 1f + Variation);
        Rand.PopState();
        return t;
    }

    public string Label => ("RimCiv.Temperament." + kind).Translate();
}
