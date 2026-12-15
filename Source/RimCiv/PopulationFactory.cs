using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// Creates founders, children and single external immigrants. Internal migration transfers existing pawns.
/// </summary>
public static class PopulationFactory
{
    private const float ChildShare = 0.18f;
    private const float CoupleShare = 0.8f;

    public static PawnKindDef PickKind(Faction faction)
    {
        var options = faction.def.pawnGroupMakers?
            .Where(maker => maker.kindDef == PawnGroupKindDefOf.Settlement)
            .SelectMany(maker => maker.options)
            .Where(option => option.kind.RaceProps.Humanlike && !option.kind.factionLeader)
            .ToList();
        if (options.NullOrEmpty())
        {
            return faction.def.basicMemberKind;
        }
        return options.RandomElementByWeight(option => option.selectionWeight).kind;
    }

    public static int FoundingPopulation(Community community)
    {
        WorldStartPreset start = WorldStartPreset.Current;
        float scale = community.IsCapital ? start.capitalScale : community.Profile.foundingScale;
        // Neighbours within reach share the same fields and game, so a town in a cluster starts with what its share feeds.
        float target = LandCapacity.FoundingRoom(community, start.shareOfLand) * start.shareOfLand * scale * Rand.Range(0.8f, 1.2f);
        // Leave room under the world limit for growth.
        float fairShare = RimCivMod.Settings.initialPeople * start.shareOfLimit * scale;
        return Mathf.Clamp(Mathf.RoundToInt(target), 4, Mathf.Clamp(Mathf.RoundToInt(fairShare), 5, Mathf.RoundToInt(18 * scale)));
    }

    /// <summary>Generates one founding-generation adult. Returns null if the kind can't be generated.</summary>
    public static Pawn GenerateAdult(Faction faction)
    {
        return Generate(new PawnGenerationRequest(PickKind(faction), faction, PawnGenerationContext.NonPlayer,
            forceGenerateNewPawn: true, canGeneratePawnRelations: false, inhabitant: true, allowAddictions: false));
    }

    internal static Pawn GenerateImmigrant(Faction faction)
    {
        PawnKindDef kind = PickKind(faction);
        if (kind == null || !kind.RaceProps.Humanlike || kind.factionLeader) return null;
        Pawn immigrant = Generate(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer,
            forceGenerateNewPawn: true, canGeneratePawnRelations: false, inhabitant: true,
            allowFood: false, allowAddictions: false, forceNoGear: true,
            developmentalStages: DevelopmentalStage.Adult, biologicalAgeRange: new FloatRange(18f, 55f)));
        if (immigrant == null) return null;
        // Some pawn kinds can still acquire apparel despite forceNoGear. Only strip the
        // newly generated pawn, before the community can issue anything from its stores.
        immigrant.equipment?.DestroyAllEquipment();
        immigrant.apparel?.DestroyAll();
        immigrant.inventory?.DestroyAll();
        return immigrant;
    }

    public static bool RollIsChild() => ModsConfig.BiotechActive && Rand.Chance(ChildShare);

    /// <summary>Generates a child of an existing couple in the founding generation.</summary>
    public static Pawn GenerateChild(Faction faction, Pawn mother, Pawn father)
    {
        Pawn child = Generate(new PawnGenerationRequest(mother.kindDef, faction, PawnGenerationContext.NonPlayer,
            forceGenerateNewPawn: true, canGeneratePawnRelations: false, allowFood: false, allowAddictions: false,
            inhabitant: true, fixedLastName: LastName(father), fixedIdeo: mother.Ideo,
            forcedXenotype: mother.genes?.Xenotype, developmentalStages: DevelopmentalStage.Child,
            biologicalAgeRange: new FloatRange(3f, 12f), forceNoGear: true));
        if (child != null)
        {
            child.SetMother(mother);
            child.SetFather(father);
        }
        return child;
    }

    /// <summary>A real birth to two residents.</summary>
    public static Pawn GenerateNewborn(Pawn mother, Pawn father)
    {
        // Children need Biotech's life stages. Without it the youngest allowed pawn is a teenager.
        bool biotech = ModsConfig.BiotechActive;
        Pawn baby = Generate(new PawnGenerationRequest(mother.kindDef, mother.Faction, PawnGenerationContext.NonPlayer,
            forceGenerateNewPawn: true, canGeneratePawnRelations: false, allowDowned: true, allowFood: false,
            allowAddictions: false, inhabitant: true, fixedBiologicalAge: biotech ? 0f : 14f,
            fixedLastName: LastName(father), fixedIdeo: biotech ? null : mother.Ideo, forcedXenotype: mother.genes?.Xenotype,
            developmentalStages: biotech ? DevelopmentalStage.Newborn : DevelopmentalStage.Adult, forceNoGear: true));
        if (baby != null)
        {
            baby.SetMother(mother);
            baby.SetFather(father);
        }
        return baby;
    }

    private static string LastName(Pawn pawn) => (pawn.Name as NameTriple)?.Last;

    private static Pawn Generate(PawnGenerationRequest request)
    {
        try
        {
            Pawn pawn = PawnGenerator.GeneratePawn(request);
            CivUtility.PeopleCreated++;
            CivUtility.CreatedThisSession.Add(pawn);
            return pawn;
        }
        catch (Exception ex)
        {
            Log.WarningOnce($"[RimCiv] Could not generate {request.KindDef?.defName}: {ex.Message}", (request.KindDef?.shortHash ?? 0) ^ 0x51C1);
            return null;
        }
    }

    /// <summary>Marries off a share of the adults, so a community has households, not a head count.</summary>
    public static List<(Pawn wife, Pawn husband)> FormCouples(List<Pawn> adults)
    {
        var women = adults.Where(p => p.gender == Gender.Female).InRandomOrder().ToList();
        var men = adults.Where(p => p.gender == Gender.Male).InRandomOrder().ToList();
        var couples = new List<(Pawn, Pawn)>();
        int wanted = Mathf.RoundToInt(Mathf.Min(women.Count, men.Count) * CoupleShare);
        for (int i = 0; i < wanted; i++)
        {
            women[i].relations.AddDirectRelation(PawnRelationDefOf.Spouse, men[i]);
            couples.Add((women[i], men[i]));
        }
        return couples;
    }
}
