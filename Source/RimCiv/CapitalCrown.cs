using HarmonyLib;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

[StaticConstructorOnStartup]
public static class RimCivTextures
{
    public static readonly Texture2D Crown = ContentFinder<Texture2D>.Get("UI/RimCiv/Crown");
}

/// <summary>
/// A small gold crown on the corner of each capital's map icon, fading with the icon as you zoom in. The faction's
/// own icon and the settlement's name stay as they are.
/// </summary>
[HarmonyPatch(typeof(ExpandableWorldObjectsUtility), nameof(ExpandableWorldObjectsUtility.ExpandableWorldObjectsOnGUI))]
public static class Patch_CapitalCrown
{
    private const float CrownScale = 0.75f;
    private const float RegionalCrownScale = 0.55f;
    private static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
    private static readonly Color Silver = new Color(0.82f, 0.85f, 0.9f);

    public static void Postfix()
    {
        if (!WorldRendererUtility.WorldRendered || Find.World == null || Event.current.type != EventType.Repaint)
        {
            return;
        }
        WorldSignals.Draw();
        foreach (Community community in CivUtility.Communities)
        {
            if (!community.IsSeat)
            {
                continue;
            }
            WorldObject capital = community.parent;
            float shown = ExpandableWorldObjectsUtility.TransitionPct(capital);
            if (shown <= 0f || ExpandableWorldObjectsUtility.HiddenByRules(capital))
            {
                continue;
            }
            Rect icon = ExpandableWorldObjectsUtility.ExpandedIconScreenRect(capital, shown);
            // A regional city wears a smaller silver crown.
            float size = icon.width * (community.IsCapital ? CrownScale : RegionalCrownScale);
            var crown = new Rect(icon.xMax - size * 0.75f, icon.y - size * 0.55f, size, size);
            Color tint = community.IsCapital ? Gold : Silver;
            GUI.color = new Color(tint.r, tint.g, tint.b, shown);
            GUI.DrawTexture(crown, RimCivTextures.Crown);
            GUI.color = Color.white;
        }
    }
}
