# RimCiv

*A living world for RimWorld 1.6, made of real people.*

[Português](README.pt-BR.md)

Every settlement on the world map is a community of real, individual pawns. They farm the land under their feet,
hunt, mine, marry, have children, grow old and die. Factions found new towns by sending people who walk there,
feed a capital, arm their fighters from their own workshops, sign treaties, go to war, and trade along roads you
can see.

There is one rule behind all of it:

> **Every person in the world is a real pawn. People only appear by being born, or as the founding generation of
> a world that existed before the mod ran. Leaving a place means no longer being there.**

Mods like Rim War grow settlements from points and money. RimCiv doesn't: a town of 7 people is 7 pawns you could
meet, fight, ransom or recruit, and it only grows if its land can feed more.

## Community beta

The early game gives settlements time to build their economies. Diplomacy and territorial disputes become more visible in the middle and later years, when factions can afford to send people away. As a solo developer I would love to hear when a neighbor first became a serious rival. If your early game felt too quiet or a capital fell too easily, please share the year, what happened and your mod list.

Extract the ZIP into the RimWorld `Mods` folder. Check for `Mods/RimCiv/About/About.xml`. Enable Harmony before RimCiv and keep one active copy of the mod. To try an existing campaign, load a copy of your save. Removing the mod mid-campaign is unsupported.

Open the Census and pick a nearby faction capital. Check back after winter to see how its population, supplies and routes changed. This build targets RimWorld 1.6. In-game testing of the recent changes is ongoing.

## What it does

### Communities

- **Real residents.** Each AI settlement holds its people as real pawns outside the world pawn list, advanced once
  a day, so they cost almost nothing per tick.
- **The land decides.** Each tile is read with the game's own defs: soil, the best crop, growing season, wildlife,
  foraging, fishing (with Odyssey), stone and ore. Modded plants, biomes and ores are picked up automatically.
  Deposits run out.
- **A day's work.** Workers spend real work ticks on harvest, food, sowing, herding, walls, building, gathering and
  the workshop. Fields take time to grow and frost kills them.
- **Demography.** Couples, births to real parents (surname, xenotype and ideology inherited), deaths by age,
  hunger and wounds. The world limit grows with the number of settlements.
- **Hamlets.** Found your own hamlet from a caravan. Manage its focus, shipping, walls and garrison, keep it fed,
  and defend it when a warband marches on it.

### Factions

- **Regional cities.** Where a faction's towns lie beyond its capital's reach, the best-placed town becomes a
  regional city: it gathers the region's tribute and people, builds up, makes industrial goods for its towns,
  researches, and sends its surplus on to the capital. Where far towns have no town fit to lead them, the faction
  founds a settlement on good land among them to grow into their regional city. Reaches grow with the size of the planet.
- **Capitals.** Each AI faction has one. Towns within 40 tiles send it tribute (food, raw materials, cloth and
  components) with real porters, and send it their spare young people. It grows past what its own land feeds,
  reaches higher development, and starts with a palisade. Losing it hurts.
- **Workshops by era and rank.** Any village can make bows, clubs, spears and simple clothes. Firearms, armour,
  flak and components need a capital and the faction's era, and cost their real recipes (a flak vest takes cloth,
  steel and a component). Spacer equipment requires an advanced capital.
- **Research.** Capitals research the same tree you do, at a colonist's pace: their best minds work at the bench
  full time, and the next era costs what its projects cost, modded ones included. Industrial research needs a
  capital of level 3, spacer research level 5. A big, well-run faction climbs faster than a scattered one, and
  nothing waits for you.
- **Spacer era for everyone** (option, on by default). Every faction, even a tribe, keeps learning as you do and
  can reach the Spacer era, making charge weapons, power armour and imperial gear in its capital from plasteel
  and advanced components.
- **Armed people.** Settlements hand out stored weapons and armour to whoever can fight, and replace weapons far
  behind what their workshop can make. Gear shows up on defenders when you attack.
- **Faction caravan.** Each capital runs a standing caravan that tours its towns and allies, delivers weapons,
  armour and medicine, collects surplus for the capital, and trades with friends. Its crew is armed first.
- **Animals.** Herds are real animals tamed from the tile's wildlife and bred at the game's pace. They cost
  labour, graze in summer, eat stores in winter, carry the caravan's load, and end up as meat and leather.
- **Food and trade.** Farmers plan for winter: they sow enough to eat through the growing season and fill their
  stores for the lean months, and rich farmland grows extra. Towns with food to spare send traders to friendly places
  short of it, and come back with leather, ore or whatever those places make.
- **Town roles.** Each month a faction gives its towns roles by what it lacks and what each town's land is best
  at: granaries farm far beyond their needs, pastures raise herds for meat and leather, mines and lumber camps work
  ore and timber and are fed by the granaries, paying in what they produce. A specialist that runs short of food
  feeds itself again until it recovers. Your hamlets can run supply routes to keep each other fed.
- **Expansion.** Factions choose where to settle by what they lack (food, ore, land, a frontier) and send settlers
  who walk there and only stay if they can live until the first harvest.
- **Roads.** Roads grow out of real traffic. Towns send small crews of real people to build their busiest routes a
  stretch at a time, after food, defence and new settlements are taken care of: paths first, then dirt roads, then
  stone where traffic is heavy. They are the game's own roads, so caravans, armies and road mods use them. You can
  also order one of your hamlets to build a road to your colony, another hamlet or a friendly settlement, with no
  other mod needed: its residents go out in crews until it is done.
- **Temperament.** Raiders, imperials, tribes, feudal kingdoms and civil outlanders weigh expansion, war, roads and
  trade differently, and each faction varies a little from its kind, so no two worlds grow alike.
- **Homelands** (new worlds). Most of a faction's settlements start 8 to 20 tiles from each other, with a few
  distant outposts, so factions hold regions with borders instead of being scattered. The Empire keeps its outposts
  spread across the planet, as in the base game.

### War

- **Warbands are real.** A faction attacks with fighters from the settlement and its neighbours, who muster,
  march across the map and fight. Casualties are deaths of the pawns involved.
- **Raids come from somewhere.** A storyteller raid becomes a real warband from the nearest hostile settlement.
  Optionally, the storyteller stops sending human raids entirely and only the simulated world attacks you, while
  other threats ease off when you are already at war.
- **Attacking a settlement** means fighting the people who live there, in waves: at most 40 fight at once
  (attackers included) and the rest come out as the line thins. Its real stores are on the map.
- **Captives.** Colonists taken in a lost battle are held in a real settlement. Pay a ransom or break them out.

### Diplomacy

- **Treaties**: non-aggression (only to end a war: at peace it would do nothing), border recognition, trade agreement (with delivery contracts), migration accord
  (ask for immigrants) and defensive alliance.
- **No comms console needed.** Negotiate by caravan, with visitors, or by sending an envoy to a hostile base.
  Pay in silver or stackable goods.
- **Urgency.** Factions fighting several wars, losing people or settlements, come to the table sooner, accept
  worse terms, and may offer peace or an alliance themselves, even paying for it.

### Interface

- **Census** tab (bottom bar): every faction, its population, settlements, food, wealth, era and capital, the
  treaties in force, and a chronicle of what happened in the world.
- **Army** tab: who is marching on your hamlets, and the people, soldiers, food and medicine of each hamlet and
  caravan.
- A gold crown marks each capital on the world map.
- Inspect any settlement to see its people, capacity, stores, output, development and garrison.

## Requirements

- **RimWorld 1.6.**
- **[Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)**, loaded before RimCiv.
- **DLCs are optional** in the code: Biotech adds children (without it, newborns arrive as teenagers), and
  Odyssey adds fishing. RimCiv has only been tested with all five DLCs active.

## Compatibility

- **Incompatible:** Rim War and Economics & Demography. Both manage settlement populations their own way.
- **Overlaps, not tested together:** RimPacts (its own treaties and raid patches).
- **Tested together without errors:** Faction Territories and Vassalage, and Vanilla Outposts, in a 63-mod list.
- **Existing saves:** RimCiv can be added to a game in progress. Existing settlements get their founding
  generation and the largest one becomes the capital. Removing it from a save is not supported.

### What it changes in the game

RimCiv adds a component to every vanilla `Settlement`, so AI bases stay normal settlements for trade, quests and
other mods. Harmony patches:

| Patched method | Why |
|---|---|
| `PawnGroupMakerUtility.GeneratePawns` | Settlement defenders are its real residents, in waves |
| `SettlementDefeatUtility.CheckDefeated` | A settlement isn't taken while defenders remain inside |
| `IncidentWorker_RaidEnemy.TryExecuteWorker` | Human raids become real warbands, or don't happen in world-only mode |
| `IncidentWorker.TryExecute` | Fewer storyteller threats while you are already at war |
| `SettlementProximityGoodwillUtility.AppendProximityGoodwillOffsets` | Border recognition |
| `FactionDialogMaker.FactionDialogFor` | Adds the Diplomacy branch to the comms console |
| `Settlement.GetFloatMenuOptions` | "Send envoy" and "Negotiate" for caravans |
| `Caravan.GetGizmos` | "Found hamlet" and "Diplomacy" buttons |
| `TileFinder.RandomSettlementTileFor` | Homelands, during world creation only |

It also adds two bottom-bar buttons, a world object for bands on the map, and the hamlet world object.

## Settings

| Setting | Default |
|---|---|
| How full a new world starts: Sparse, Settled or Crowded | Sparse |
| Factions settle in homelands (new worlds) | On |
| Every faction can advance to the Spacer era | On |
| AI research speed | 100% |
| Factions build roads | On |
| Record world statistics (daily CSV for balancing) | Off |
| Land capacity, work efficiency, birth rate, expansion rate, war intensity | 100% |
| World population limit per settlement | 12 |
| Real settlement defenders, real raids | On |
| Human raids come only from the simulated world | Off |
| Days between world attacks (in that mode), war relief | 15 days, 50% |

## Performance

Measured with 63 mods, about 100 settlements and 650 residents: RimCiv costs about 0.04 ms per tick. Each
resident adds about 21 KB to the save. The world limit keeps saves from growing without bound.

## Known limitations

- Trade caravans and visitors sent by the storyteller are still generated by the game. They are kept because some
  items only come from them.
- Bands on the world map don't intercept your caravans, and you can't intercept them.
- Fights you don't watch have no wounds: people die or walk away unhurt.
- Residents' needs and mood are frozen while off-map; age advances.
- Walls count in simulated battles, but don't appear on the map of a settlement you attack.
- Your hamlets don't run workshops or keep herds; only AI settlements do.

## Credits

Developed by **Leaf Dev**.

If you enjoy RimCiv and want to support its development:
[Buy Me a Coffee](https://buymeacoffee.com/leafdev).

Inspired by Rim War and Economics & Demography, with the opposite rule about where people come from.
