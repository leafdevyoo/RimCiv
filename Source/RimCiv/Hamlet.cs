using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace RimCiv;

/// <summary>
/// A player settlement that runs itself. It has no map: its residents are the same real
/// pawns the player sent, and they keep ageing, working and dying out of sight.
/// </summary>
public class Hamlet : WorldObject, INameableWorldObject
{
    private string nameInt;
    private Material cachedMaterial;

    public string Name
    {
        get => nameInt;
        set => nameInt = value;
    }

    public override bool HasName => !nameInt.NullOrEmpty();

    public override string Label => nameInt ?? base.Label;

    public Community Community => GetComponent<Community>();

    public override Material Material
    {
        get
        {
            if (cachedMaterial == null)
            {
                cachedMaterial = MaterialPool.MatFrom(def.texture, ShaderDatabase.WorldOverlayTransparentLit, Faction?.Color ?? Color.white, 3550);
            }
            return cachedMaterial;
        }
    }

    public override Color ExpandingIconColor => Faction?.Color ?? Color.white;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref nameInt, "name");
    }

    /// <summary>Moves the chosen pawns from the caravan into a new hamlet on its tile.</summary>
    public static Hamlet Found(Caravan caravan, List<Pawn> settlers)
    {
        var hamlet = (Hamlet)WorldObjectMaker.MakeWorldObject(RimCivDefOf.RimCiv_Hamlet);
        hamlet.Tile = caravan.Tile;
        hamlet.SetFaction(Faction.OfPlayer);
        hamlet.nameInt = SettlementNameGenerator.GenerateSettlementName(hamlet);
        Find.WorldObjects.Add(hamlet);

        Community community = hamlet.Community;
        community.seeded = true;
        community.PrepareNewSettlement();
        community.food = TakeCaravanFood(caravan, settlers.Count * Community.AdultNutritionPerDay * 20f);

        LeaveCaravan(caravan, settlers);
        community.AddResidents(settlers);
        if (!caravan.PawnsListForReading.Any())
        {
            caravan.Destroy();
        }
        return hamlet;
    }

    private static void LeaveCaravan(Caravan caravan, List<Pawn> leaving)
    {
        List<Pawn> staying = caravan.PawnsListForReading.Except(leaving).ToList();
        foreach (Pawn pawn in leaving)
        {
            if (staying.Count > 0)
            {
                CaravanInventoryUtility.MoveAllInventoryToSomeoneElse(pawn, staying);
            }
            pawn.ownership?.UnclaimAll();
            caravan.RemovePawn(pawn);
            if (Find.WorldPawns.Contains(pawn))
            {
                Find.WorldPawns.RemovePawn(pawn);
            }
        }
    }

    /// <summary>Part of a caravan stays behind as soldiers.</summary>
    public void Station(Caravan caravan, List<Pawn> soldiers)
    {
        LeaveCaravan(caravan, soldiers);
        Community.Station(soldiers);
        if (!caravan.PawnsListForReading.Any())
        {
            caravan.Destroy();
        }
    }

    /// <summary>Everyone walks out with what they can carry. The rest is left to whoever comes.</summary>
    public void Evacuate()
    {
        Community community = Community;
        var people = community.residents.ToList();
        community.residents.Clear();
        Caravan caravan = CaravanMaker.MakeCaravan(people, Faction.OfPlayer, Tile, addToWorldPawnsIfNotAlready: true);
        community.PackFor(caravan);
        Destroy();
    }

    private static float TakeCaravanFood(Caravan caravan, float wanted)
    {
        float taken = 0f;
        foreach (Thing thing in CaravanInventoryUtility.AllInventoryItems(caravan).ToList())
        {
            if (taken >= wanted)
            {
                break;
            }
            if (!thing.def.IsNutritionGivingIngestible || !thing.def.ingestible.HumanEdible)
            {
                continue;
            }
            float each = thing.GetStatValue(StatDefOf.Nutrition);
            if (each <= 0f)
            {
                continue;
            }
            int count = Mathf.Min(thing.stackCount, Mathf.CeilToInt((wanted - taken) / each));
            taken += each * count;
            thing.SplitOff(count).Destroy();
        }
        return taken;
    }

    public override IEnumerable<Gizmo> GetGizmos()
    {
        foreach (Gizmo gizmo in base.GetGizmos())
        {
            yield return gizmo;
        }
        if (Faction == Faction.OfPlayer)
        {
            yield return new Command_Action
            {
                defaultLabel = "RimCiv.Hamlet.Manage".Translate(),
                defaultDesc = "RimCiv.Hamlet.ManageDesc".Translate(),
                icon = SettleUtility.SettleCommandTex,
                action = () => Find.WindowStack.Add(new Dialog_ManageHamlet(this))
            };
            yield return new Command_Action
            {
                defaultLabel = "RimCiv.Hamlet.Withdraw".Translate(),
                defaultDesc = "RimCiv.Hamlet.WithdrawDesc".Translate(),
                icon = SettleUtility.CreateCampCommandTex,
                action = () => Find.WindowStack.Add(new Dialog_PickPawns(
                    "RimCiv.Hamlet.Withdraw".Translate(), Community.residents.Where(p => p.ageTracker.AgeBiologicalYears >= 13).ToList(), 1, Withdraw))
            };
            yield return new Command_Action
            {
                defaultLabel = "RimCiv.Hamlet.Garrison".Translate(),
                defaultDesc = "RimCiv.Hamlet.GarrisonDesc".Translate(),
                icon = TexCommand.Attack,
                action = () => Find.WindowStack.Add(new Dialog_PickPawns(
                    "RimCiv.Hamlet.Garrison".Translate(), Community.Workers.Where(p => !p.WorkTagIsDisabled(WorkTags.Violent)).ToList(), 0, Community.SetGarrison, Community.Soldiers))
            };
            if (Community.SupplyRouteTarget == null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "RimCiv.Hamlet.SupplyRoute".Translate(),
                    defaultDesc = "RimCiv.Hamlet.SupplyRouteDesc".Translate(),
                    icon = SettleUtility.CreateCampCommandTex,
                    action = () => Find.WindowStack.Add(new FloatMenu(SupplyDestinations()))
                };
            }
            else
            {
                yield return new Command_Action
                {
                    defaultLabel = "RimCiv.Hamlet.SupplyRouteStop".Translate(Community.SupplyRouteTarget.Label),
                    defaultDesc = "RimCiv.Hamlet.SupplyRouteStopDesc".Translate(),
                    icon = SettleUtility.CreateCampCommandTex,
                    action = () => Community.SetSupplyRoute(null)
                };
            }
            if (Community.RoadOrderTarget == null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "RimCiv.Hamlet.Road".Translate(),
                    defaultDesc = "RimCiv.Hamlet.RoadDesc".Translate(),
                    icon = SettleUtility.SettleCommandTex,
                    action = () => Find.WindowStack.Add(new FloatMenu(RoadDestinations()))
                };
            }
            else
            {
                yield return new Command_Action
                {
                    defaultLabel = "RimCiv.Hamlet.RoadCancel".Translate(Community.RoadOrderTarget.Label),
                    defaultDesc = "RimCiv.Hamlet.RoadCancelDesc".Translate(),
                    icon = SettleUtility.SettleCommandTex,
                    action = Community.CancelRoadOrder
                };
            }
            yield return new Command_Action
            {
                defaultLabel = "RimCiv.Hamlet.Evacuate".Translate(),
                defaultDesc = "RimCiv.Hamlet.EvacuateDesc".Translate(),
                icon = SettleUtility.CreateCampCommandTex,
                action = () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("RimCiv.Hamlet.EvacuateConfirm".Translate(Label), Evacuate, destructive: true))
            };
        }
    }

    private const float RoadReach = 40f;
    private const int RoadDestinationsShown = 10;

    /// <summary>Your colonies, your other hamlets and friendly settlements within reach, nearest first.</summary>
    private List<FloatMenuOption> RoadDestinations()
    {
        var places = Find.WorldObjects.AllWorldObjects
            .Where(o => o != this && o.Spawned && o is MapParent && (o is Hamlet || o is Settlement)
                        && o.Faction != null && !o.Faction.HostileTo(Faction.OfPlayer)
                        && Find.WorldGrid.ApproxDistanceInTiles(Tile, o.Tile) <= RoadReach)
            .OrderBy(o => Find.WorldGrid.ApproxDistanceInTiles(Tile, o.Tile))
            .Take(RoadDestinationsShown)
            .ToList();
        if (places.Count == 0)
        {
            return new List<FloatMenuOption> { new FloatMenuOption("RimCiv.Hamlet.RoadNowhere".Translate(), null) };
        }
        return places.Select(place => new FloatMenuOption(
            "RimCiv.Hamlet.RoadTo".Translate(place.Label, Find.WorldGrid.TraversalDistanceBetween(Tile, place.Tile)),
            () => Find.WindowStack.Add(new FloatMenu(RoadKinds(place))))).ToList();
    }

    /// <summary>Your colonies and other hamlets within reach that this hamlet can keep fed.</summary>
    private List<FloatMenuOption> SupplyDestinations()
    {
        var places = Find.WorldObjects.AllWorldObjects
            .Where(o => o != this && o.Spawned && o.Faction == Faction.OfPlayer && (o is Hamlet || (o is MapParent { HasMap: true } home && home.Map.IsPlayerHome))
                        && Find.WorldGrid.ApproxDistanceInTiles(Tile, o.Tile) <= RoadReach)
            .OrderBy(o => Find.WorldGrid.ApproxDistanceInTiles(Tile, o.Tile))
            .Take(RoadDestinationsShown)
            .ToList();
        if (places.Count == 0)
        {
            return new List<FloatMenuOption> { new FloatMenuOption("RimCiv.Hamlet.SupplyRouteNowhere".Translate(), null) };
        }
        return places.Select(place => new FloatMenuOption(
            "RimCiv.Hamlet.RoadTo".Translate(place.Label, Find.WorldGrid.TraversalDistanceBetween(Tile, place.Tile)),
            () => Community.SetSupplyRoute(place))).ToList();
    }

    /// <summary>Path, dirt or stone road to one place, with what is still missing and how long it would take.</summary>
    private List<FloatMenuOption> RoadKinds(WorldObject place)
    {
        List<PlanetTile> path = RoadBuilding.Route(Tile, place.Tile);
        var options = new List<FloatMenuOption>();
        foreach (RoadDef def in new[] { RoadBuilding.DirtPath, RoadBuilding.DirtRoad, RoadBuilding.StoneRoad })
        {
            if (def == null)
            {
                continue;
            }
            if (path == null)
            {
                options.Add(new FloatMenuOption("RimCiv.Hamlet.RoadNoRoute".Translate(), null));
                break;
            }
            var (stretches, workerDays) = RoadBuilding.Remaining(path, def);
            string label = stretches == 0
                ? "RimCiv.Hamlet.RoadBuilt".Translate(def.LabelCap).ToString()
                : "RimCiv.Hamlet.RoadKind".Translate(def.LabelCap, stretches, (workerDays / 2f).ToString("0")).ToString();
            if (def == RoadBuilding.StoneRoad && stretches > 0)
            {
                label += " " + "RimCiv.Hamlet.RoadStone".Translate(stretches * 25);
            }
            options.Add(new FloatMenuOption(label, stretches == 0 ? null : () => Community.OrderRoad(place, def)));
        }
        return options;
    }

    public override IEnumerable<Gizmo> GetCaravanGizmos(Caravan caravan)
    {
        foreach (Gizmo gizmo in base.GetCaravanGizmos(caravan))
        {
            yield return gizmo;
        }
        if (caravan.Faction == Faction.OfPlayer)
        {
            yield return new Command_Action
            {
                defaultLabel = "RimCiv.Hamlet.Supply".Translate(),
                defaultDesc = "RimCiv.Hamlet.SupplyDesc".Translate(),
                icon = SettleUtility.CreateCampCommandTex,
                action = () => Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                {
                    new FloatMenuOption("RimCiv.Hamlet.SupplyFood".Translate(), () => Supply(caravan, t => false)),
                    new FloatMenuOption("RimCiv.Hamlet.SupplyMedicine".Translate(), () => Supply(caravan, t => t.def.IsMedicine)),
                    new FloatMenuOption("RimCiv.Hamlet.SupplyAll".Translate(), () => Supply(caravan, t => !t.def.IsApparel && !t.def.IsWeapon))
                }))
            };
            yield return new Command_Action
            {
                defaultLabel = "RimCiv.Hamlet.Station".Translate(),
                defaultDesc = "RimCiv.Hamlet.StationDesc".Translate(),
                icon = TexCommand.Attack,
                action = () => Find.WindowStack.Add(new Dialog_PickPawns(
                    "RimCiv.Hamlet.Station".Translate(), caravan.PawnsListForReading.Where(p => p.IsFreeColonist).ToList(), 1, soldiers => Station(caravan, soldiers)))
            };
        }
    }

    private void Supply(Caravan caravan, System.Func<Thing, bool> alsoSend)
    {
        var things = CaravanInventoryUtility.AllInventoryItems(caravan)
            .Where(t => t.def.IsNutritionGivingIngestible ? t.def.ingestible.HumanEdible : alsoSend(t))
            .ToList();
        Community.ReceiveSupplies(things);
        Messages.Message("RimCiv.Hamlet.Supplied".Translate(Label, Community.FoodDays.ToString("0")), this, MessageTypeDefOf.PositiveEvent);
    }

    public override IEnumerable<FloatMenuOption> GetTransportersFloatMenuOptions(IEnumerable<IThingHolder> pods, System.Action<PlanetTile, TransportersArrivalAction> launchAction)
    {
        foreach (FloatMenuOption option in base.GetTransportersFloatMenuOptions(pods, launchAction))
        {
            yield return option;
        }
        foreach (FloatMenuOption option in TransportersArrivalActionUtility.GetFloatMenuOptions(() => true, () => new TransportersArrivalAction_SupplyHamlet(this), "RimCiv.Hamlet.SupplyPods".Translate(Label), launchAction, Tile))
        {
            yield return option;
        }
    }

    private void Withdraw(List<Pawn> pawns)
    {
        foreach (Pawn pawn in pawns)
        {
            Community.residents.Remove(pawn);
        }
        CaravanMaker.MakeCaravan(pawns, Faction.OfPlayer, Tile, addToWorldPawnsIfNotAlready: true);
        if (Community.Population == 0)
        {
            Destroy();
        }
    }
}

/// <summary>Transport pods landing supplies on a hamlet.</summary>
public class TransportersArrivalAction_SupplyHamlet : TransportersArrivalAction
{
    private Hamlet hamlet;

    public TransportersArrivalAction_SupplyHamlet()
    {
    }

    public TransportersArrivalAction_SupplyHamlet(Hamlet hamlet)
    {
        this.hamlet = hamlet;
    }

    public override bool GeneratesMap => false;

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref hamlet, "hamlet");
    }

    public override FloatMenuAcceptanceReport StillValid(IEnumerable<IThingHolder> pods, PlanetTile destinationTile)
    {
        return hamlet != null && hamlet.Spawned && hamlet.Tile == destinationTile;
    }

    public override void Arrived(List<ActiveTransporterInfo> transporters, PlanetTile tile)
    {
        foreach (ActiveTransporterInfo transporter in transporters)
        {
            foreach (Pawn pawn in transporter.innerContainer.OfType<Pawn>().ToList())
            {
                transporter.innerContainer.Remove(pawn);
                hamlet.Community.AddResidents(new[] { pawn });
            }
            hamlet.Community.ReceiveSupplies(transporter.innerContainer.ToList());
        }
        Messages.Message("RimCiv.Hamlet.Supplied".Translate(hamlet.Label, hamlet.Community.FoodDays.ToString("0")), hamlet, MessageTypeDefOf.PositiveEvent);
    }
}

/// <summary>Picks which pawns take part in something, with a minimum count.</summary>
public class Dialog_PickPawns : Window
{
    private readonly string title;
    private readonly List<Pawn> candidates;
    private readonly HashSet<Pawn> chosen = new HashSet<Pawn>();
    private readonly int minimum;
    private readonly System.Action<List<Pawn>> onAccept;
    private Vector2 scroll;

    public override Vector2 InitialSize => new Vector2(460f, 520f);

    public Dialog_PickPawns(string title, List<Pawn> candidates, int minimum, System.Action<List<Pawn>> onAccept, IEnumerable<Pawn> alreadyChosen = null)
    {
        this.title = title;
        this.candidates = candidates;
        this.minimum = minimum;
        this.onAccept = onAccept;
        if (alreadyChosen != null)
        {
            chosen.AddRange(alreadyChosen);
        }
        doCloseX = true;
        forcePause = true;
        absorbInputAroundWindow = true;
    }

    public override void DoWindowContents(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, 0f, inRect.width, 34f), title);
        Text.Font = GameFont.Small;

        var listRect = new Rect(0f, 40f, inRect.width, inRect.height - 90f);
        var viewRect = new Rect(0f, 0f, listRect.width - 16f, candidates.Count * 30f);
        Widgets.BeginScrollView(listRect, ref scroll, viewRect);
        for (int i = 0; i < candidates.Count; i++)
        {
            Pawn pawn = candidates[i];
            bool selected = chosen.Contains(pawn);
            bool before = selected;
            Widgets.CheckboxLabeled(new Rect(0f, i * 30f, viewRect.width, 28f), pawn.NameFullColored + " (" + pawn.ageTracker.AgeBiologicalYears + ")", ref selected);
            if (selected != before)
            {
                if (selected)
                {
                    chosen.Add(pawn);
                }
                else
                {
                    chosen.Remove(pawn);
                }
            }
        }
        Widgets.EndScrollView();

        var button = new Rect(inRect.width - 160f, inRect.height - 40f, 160f, 38f);
        if (chosen.Count >= minimum && Widgets.ButtonText(button, "Confirm".Translate()))
        {
            onAccept(chosen.ToList());
            Close();
        }
    }
}
