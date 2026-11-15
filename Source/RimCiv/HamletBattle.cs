using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RimCiv;

/// <summary>
/// A real battle at a hamlet. If nobody of the player's is left standing, the attackers take the
/// wounded and the animals and carry on to the hamlet itself. A caravan only protects it by winning.
/// </summary>
public class HamletBattle : IExposable
{
    public WorldObject hamlet;
    public MapParent battlefield;
    public Faction faction;
    public WorldObject home;
    public List<Pawn> enemies = new List<Pawn>();

    public void ExposeData()
    {
        Scribe_References.Look(ref hamlet, "hamlet");
        Scribe_References.Look(ref battlefield, "battlefield");
        Scribe_References.Look(ref faction, "faction");
        Scribe_References.Look(ref home, "home");
        Scribe_Collections.Look(ref enemies, "enemies", true, LookMode.Reference);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            enemies ??= new List<Pawn>();
            enemies.RemoveAll(p => p == null);
        }
    }

    /// <summary>Returns true once the battle is over.</summary>
    public bool Check()
    {
        Map map = battlefield != null && battlefield.HasMap ? battlefield.Map : null;
        if (map == null)
        {
            return true;
        }
        List<Pawn> standing = enemies.Where(p => p.Spawned && p.Map == map && !p.Dead && !p.Downed).ToList();
        if (standing.Count == 0)
        {
            return true;
        }
        if (map.mapPawns.AllPawnsSpawned.Any(p => p.Faction == Faction.OfPlayer && p.RaceProps.Humanlike && !p.Downed))
        {
            return false;
        }
        MarchOnHamlet(map, standing);
        return true;
    }

    private void MarchOnHamlet(Map map, List<Pawn> standing)
    {
        // With the enemy gone from the map the game would otherwise call this a victory for the player.
        if (battlefield is CaravansBattlefield)
        {
            Traverse.Create(battlefield).Field("wonBattle").SetValue(true);
        }
        foreach (Pawn pawn in standing)
        {
            pawn.DeSpawn();
            CivUtility.World.ForgetAway(pawn);
        }
        WorldObject target = hamlet != null && hamlet.Spawned ? hamlet : home;
        Band band = Band.Depart(BandMission.War, standing, home, map.Tile, faction, target, 0f);
        foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.Where(p => p.Faction == Faction.OfPlayer).ToList())
        {
            if (pawn.RaceProps.Humanlike)
            {
                pawn.DeSpawn();
                pawn.guest?.SetGuestStatus(faction, GuestStatus.Prisoner);
                band.captives.Add(pawn);
            }
            else if (pawn.RaceProps.Animal)
            {
                foreach (Thing thing in pawn.inventory.innerContainer.ToList())
                {
                    band.cargo.Add(thing.def, thing.stackCount);
                }
                pawn.inventory.DestroyAll();
                pawn.DeSpawn();
                pawn.SetFaction(faction);
                band.livestock.Add(pawn);
            }
        }
        Find.LetterStack.ReceiveLetter("RimCiv.Letter.BattleLost".Translate(hamlet?.Label ?? "?"),
            "RimCiv.Letter.BattleLostDesc".Translate(faction.NameColored, standing.Count, hamlet?.Label ?? "?", band.captives.Count, band.livestock.Count),
            LetterDefOf.NegativeEvent, band);
    }
}
