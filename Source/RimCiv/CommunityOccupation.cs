using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

public partial class Community
{
    private int AvailableForMarch(float share)
    {
        int workers = Workers.Count();
        int dependents = Population - workers;
        int reserve = Mathf.Max(HomeGuard, Mathf.CeilToInt((workers + dependents) * 0.5f));
        int spare = Mathf.Min(workers - reserve, Fighters - HomeGuard);
        // Each marcher takes ten days of food. Keep ten days for the home population.
        int provisioned = Mathf.FloorToInt((food - DailyNeed * 10f) / (AdultNutritionPerDay * 10f));
        return Mathf.Max(0, Mathf.Min(spare, provisioned, Mathf.FloorToInt(Fighters * share)));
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
