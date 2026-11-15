using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// Attacking a settlement means fighting the people who actually live there. The first wave fills the
/// field; <see cref="SiegeWaves"/> brings out the rest.
/// </summary>
[HarmonyPatch(typeof(PawnGroupMakerUtility), nameof(PawnGroupMakerUtility.GeneratePawns))]
public static class Patch_SettlementDefenders
{
    public static bool Prefix(PawnGroupMakerParms parms, ref IEnumerable<Pawn> __result)
    {
        if (!RimCivMod.Settings.realDefenders || parms.groupKind != PawnGroupKindDefOf.Settlement || !parms.tile.Valid)
        {
            return true;
        }
        Community community = Find.WorldObjects.SettlementAt(parms.tile)?.GetComponent<Community>();
        if (community == null || !community.Active)
        {
            return true;
        }
        community.EnsureSeeded();
        var defenders = SiegeWaves.Reserves(community).Take(SiegeWaves.FirstWaveSize(parms.tile)).ToList();
        foreach (Pawn pawn in defenders)
        {
            community.residents.Remove(pawn);
            CivUtility.World.MarkAway(pawn, community.parent);
        }
        __result = defenders;
        return false;
    }
}

/// <summary>A storyteller raid becomes a real warband that leaves home and walks to you.</summary>
[HarmonyPatch(typeof(IncidentWorker_RaidEnemy), "TryExecuteWorker")]
public static class Patch_RealRaids
{
    public static bool Prefix(IncidentWorker_RaidEnemy __instance, IncidentParms parms, ref bool __result)
    {
        if (parms.forced || parms.quest != null || !(parms.target is Map map) || !map.IsPlayerHome)
        {
            return true;
        }
        if (RimCivMod.Settings.worldRaidsOnly)
        {
            // Failing here costs the storyteller this turn, so no other threat takes the raid's place.
            Traverse.Create(__instance).Method("TryResolveRaidFaction", parms).GetValue<bool>();
            if (parms.faction == null || parms.faction.def.humanlikeFaction)
            {
                __result = false;
                return false;
            }
            return true;
        }
        if (!RimCivMod.Settings.realRaids)
        {
            return true;
        }
        if (parms.faction != null && !parms.faction.def.humanlikeFaction)
        {
            return true;
        }
        if (!CivUtility.TrySendRaid(map, parms.faction, parms.points))
        {
            // A named human faction with nobody left to send simply has no raid in it.
            if (parms.faction != null)
            {
                __result = false;
                return false;
            }
            return true;
        }
        __result = true;
        return false;
    }
}

/// <summary>While the player is at war, part of the other threats simply don't happen.</summary>
[HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute))]
public static class Patch_WarRelief
{
    public static bool Prefix(IncidentWorker __instance, IncidentParms parms, ref bool __result)
    {
        IncidentCategoryDef category = __instance.def.category;
        if ((category != IncidentCategoryDefOf.ThreatBig && category != IncidentCategoryDefOf.ThreatSmall)
            || parms.forced || parms.quest != null || !(parms.target is Map map) || !map.IsPlayerHome)
        {
            return true;
        }
        if (Rand.Chance(RimCivMod.Settings.warRelief) && CivUtility.World.homeFront.UnderAttack)
        {
            __result = false;
            return false;
        }
        return true;
    }
}

/// <summary>Border recognition stops the goodwill loss for settling near a faction.</summary>
[HarmonyPatch(typeof(SettlementProximityGoodwillUtility), nameof(SettlementProximityGoodwillUtility.AppendProximityGoodwillOffsets))]
public static class Patch_BorderRecognition
{
    public static void Postfix(List<Pair<Settlement, int>> outOffsets)
    {
        outOffsets.RemoveAll(offset => CivUtility.World.HasTreaty(Faction.OfPlayer, offset.First.Faction, t => t.allowsBorders));
    }
}

[HarmonyPatch(typeof(FactionDialogMaker), nameof(FactionDialogMaker.FactionDialogFor))]
public static class Patch_DiplomacyOption
{
    public static void Postfix(ref DiaNode __result, Pawn negotiator, Faction faction)
    {
        if (!DiplomacyDialog.CanNegotiate(faction))
        {
            return;
        }
        DiaNode root = __result;
        var option = new DiaOption("RimCiv.Dialog.Open".Translate())
        {
            linkLateBind = () => DiplomacyDialog.Root(new Negotiation(negotiator, faction, new Purse(negotiator.Map), negotiator.Map.Tile), root)
        };
        root.options.Insert(root.options.Count - 1, option);
    }
}

[HarmonyPatch(typeof(Settlement), nameof(Settlement.GetFloatMenuOptions), typeof(Caravan))]
public static class Patch_EnvoyFloatMenu
{
    public static void Postfix(Settlement __instance, Caravan caravan, ref IEnumerable<FloatMenuOption> __result)
    {
        __result = __result.Concat(CaravanArrivalAction_Negotiate.GetFloatMenuOptions(caravan, __instance));
    }
}

[HarmonyPatch(typeof(Caravan), nameof(Caravan.GetGizmos))]
public static class Patch_FoundHamletGizmo
{
    public static void Postfix(Caravan __instance, ref IEnumerable<Gizmo> __result)
    {
        if (__instance.Faction == Faction.OfPlayer)
        {
            __result = __result.Append(FoundCommand(__instance));
            Settlement here = Find.WorldObjects.SettlementAt(__instance.Tile);
            if (here != null && here.Faction != null && !here.Faction.HostileTo(Faction.OfPlayer) && Emissary.CanApproach(__instance, here).Accepted)
            {
                __result = __result.Append(DiplomacyCommand(__instance, here));
            }
        }
    }

    private static Gizmo DiplomacyCommand(Caravan caravan, Settlement settlement)
    {
        return new Command_Action
        {
            defaultLabel = "RimCiv.Dialog.Open".Translate(),
            defaultDesc = "RimCiv.Envoy.TalkDesc".Translate(settlement.Label),
            icon = ContentFinder<Texture2D>.Get("UI/RimCiv/Census"),
            action = () => Emissary.Talk(caravan, settlement)
        };
    }

    private static Gizmo FoundCommand(Caravan caravan)
    {
        var settlers = caravan.PawnsListForReading.Where(p => p.RaceProps.Humanlike && p.IsFreeColonist).ToList();
        var command = new Command_Action
        {
            defaultLabel = "RimCiv.Hamlet.Found".Translate(),
            defaultDesc = "RimCiv.Hamlet.FoundDesc".Translate(TileProfile.Get(caravan.Tile).Describe()),
            icon = SettleUtility.SettleCommandTex,
            action = () => Find.WindowStack.Add(new Dialog_PickPawns("RimCiv.Hamlet.Found".Translate(), settlers, 2, chosen => Hamlet.Found(caravan, chosen)))
        };
        var reason = new System.Text.StringBuilder();
        if (!TileFinder.IsValidTileForNewSettlement(caravan.Tile, reason))
        {
            command.Disable(reason.ToString());
        }
        else if (settlers.Count < 2)
        {
            command.Disable("RimCiv.Hamlet.NeedTwo".Translate());
        }
        return command;
    }
}
