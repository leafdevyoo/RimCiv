using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

public partial class Community
{
    // Match TakeAdults: teenagers who work but cannot leave must not inflate the army estimate.
    private System.Collections.Generic.IEnumerable<Pawn> MarchCandidates =>
        residents.Where(p => p.ageTracker.AgeBiologicalYears >= 16 && IsWorker(p)
            && !IsSoldier(p) && !p.WorkTagIsDisabled(WorkTags.Violent));

    private int AvailableForMarch(float share)
    {
        int eligible = MarchCandidates.Count();
        int reserve = Mathf.Max(HomeGuard, Mathf.CeilToInt(Population * 0.5f));
        int spare = Mathf.Min(Laborers.Count() - reserve, eligible - HomeGuard);
        // Keep a larger buffer where winter is long, without counting food in transit.
        float homeDays = Mathf.Max(10f, ReserveFoodDays * 0.4f);
        int provisioned = Mathf.FloorToInt((food - DailyNeed * homeDays) / (AdultNutritionPerDay * 10f));
        return Mathf.Max(0, Mathf.Min(spare, provisioned, Mathf.FloorToInt(eligible * share)));
    }

    private float EstimatedMarchPower(int count)
    {
        if (count <= 0) return 0f;
        return MarchCandidates.Select(BandBattle.Power).DefaultIfEmpty(0f).Average() * count;
    }

    // Estimate the actual randomly selected eligible adults, not the best possible army.
    private float CampaignPowerEstimate() => EstimatedMarchPower(OwnWarband)
        + ArmyNeighbours.Sum(c => c.EstimatedMarchPower(c.TroopsToSpare));

    internal bool CanFoundWith(int leaving)
    {
        if (leaving < 3 || Laborers.Count() - leaving < Mathf.Max(3, Mathf.CeilToInt(Population * 0.5f)))
            return false;
        if (residents.Count(p => p.ageTracker.AgeBiologicalYears >= 16 && IsWorker(p) && !IsSoldier(p)) < leaving)
            return false;
        float cargo = leaving * AdultNutritionPerDay * 20f;
        // Conservative: subtract only the child ration when forecasting remaining home consumption.
        float remainingNeed = Mathf.Max(0f, DailyNeed - leaving * ChildNutritionPerDay);
        return food - cargo >= remainingNeed * Mathf.Max(10f, ReserveFoodDays * 0.5f);
    }

    internal bool TryOccupy(Band army)
    {
        if (Population != 0 || parent is not Settlement town || town.HasMap || IsHamlet
            || captives.Count > 0 || livestock.Count > 0 || army.pawns.Count < 3)
        {
            return false;
        }
        int staying = army.pawns.Count / 2;
        float needed = staying * AdultNutritionPerDay * 10f;
        float contribution = Mathf.Max(0f, needed - food);
        if (LandCapacity.Capacity(Tile, this) < staying || contribution > army.food * 0.5f)
        {
            return false;
        }
        // Retire the old world object so incoming bands follow the existing lost-target logic.
        PlanetTile tile = Tile;
        string name = town.Label;
        town.Destroy();
        Settlement occupied = SettleUtility.AddNewHome(tile, army.Faction);
        occupied.Name = name;
        Community next = occupied.GetComponent<Community>();
        next.seeded = true;
        next.AddResidents(army.pawns.GetRange(0, staying));
        army.pawns.RemoveRange(0, staying);
        next.wildlife = wildlife;
        next.trees = trees;
        next.level = level;
        next.stoneCells = stoneCells;
        next.palisadeCells = palisadeCells;
        next.food = food + contribution;
        army.food -= contribution;
        stock.MoveAllTo(next.stock);
        CivUtility.World.Chronicle("RimCiv.Chronicle.Occupied".Translate(army.Faction.Name, name, staying));
        return true;
    }
}
