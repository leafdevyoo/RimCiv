using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

public class RecentClash : IExposable
{
    public PlanetTile tile;
    public int expires;

    public void ExposeData()
    {
        Scribe_Values.Look(ref tile, "tile", PlanetTile.Invalid);
        Scribe_Values.Look(ref expires, "expires");
    }
}

[StaticConstructorOnStartup]
internal static class WorldSignals
{
    private static readonly Texture2D Walk = ContentFinder<Texture2D>.Get("UI/RimCiv/Walk");
    private static readonly Texture2D Banner = ContentFinder<Texture2D>.Get("UI/RimCiv/Banner");
    private static readonly Texture2D Founding = ContentFinder<Texture2D>.Get("UI/RimCiv/Founding");
    private static readonly Texture2D Clash = ContentFinder<Texture2D>.Get("UI/RimCiv/Clash");

    internal static void Draw()
    {
        Color previous = GUI.color;
        foreach (WorldObject obj in Find.WorldObjects.AllWorldObjects)
        {
            if (obj is not Band band || band.Tile.Layer != Find.WorldSelector.SelectedLayer) continue;
            bool settlers = band.mission == BandMission.Settle;
            bool moving = settlers || band.mission == BandMission.Migrate;
            bool army = band.mission is BandMission.War or BandMission.Raid or BandMission.Rally;
            if (!moving && !army) continue;
            float alpha = ExpandableWorldObjectsUtility.TransitionPct(band);
            if (alpha <= 0f || ExpandableWorldObjectsUtility.HiddenByRules(band)) continue;
            Rect rect = ExpandableWorldObjectsUtility.ExpandedIconScreenRect(band, alpha);
            Color tint = Color.Lerp(band.ExpandingIconColor, Color.white, 0.35f);
            tint.a = alpha;
            GUI.color = tint;
            float size = Mathf.Clamp(rect.width * 0.8f, 12f, 22f);
            GUI.DrawTexture(new Rect(rect.xMax - 3f, rect.yMin - size * 0.4f, size, size), army ? Banner : Walk);
            if (settlers && band.destination.Valid)
                DrawAt(band.destination, Founding, 18f);
        }
        GUI.color = Color.white;
        foreach (RecentClash clash in CivUtility.World.recentClashes)
            if (clash.expires > Find.TickManager.TicksGame) DrawAt(clash.tile, Clash, 19f);
        GUI.color = previous;
    }

    private static void DrawAt(PlanetTile tile, Texture2D icon, float size)
    {
        if (!tile.Valid || tile.Layer != Find.WorldSelector.SelectedLayer) return;
        Vector3 world = Find.WorldGrid.GetTileCenter(tile);
        if (WorldRendererUtility.HiddenBehindTerrainNow(world)) return;
        Vector2 screen = GenWorldUI.WorldToUIPosition(world);
        GUI.DrawTexture(new Rect(screen.x - size / 2f, screen.y - size, size, size), icon);
    }
}
