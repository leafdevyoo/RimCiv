using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// Bigger planets have the same number of factions spread over more land, so distances that make a homeland on a
/// 30% planet make a crowd on a 100% one. Reaches grow with the square root of the planet coverage: the same on 30%,
/// about a third more on 50%, nearly double on 100%.
/// </summary>
public static class WorldScale
{
    private const float ReferenceCoverage = 0.3f;

    public static float For(float coverage) => Mathf.Clamp(Mathf.Sqrt(coverage / ReferenceCoverage), 1f, 2f);

    public static float Factor => Find.World?.info == null ? 1f : For(Find.World.info.planetCoverage);
}
