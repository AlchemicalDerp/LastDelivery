# Last Delivery — Claude Code build prompt

*Dec 16, 2026 · Justin*

> Copied from the original build prompt (PDF) per the first working rule. One change:
> the milestones section said `docs/PROGRESS.md` while the working rules said
> `Docs/PROGRESS.md`; git paths are case-sensitive, so both now read `Docs/PROGRESS.md`.
> Open questions about this document are tracked in [PROGRESS.md](PROGRESS.md), not edited in here.

## Role and goal

You are the lead developer on **Last Delivery** (working title), a third-person open-world crime game set in a fictional New York–like city in 1948, in a film-noir style. Your first job is a playable **vertical-slice demo**: one mission, “Collection Day,” in a small, accurately built part of lower Manhattan around Peck Slip and the Fulton Fish Market. It must prove out every core system: walking, shooting, driving, police response and mission scripting.

The player is Vincent “Enzo” Paulo Mangiaterra, a former driver for a Sicilian crime family. He was framed for a murder he didn’t commit and now hides with a small dockside gang. The tone is grounded and moody: rain, wet streets, neon and sodium light, brick and art deco.

Visual target: good-looking, not cutting-edge. Think the original GTA V or Mafia II, with atmosphere doing the heavy lifting. Treat Mafia II (1940s–50s Empire Bay) and L.A. Noire (1947 Los Angeles) as tone and handling references.

Read this whole document before writing code. Build in the milestone order at the end, and stop for review after each one.

## Engine and tech stack

Use **Unity 6** (the latest LTS release) with the **Universal Render Pipeline (URP)**. C# suits Claude Code well, Unity has mature tools for cameras, animation and large scenes, and the asset store can fill art gaps. Use URP, not HDRP: Unity has put HDRP into maintenance mode and is putting its new lighting features into URP.

| Area | Choice | Notes |
|---|---|---|
| Engine | Unity 6 LTS, URP | Forward+ rendering, Adaptive Probe Volumes for bounce light, decals, screen-space reflections, GPU Resident Drawer for dense city blocks |
| Gameplay code | C# | Logic in plain classes and ScriptableObjects; keep MonoBehaviours thin so systems can be tested |
| Physics | Built-in physics (PhysX) | Custom raycast-suspension vehicle controller rather than stock WheelColliders |
| Cameras | Cinemachine | On-foot, aiming and vehicle cameras |
| Input | Input System package | Keyboard and mouse plus gamepad |
| World streaming | Additive scenes, one per city chunk | Loaded and unloaded by distance; lower Manhattan is a few square km |
| Fog | Volumetric fog | If the URP version in use has no built-in volumetric fog, add it with a renderer feature or a vetted asset |
| Offline tools | Python 3 in `/Tools` plus C# editor scripts | Map data import, building generation, asset checks |
| 3D assets | Blender, driven by Python scripts you write | Asset store packs are fine where they’re period-correct |
| Version control | Git with Git LFS | Force Text serialization and visible meta files, so scenes and prefabs are readable |
| Testing | Unity Test Framework | Edit-mode and play-mode tests, run in batch mode from the command line |
| Target hardware | Mid-range Windows PC, 60 fps at 1080p | Keep a “low” preset that holds 30 fps on a laptop with integrated graphics |

Look targets: rain on wet asphalt with strong reflections, fog that catches street lamps and headlights, warm sodium and incandescent light against cool moonlight. Add an optional film-grain and slight black-and-white-leaning grade as a toggle, off by default.

## Working rules

- **Keep design and progress notes in the repo.** Copy this document to `Docs/DESIGN.md`. Keep `Docs/PROGRESS.md` updated after every milestone: what works, what’s stubbed, known bugs.
- **Keep the project readable as text.** Use Force Text serialization and visible meta files. Build scenes and prefabs from editor scripts and data where you can, rather than hand-editing scene YAML. Anything that has to be done by hand in the editor (lighting bakes, animation rigging) goes on a “Human steps” list in `Docs/PROGRESS.md`.
- **Data over hard-coding.** Weapons, vehicles, police settings, prices and mission steps live in ScriptableObjects or JSON under `Assets/Data`, so they can be tuned without touching code.
- **Placeholders are fine; anachronisms are not.** Use greybox meshes and free or asset store placeholders until real art exists. Never put anything in the game that didn’t exist in New York in 1948 (see Setting).
- **No real brands.** Cars, guns, shops and newspapers get fictional names that feel period-correct. The police are the “City Police Department,” not NYPD.
- **Testable in isolation.** Each system gets its own test scene under `Assets/Tests`, plus edit-mode and play-mode tests that run in batch mode.
- **Ask before you guess on history.** If a period detail isn’t in this document and you’re unsure, leave a `TODO(history)` note instead of inventing it.
- **Commit per milestone** with a short summary. Don’t start the next milestone until the current one is reviewed.
- **Performance budget from day one.** Check the frame time in the demo district after every milestone, on both the normal and low presets.

## Setting, period accuracy and art direction

The game is set in 1948 in “the City,” which is never named but is built as lower Manhattan, with the waterfront and links out to Jersey City and Brooklyn. Period accuracy is a core feature: if it existed there in 1948, it can be in the game; if it didn’t, it can’t.

### What stood in 1948 (build these into the world)

- **Third Avenue El:** still running downtown, including the South Ferry spur along Pearl Street past Fulton Street (closed December 1950) and the City Hall spur. The Second, Sixth and Ninth Avenue els are already torn down.
- **West Side Elevated Highway:** its southern stretch from Chambers Street down to the Battery was finished between 1945 and 1948, so it’s brand new.
- **Brooklyn–Battery Tunnel:** an active construction site. It doesn’t open until May 1950.
- **To Brooklyn:** the Brooklyn, Manhattan and Williamsburg bridges.
- **To Jersey City:** no bridge. Cars use the Holland Tunnel (opened 1927). The Jersey City Ferry still runs from Cortlandt Street, and Hudson Tubes trains run underneath.
- **Shoreline:** the Hudson side is West Street lined with finger piers. Battery Park City doesn’t exist yet. Don’t use modern shorelines.

### Look of the city

- Brick tenements with fire escapes, cast-iron loft buildings, warehouses and pier sheds, 1920s–30s art deco towers, older stone office blocks downtown.
- Street furniture: cast-iron lamp posts, phone booths, fire alarm boxes, newsstands, painted wall ads, awnings, cobblestone and Belgian block on the side streets near the water.
- Night is the default mood. Pre-dawn at the fish market is the signature time of day.

### Period details that matter for gameplay

- Phones are landlines only: pay phones in booths and on bar walls, plus private phones in homes and businesses. No emergency number like 911 exists.
- Radios and jukeboxes are everywhere. Television is new and rare, mostly in a few bars.
- Cars are 1930s to 1948 designs (see Vehicles). No power steering, no disc brakes, no seatbelts.

**Never include:** cell phones, police helicopters, radar speed guns, modern guns (anything postwar like AK-47s or M16s), plastic signage, modern road markings, or any building finished after 1948.

## Map and world-building pipeline

Build the city at real-world scale (1 unit = 1 meter) from historical data, not by eye. The street grid, block shapes and building footprints should match lower Manhattan as it stood around 1948.

### Reference sources

| Source | Use it for |
|---|---|
| [1940s.nyc](https://1940s.nyc/) | A photo of nearly every building in the city, taken 1939–1941; facades, storefronts, signage, heights |
| [Bromley Land Book, Battery to 14th St. (1930)](https://digitalcollections.nypl.org/items/b45907a0-2173-0132-d964-58d385a7b928) | Building footprints, lot lines, construction material |
| [Bromley Land Book, Battery to 14th St. (1955)](https://digitalcollections.nypl.org/items/089cf120-4668-0132-e63d-58d385a7b928) | Cross-check: 1948 falls between the two editions |
| [NYC 1951 aerial layer](https://maps.nyc.gov/tiles/) | Shoreline, piers, roof shapes, street widths |

### Pipeline

1. **Street grid.** Start from OpenStreetMap centerlines for streets that existed in 1948. Correct them against the Bromley plates and the 1951 aerial, and delete anything built later.
2. **Footprints.** Tracing footprints from map images is a manual step the human does in QGIS. Your job is the tools around it: a GeoJSON schema, validation scripts and an importer.
3. **Building data.** Each footprint carries stories, building type (tenement, loft, warehouse, pier shed, office, deco tower), material, roof type and ground-floor use.
4. **Generation.** A Python tool turns the GeoJSON into Unity scenes, one per streaming chunk, through an editor script. It extrudes footprints, applies a modular facade kit by type, and places street props.
5. **Hero buildings.** Landmarks and mission locations are modeled by hand from the tax photos.

**Demo district bounds:** the Brooklyn Bridge to the north, Fulton Street to the south, Pearl Street to the west and the East River piers to the east. It must include South Street, Peck Slip, Front and Water streets, the Fulton Fish Market sheds, the Pearl Street El with its Fulton Street station, a few piers, and the Peck Slip crew’s warehouse on South Street.

**Full map (later):** lower Manhattan up to about 14th Street, both waterfronts, the three East River bridges into a slice of Brooklyn, and the Holland Tunnel and ferry into a slice of Jersey City.

## Story and characters

Enzo was framed for killing a Gargagliano capo, and the real killer now runs that capo’s crew. The game is about Enzo proving it before the family finds him.

**Backstory.** Enzo drove Sal Santangelo to a “secure location” that only the driver was supposed to know. Shooters were waiting. Sal died. Enzo escaped wounded, but on paper he’s the only one who could have led them there. Tommy Scuderi, Sal’s second, picked the location, arranged the hit and stepped into Sal’s place. The family won’t hear Enzo out, because the man he’d have to appeal to is Scuderi.

**Heritage matters.** The Gargagliano family is Sicilian. Enzo is mainland Italian. He was trusted with the car but never fully one of them, which is why the blame stuck so easily. The Peck Slip crew are mainland Italians too: the outsiders’ outfit.

| Character | Role | Notes |
|---|---|---|
| Vincent “Enzo” Paulo Mangiaterra | Player character | Former family driver and “delivery” man. Quiet, sharp, the best wheelman in the city |
| Don Ottavio Gargagliano | Head of the family | The man Enzo must ultimately reach with proof |
| Salvatore “Sal” Santangelo | Murdered capo | Enzo’s old boss; dead before the game starts |
| Tommaso “Tommy” Scuderi | Antagonist, the real killer | Sal’s former second, now in his seat. Name comes from *scudiero*, the squire who carried his lord’s shield |
| Frankie “Hooks” Coletti | Boss of the Peck Slip crew | Small-time and practical. Asks Enzo no questions as long as he earns |

**The Peck Slip crew.** A bare-bones gang running shakedowns, dock looting and hired muscle out of a warehouse on South Street near the fish market. The warehouse is the player’s hub: mission start, stash, and where you go in person to hire backup, since nobody can phone for it.

**Story rule.** The player learns early that Scuderi did it. The tension is whether Enzo can prove it before he’s found, not who did it.

## Core gameplay systems

The five systems below are what the demo must prove: on foot and combat, vehicles, tuning, money, and police with witnesses.

### On foot and combat

- Third-person over-the-shoulder camera, with a closer aim view.
- Snap-to-cover on walls, crates, cars and counters, with blind fire and peeking.
- Weapons hit hard and are few. Reloads are slow and deliberate. Health regenerates only partway; first aid kits restore the rest.
- Melee for shakedowns: shove, punch, grab and pin against a wall, and an intimidate action (draw a gun without firing).

| Weapon | Based on | Role |
|---|---|---|
| .38 snub-nose revolver | Period detective revolvers | Enzo’s starter; concealable |
| .38 service revolver | Standard police revolver | What patrolmen carry |
| .45 automatic | M1911-type pistol | Hard-hitting sidearm |
| Tommy gun | Thompson submachine gun | Rare, loud, the mob signature |
| Pump shotgun | Period pump-action shotguns | Close quarters |
| Sawed-off double barrel | Cut-down side-by-side shotgun | Concealable, two shots |
| Carbine | M1 carbine (war surplus) | Mid-range, semi-auto |
| War souvenir pistol | Luger or P38 brought home from Europe | Uncommon find |
| Melee | Blackjack, brass knuckles, bat, knife | Shakedowns, quiet takedowns |

### Vehicles

Cars should feel heavy and floaty, but stay fun to drive. Show the weight through body roll, sway, engine sound and weak brakes, not through sluggish controls.

| Spec | Target range | Gameplay effect |
|---|---|---|
| Weight | 1,400–2,000 kg | Momentum carries through corners |
| Power | 85–150 hp | Slow pickup; 0–60 mph in 15–22 s |
| Top speed | 75–95 mph | High speed feels dangerous |
| Brakes | Drum brakes | Fade after repeated hard stops; the main source of tension |
| Steering | Unassisted, slow ratio | Slow to turn at speed; light assist keeps it playable |
| Suspension | Soft | Heavy lean, nose dive under braking, bounce on cobbles |
| Tires | Narrow bias-ply | Low grip, much lower when wet |

Vehicle classes: sedan, coupe, taxi, panel delivery van, stake-bed truck, police radio car, fire engine, worn-out prewar jalopy, and the family’s long black limousine. All get fictional makes.

Damage: dents, broken glass, steam from the radiator, flat tires and a failing engine. Cars can be shot to a stop but rarely explode.

### Garages and tuning

This fits the period’s early hot-rod scene. Upgrades: engine hop-ups (cylinder heads, dual carburetors, exhaust), lowered and stiffer suspension, better brake linings and bigger drums, tires, paint, and plate swaps, which clear the car’s description from police reports.

### Money

Cash only. You earn from collections, jobs and fencing stolen goods. You spend on guns from back-room dealers, tuning, bribes and hiring crew. You can stash cash at the warehouse.

### Police and witnesses

There are no cell phones, so the police only know what someone reports or what an officer sees. Heat is tied to what’s been reported (place, description, car), not to an all-seeing wanted meter.

- **Patrolmen walk beats** with whistles and revolvers. To report a crime they must reach a **police call box**. Those are for officers only.
- **Radio cars** get dispatched to the last reported location. They’re spread thin, so response takes time.
- **Civilians** can flag down an officer, run to a phone booth or pay phone, run to the precinct station, or pull a public **fire alarm box**, which brings fire trucks and often a patrolman. Some will fight back instead.
- **The player can intervene:** stop a fleeing witness, block a phone booth, intimidate a shopkeeper, or reach the call box first.
- **Escalation:** a beat cop, then radio cars to the area, then several cars plus roadblocks at the bridges, tunnel and ferry, then detectives and emergency squads.
- **Losing heat:** break line of sight, leave the area, change cars or plates, lie low. Descriptions spread only as fast as reports travel.

**A crime reaches the police only if someone carries the report.** Every arrow is a link the player can cut.

```mermaid
flowchart LR
    crime[Crime happens] --> cop[Patrolman sees it]
    crime --> civ[Civilian sees it]
    civ -- flags one down --> cop
    cop --> callbox[Reaches a call box]
    civ --> booth[Uses a phone booth]
    civ --> precinct[Runs to precinct]
    civ --> alarm[Pulls a fire alarm]
    callbox --> dispatch[Station dispatches radio cars]
    booth --> dispatch
    precinct --> dispatch
    alarm --> fire[Fire trucks come, often a patrolman]
```

*How a crime gets reported: 4 routes to the police.*

Radio cars only go where a report sends them, so stopping the messenger stops the response.

## Demo mission: Collection Day

A routine pre-dawn shakedown at a South Street lunch counter turns into a firefight, then a car escape through the fish market. It’s about 10–15 minutes long and uses every core system once.

### Beats

1. **Warehouse, 4:30 a.m., rain.** Hooks Coletti tells Enzo the lunch counter owner is two weeks behind. Enzo takes the crew’s sedan or walks. This step teaches movement, entering a car and the hub.
2. **The approach.** A short drive or walk down South Street as the fish market opens: trucks unloading, crates, fish on ice, workers shouting. A beat patrolman walks nearby, so the player sees him before anything happens.
3. **The shakedown.** The owner stalls. The player uses intimidate, a shove or a drawn gun. The owner admits bigger men have been squeezing him too, and two of them are in the back booth.
4. **Recognition.** One of the men stares at Enzo, then says his name. Words are exchanged and a gun comes out.
5. **Firefight.** Close-quarters cover fight in the diner: counter, booths, the kitchen door. Two more men come in from a car outside. The fight spills onto the street.
6. **Police response.** The patrolman hears shots, blows his whistle and heads for the nearest call box. If the player reaches him first, or stays out of his sight, the report is delayed. Otherwise radio cars start arriving after a set delay.
7. **Escape.** Get to a car and lose the police through the market traffic, under the Pearl Street El and around Peck Slip. Bad brakes on wet cobbles are part of the challenge.
8. **Back at the warehouse.** Hooks is angry about the heat. One of the men got away, so now someone knows where Enzo is hiding. Cut to black.

**Fail states:** Enzo dies, Enzo is arrested, or the owner dies before he talks. Retry from the start of the current beat.

### Acceptance checklist

- [ ] Mission runs start to finish without debug tools
- [ ] Intimidation works with no shots fired
- [ ] Cover, blind fire and aiming feel solid against at least 4 enemies
- [ ] The patrolman’s whistle-and-call-box chain can be prevented or delayed by the player
- [ ] Radio cars arrive based on the report’s timing and location
- [ ] The escape car’s lean, brake fade and wet-cobble grip are clearly felt
- [ ] The district holds the frame-rate target in rain at night
- [ ] Dialogue appears as subtitles, with voice placeholders

## Full game: proof-gathering missions (future)

Do not build these yet. They’re here so the systems you build for the demo can support them later. The main story is Enzo assembling proof that Scuderi set up the hit, in five acts, between side work for the Peck Slip crew.

1. **The car.** Enzo’s bullet-riddled car was impounded or hidden after the setup. Recovering it turns up something Scuderi left behind, such as a note with the address in his handwriting.
2. **The shooters.** The gunmen were hired from outside the family. Their trail crosses the river by ferry or the Holland Tunnel into Jersey City.
3. **The money.** The shooters were paid through a fence at the fish market. Enzo has to steal his ledger.
4. **The witness.** Someone near the “secure location” saw Scuderi’s men arrive early, such as a night watchman, a cabbie or a waitress. Scuderi’s men are hunting them too, so it becomes a protection mission.
5. **The sit-down.** Enzo gets the proof to Don Ottavio while Scuderi throws everything at stopping him. This is the finale.

Side content that fits the world: collections and shakedowns, dock looting jobs timed to ship arrivals, truck hijackings, hired-muscle jobs, street races, and garage tuning.

## Milestones and definition of done

The demo is built in seven milestones, in order. Each one ends with a playable build, updated `Docs/PROGRESS.md`, a commit and a stop for review.

1. **Foundation.** Project setup, folder layout, input map, third-person camera, a test scene with rain, fog and wet reflections. Done when it holds the frame target on both presets.
2. **On foot and combat.** Movement, cover, aiming, the .38 revolver and the Tommy gun, melee, intimidate, enemy AI that uses cover. Done when a 4-enemy test room is fun to replay.
3. **Vehicle.** One sedan with the handling spec, getting in and out, damage, and a tuning hook. Done when a test track shows lean, brake fade and wet-grip loss.
4. **District.** Map import tools and the demo district built from data, with greybox facade kits, the fish market, the El, piers and the warehouse. Done when you can drive and walk the whole district with streaming on.
5. **City life and police.** Pedestrians, market workers, light traffic, the patrolman with call boxes, radio car dispatch, and the witness system. Done when a crime can be reported, and stopped from being reported, in every way listed above.
6. **Collection Day.** Mission scripting, dialogue and subtitles, fail and retry, the hub conversation. Done when every acceptance checklist item passes.
7. **Polish.** Audio (engines, guns, rain, the El, a period radio), a period-styled UI, the optional film grain, a save at the warehouse, and the low-spec preset. Done when the demo plays start to finish on the laptop preset.

**Definition of done for the demo:** a new player can launch it, finish Collection Day in one sitting, and come away convinced it’s 1948 lower Manhattan.
