# Mashed!: script layout

| Folder | Assembly | Role | May reference |
|---|---|---|---|
| `Core/` | `PatatesJoe.Core` (no UnityEngine) | Rules. Entry point: `MatchStateMachine` | nothing |
| `Events/` | same assembly, via asmref | `GameEvent` types and `EventStream` | nothing |
| `Data/` | `PatatesJoe.Data` | Card ScriptableObjects, `ToDefinition()` | Core |
| `UI/` | `PatatesJoe.UI` | `MatchController` (rules to scene), HUD, hand, drag and drop | Core, Data, Arena, Audio |
| `UI/Almanac/` | same assembly | Almanac, its page, related cards and synergy tags | same |
| `UI/Menu/` | same assembly | Main menu, deck builder, pause menu, `GameFlow` (scene changes) | same |
| `UI/Shop/`, `UI/Hatch/` | same assembly | Shop screen; UI and flow of the pot scene | same |
| `UI/Slots/`, `UI/Hub/` | same assembly | The three saves; home of a run with deck, shop, field, map and modes | same |
| `UI/Farm/`, `UI/Narrative/` | same assembly | The field in first person; dialogue box, name entry, quests, lines during a match | same |
| `UI/Sandbox/` | same assembly | Developer's match with both sides played by hand | same |
| `Data/Slots/`, `Data/Localization/` | `PatatesJoe.Data` | `SaveSlots`, `RunInfo`; `Loc` and the text tables | Core |
| `Audio/` | `PatatesJoe.Audio` | `MusicManager`, `MusicLibrary`, `HatchSounds`, `GameVolume` (player's settings) | Core |
| `Pub/` | `PatatesJoe.Pub` | Guests, fire, `PubAmbienceController`. Knows nothing of the match | Audio |
| `Arena/` | `PatatesJoe.Arena` | 3D board, Joe rig and skins, highlights, projectiles, VFX, `AudioManager`. `ArenaView.Play(event)` | Core, Data |
| `Editor/` | `PatatesJoe.Editor` | "Mashed!" menu: sample cards, scenes, asset wiring | all |

`WiringTests` opens every scene and UI prefab and names missing scripts and references: run it after every merge of scenes.

Tests: `Assets/Tests/Core` (EditMode) and `Assets/Tests/PlayMode`, in Window > General > Test Runner.

## Flow

command -> `MatchStateMachine` -> `CombatResolver` / `TurnSystem` -> `ActionQueue` -> `EventStream` -> UI / Arena

- UI never changes state. It sends commands and reads `CommandResult`.
- `GetView(side)` and `Events.Subscribe(side, ...)` hide the opponent's hand.
- A command resolves instantly. UI queues the events and animates them in order.

## Turn start order

1. End of the protection of units that were new
2. Refresh attacks
3. Graveyard: revive roll, then wait counter
4. Spell cooldowns
5. Synergies: shield and heal
6. Astronaut shields: every astronaut adds its amount to its whole team, without a maximum
7. Burn
8. Poison
9. Full moon count
10. Refill hand

The bottle picks who begins (`BottleSpin`, only the show; the draw comes from the match seed). Bot against bot the first player
wins 63 percent of the matches at 1000 player HP, 60 at 2500 and 56 at 5000.

## Units that are new on the board

A unit that was played or came back from the graveyard is spared `EconomyConfig.deployProtection` (0.5) of every damage until its
player's next turn starts. `DamageShare` is the one place that counts it, for rules, previews and bot. A mind-controlled unit
does not get it, and the board wipe ignores it.

## Passives that change numbers

- A unit's **base** attack and HP are printed value x upgrade x `ReviveMultiplier` per revival in a row x aura, rounded down.
  Spells and synergies add to that. `UnitView.BaseAttack` / `BaseMaxHp` are what a card face compares with.
- **World state** (`WorldStateSystem`): one `ActiveWorldState` per source with a list of `AuraModifier`. The strongest multiplier
  that reaches a unit counts, they are never multiplied. It ends when its source leaves the board or changes sides. A counter
  card enqueues `DispelWorldStateAction`; no card does yet.
- **Dodge** works against hits of units and spells, not against burn, poison and the board wipe.
- **Splash** of Canlı Bomba is a share of its base attack, for both neighbours of the target. Its death blast is separate.
- **Lifesteal** (Vampir) is a share of every hit it lands, rounded up, the part a shield took and hits on the player included.
  It may go past the maximum and stays there. **The board wipe** (Fritöz) costs a share of the owner's current player HP,
  rounded down, so it never kills its owner.
- `MatchStateMachine.ReplaceDefinition` swaps the definition of a unit in a running match. Only the sandbox uses it.
- `Mashed! > 15` runs `PassiveUpdate`: it writes rarity and passive type of `ninja` and `kurt_adam`, and only those.

## Shield, poison, synergies

- **Shield** is a second pool next to HP (`UnitCard.Shield`). Every kind of damage takes it first, what is left goes to
  HP. The spell and the astronaut add to it without a maximum; a synergy only tops it up to its amount each turn. A group with
  `Shields At Once` (Fütüristik) also does so in the moment its tier is reached. Healing never touches
  it. The board wipe ignores it.
- **Poison** (`SpellEffect.PoisonArea`) is dropped on a slot, not thrown: no interception. The target and its neighbours
  take the same `amount` at once and then `poisonDamage` at their owner's next `poisonTurns` turn starts. Poisoning again
  refreshes, it does not add up.
- **Synergies**: one `SynergyGroupSO` per group in `Assets/Cards/Synergies`. `SynergySystem` counts the *different* cards
  of a group on one side of the board; the highest tier reached counts, not the sum. Each tier has a list of effects
  (type, amount, members or all allies). A tier without its own description gets one from `TurkishText`.
- A unit lists its groups in `synergyGroups`. Menu "Mashed! > 8" creates missing groups and links cards whose list is
  empty; it never changes an existing group or list.
- Percent attack: all percentages are added, taken from the printed attack, rounded down. Losing a max HP bonus cuts HP
  to the new maximum and never kills; that HP is not given again when the bonus comes back.

## Playback

`MatchController` stores each event with the `MatchView` of that moment, then plays the pairs one by
one: the HUD draws the view, the arena animates the event. A null event marks the end of a command.
To add an effect, handle its event in `ArenaView.Play`.

Slot index 0 is leftmost on screen for both players, in the rules, the UI rows and the arena.

## Menu, decks and scenes

- Scenes: `MainMenu` (first in the build list), `Farm`, `Hatch` (pots), `Hub`, `Campaign`, `Match` and `Sandbox`. Only
  `GameFlow` loads them. New run: slot screen, field, pots, hub. A run in use: slot screen, hub.
- `DeckRules` (Core) holds the limits: 8-20 units, 0-6 spells. The deck builder, `DeckStorage` and `MatchController` all
  ask it, so an invalid deck can neither be saved nor played.
- The player's deck is `deck.json` in the folder of the loaded slot. Without one, or when it holds a card the player does
  not own, `DeckData.Ready` makes one of everything they own. Deck assets are never written by the game.
- `Assets/Cards/_Koleksiyon.asset` lists every card for the deck builder. It keeps itself up to date.
- Starting `Match` directly in the editor plays the deck set on `Match Controller`.

## Saves and runs

- `SaveSlots` holds three runs, each in `saves/slot1` to `slot3` under `Application.persistentDataPath`: `collection.json`,
  `deck.json` and `run.json` (`RunInfo`: name, story, dates). `SaveFile.PathOf` leads into the folder of the active slot, so
  whoever saves through it cannot reach another run. Append fields to `RunInfo`, never rename them.
- `GameFlow` keeps deck, progress and chapter per run; another slot starts with none of it (`SaveSlots.Session`).
- The single save from before the slots is copied into slot 1 at the first start. The old files stay where they were.
- Clearing a slot renames its folder to `slot1.onceki` (then `onceki2`...); nothing is deleted. A slot that cannot be read is
  neither loaded nor written over.
- Without a slot, e.g. when `Hub` is started from the editor, everything goes by the old single save.
- Percent: 60 for chapters won, 40 for cards owned (`SaveSlots.PercentOf`).
- Online has no server: the deck of the run plays against a rival of this computer, and the screen says so.
- **Sandbox** (editor and development builds, `GameFlow.SandboxAllowed`): decks, levels and progress live in `SandboxMatch`,
  in memory only. While `GameFlow.Sandbox` is set no save is read or written and nothing is paid.

## Field, dialogue and match lines

- `FarmController` runs the first meeting: `DialogueScript` assets in `Assets/Cards/Diyalog`, then `NameEntry` between two
  scripts, so that no skipping leads past it, then `GameFlow.FinishIntro`, which gives Joe and opens the pots.
- `DialogueBox.Get().Play(script)` works in any scene. A line has a text key, a speaker and a signal for whoever plays it.
  Reading speed and voice are PlayerPrefs of the machine.
- A match raises `MatchNarrative.Cue`; `MatchDialogue` answers with the remarks in `Assets/Cards/Diyalog/Resources/MatchDialogue.asset`.
  `Hold`/`Release` let the match wait. Without a listener nothing waits, and nobody talks in the sandbox.
- A dialogue goes on with Space, Enter, right click, the lower gamepad button, or a left click on anything in the box that is not a
  button. Windows above the box keep their clicks.
- Joe's talks in the field are `visits` of `FarmController`, shuffled by `ShuffleBag` without a repeat in a row.
- `FarmWanderers` lets up to 12 of the player's own potatoes stroll once the intro is done. Where they may walk is in
  `farm_ground_map.asset`, written by "Mashed! > 26": run it again when things in the field move.
- The pencil in the hub changes `RunInfo.playerName`. `NameEntry.Open` is the story's way in, `Edit` the hub's, which can be cancelled.
- `PotatoCardData.IsStoryCard` (Joe): joins in the story, never in pots, shop, upgrades or a rival's deck.
- `BlenderSource/build_farm.py` builds the field and exports to `Assets/Art/Farm`. Delete `Assets/Scenes/Farm.unity` before
  "Mashed! > 17" to build the scene again.

## Texts

- New text for the player goes into `Assets/Resources/Localization/strings.csv` (`key,tr,en`) and is read with `Loc.T(key, ...)`
  or a `LocText` on the label. Older texts are still in `TurkishText` and in the scenes.
- "Mashed! > 18" checks keys, translations and `{0}`; `LocTests` repeats it.
- `ZeldaUi` (editor) makes the ornamented frame, the name plate and the key prompt. `BlenderSource/build_frames.py` draws them.

## Almanac, locked cards and right click

- Rarity coins (dark ring, light rim, colour) are put on by "Mashed! > 19". Run it after rebuilding `Card.prefab`, `CardPage.prefab`,
  `Hatch` or `Hub`.
- `CardPage` (prefab `Assets/Prefabs/UI/CardPage.prefab`) is one almanac page. `AlmanacController` shows it over the deck
  builder, `CardInspectPopup` as a drawer in the match. Passive and spell texts are written from the values the rules use
  (`TurkishText`); the italic line below is the card's own `description`.
- `Assets/Cards/_KilitKurallari.asset` (`UnlockRules`) lists the cards that are open from the start: two spells. Every other
  card is locked until a pot or the shop gives it. `Unlock Everything` opens all of them for testing.
- `UnlockState` only answers whether a card is owned. `PlayerProgress` is the only one that changes it, see below.
- Locked cards are silhouettes in the almanac and the deck builder and cannot be put into a deck. `DeckRules` does not know
  about locks. In a match a card that lies face up shows its full page, locked or not.
- Left button plays, right button inspects. The drawer never pauses the match, and `MatchHud.Render` keeps it up to date.
  Escape closes it before it opens the pause menu (`PauseMenu.Escape`).
- Menu "Mashed! > 11" adds almanac and drawer to the existing scenes and changes nothing else in them. "> 2" and "> 6"
  include them when they rebuild a scene.

## Collection, medals, pots and shop

- `PlayerProgress` (Data) is the player's collection: owned cards, medals, pots that wait. One per run, from
  `GameFlow.Progress(rules)`. It writes `collection.json` (`SaveData`) before a method returns, so an animation may be cut off
  at any time. Append fields to `SaveData`, never rename them. A file that cannot be read is kept as `collection.bozuk.json`.
- First run: `StarterDone` is false until 7 pots are broken, Joe is the eighth unit; the hub then leads to the pots only. It is also false while the
  player owns fewer units than a deck needs. While it is false, `PotsWaiting` is above zero.
- `PotRules.Roll` draws the rarity, then a card of it. The first pots hold only cards the player does not own. After that a
  unit comes again as an extra copy until it has all copies its remaining upgrades need. A rarity that has run out leaves its
  share to the others. `ChanceOf` is the same split for display.
- `ShopRules` holds price and `UnlockSource` per card; price 0 means the price of the rarity. `PotOnly` cards are never sold.
  Units stay on sale as copies, spells are sold once. Card assets know nothing of it.
- `EconomyConfig` holds upgrades, XP, account levels and the player's HP. `PlayerProgress.Upgrade` uses up the copies.
  XP starts at 0 again in every level. A new level gives a pot and medals; a pot that nothing is left for is paid back.
- `RewardMatch` pays every time it is called: `MatchController` does it once, when a match has been played to its end.
- `RivalDeckRules` builds the rival's deck anew in every `StartMatch` with `DeckDraw` (Core). `playerInfluence` 1 makes it as
  rare as the player's deck; at 0 a full collection wins almost every match. Both draws go through `WeightedPick` (Core).
- `HatchStage` (Arena) is the show: `NewPot`, `Tap`, `Reveal(card)`. `HatchController` (UI) asks `PlayerProgress` for the card
  after the last tap and tells the stage. Sounds hang on `HatchStage.Moment`.
- Menu "Mashed! > 12" adds all of it to the existing scenes and changes nothing else. "> 2" and "> 6" include it.
- "Ayarlar > Baştan Başla" opens the slot screen: a slot is cleared there and a new run begins in it.
- `CardCollectionUpdater` also completes `_Koleksiyon.asset` when play mode starts: do not empty it to start over. Play mode tests use a folder of their own (`SaveFile.TestFolder`).

## Music and volume

- Clips go into `Assets/Audio/Muzik.asset` (`menuMusic`, `matchMusic`, volumes, fade times). Empty slot = silence. Without
  `hatchMusic` and `shopMusic` the menu music goes on there.
- Sounds of pots, medals and shop: `Assets/Audio/SaksiSesleri.asset` (`HatchSounds`). Charge, shatter and reveal have a slot
  per rarity, taps rise in pitch as the pot cracks. All of them go through `AudioManager`.
- `MusicManager` survives scene changes, loops, and crossfades when the next scene asks for another track. It runs on
  unscaled time, so the pause menu does not stop it.
- `GameVolume` keeps the sliders and mute in PlayerPrefs.

## Unit effects

- One `UnitVfx` asset per unit in `Assets/Cards/UnitVfx`: attack style (melee, throw, beam, bolt), projectile, hit, death
  and passive effects, beam colours, shake and hit-stop. Linked from the card's `vfx` field.
- Card without `vfx`: `UnitVfxLibrary` picks the look of its passive, else `_varsayilan.asset`.
- `UnitVfxPlayer` plays them from `ArenaView.Play`, so they follow the event queue. It holds no rules.

## Hand-drawn potatoes

- `BlenderSource/build_potatoes.py` builds the 24 models (shared helpers in `potato_kit.py`) and exports FBX, textures
  and `materials.json` to `Assets/Art/Potatoes`. Run: `Blender -b --factory-startup -P BlenderSource/build_potatoes.py`
- Menu "Mashed! > 3. Çizim Modellerini Kartlara Bağla" creates the materials and prefabs and sets each card's look.
  Rebuilt FBX files update the prefabs by themselves. Existing materials and prefabs are never overwritten.
- Card drawings: `Assets/Art/Cards/{cardId}.png`. Unit models face +Z with their feet on the prefab's origin.
- All potatoes use `Mashed/Stylized` (see below). Shared settings: `Editor/ToonMaterials.cs`. The Blender
  models carry their ink line in the mesh, so the shader's own outline is on only for the placeholder units.

## Stylized shader and night

- `Assets/Art/Stylized/MashedStylized.shader`: painted light steps, normal and curvature detail, soft shadow, rim, ink line.
  `Editor/StylizedMaterials.cs` moves materials to it.
- `MashedNight.hlsl` holds the night as global shader values that only `ArenaNight` sets. A material turns moonlit only if its
  shader calls `ApplyArenaNight`. Ambient light, sun and pub materials never change; what the arena shares with the table has
  an `arena_*` copy. Glass and particles stay as bright as by day.

## Campaign map

- `BlenderSource/build_campaign.py` builds the map and exports to `Assets/Art/Campaign`; run it whole. Delete
  `Assets/Prefabs/Campaign/CampaignMap.prefab` before "Mashed! > 15" after that, or the old stops and paths stay.
- `CampaignMap` knows 20 stops and the points between them, nothing of the rules.

- The map lies on a table in the pub: no sun, a lamp travels with the camera, and `CampaignLights` burns only the candles near
  the picture and feeds their halos to the haze (`Mashed/MapHaze`). "Mashed! > 25" adds candlelight and bosses to an existing scene.
- Chapters with `boss` in `_Macera.asset` get a larger, red, crowned stop and a sign on the chapter panel. Colours and size:
  `CampaignStop.prefab`.

## Tutorial match

- A new run (`RunInfo.tutorial`) goes from its first pots straight into chapter 1 with the fixed decks of
  `Assets/Cards/Egitim/TutorialRules.asset`. Until chapter 1 is won it is played like this; runs from before the tutorial never see it.
- `TutorialCourse` works out the next lesson from the match alone, `TutorialGuide` shows it and never sends a command.

## Table, 3D cards and spells

- `BlenderSource/build_world.py` builds the table, arena, grass, card parts, spell models and unit projectiles and exports them to
  `Assets/Art/World`. Run: `Blender -b --factory-startup -P BlenderSource/build_world.py`
- Menu "Mashed! > 4. Dünya ve Efektleri Bağla" sets import settings and creates materials, effect prefabs and one
  `SpellVfx` asset per spell (`Assets/Cards/SpellVfx`). Things that exist are not overwritten.
- `TableCard` is a mesh with the hand's `CardView` printed on it, so `Assets/Prefabs/UI/Card.prefab` changes both.
- Scenery is exported facing the other way: place it with a 180 degree Y rotation. Spell models need none.

## Menu valley

- `BlenderSource/build_valley.py` builds the valley and exports to `Assets/Art/Valley`; run it whole. Menu "Mashed! > 10.
  Vadi Sahnesini Bağla" creates the materials and `Assets/Prefabs/Valley/Valley.prefab`. Haze and mountain light are
  painted in: `SUN` there must match `ValleyArt.Sun`.
- `BattleShowcase` (Arena) lets potatoes fight for show, with the same figures and effects as the match but without rules.
  Fighters and their places: `Fighters` in `MenuSceneBuilder.cs`, or the component in the scene. The left 40 percent of
  the picture belong to title and buttons.

## Screen UI

- `BlenderSource/build_logo.py` draws the logo, `build_font.py` the display font (capitals only), `build_ui_icons.py` the
  buttons, plates and the synergy and status icons, all into `Assets/Art/UI`. Colours: `UiFactory`.
- `SynergyPanel` lists the groups of a side, `SynergyTooltip` explains one. `UnitBadge` shows shield, poison and burn.

## Pub

- The pub is modelled in its own units (grown-up 10.5, table 5.4) and placed at scale 1.8 (`PubArt.Scale`), so that the
  guests' table tops are level with the game table at y -0.35. Lights do not follow the scale by themselves; `PubArt`
  multiplies them. Prefabs: `PubRoom`, `PubService`. Walking speed is in pub units.
- Match camera: (0, 15.4, -30.8), 27.5 degrees down, `designFov` 44. Change position and fov together.
- `BlenderSource/build_pub.py` builds the room, furniture, guests and pint and exports to `Assets/Art/Pub`. Run it whole:
  a run with part names writes a shorter `materials.json`. `LAYOUT` there must match `Editor/PubArt.cs`.
- `PubAmbienceController`: a server brings a pint at intervals and takes it away later. All times, the walking speed and
  the two sound slots are in the Inspector. It never touches the match, and turning the component off resets it.
- Everything in the pub is on layer 2 (Ignore Raycast) without colliders. Board picking is maths on the slot positions
  (`BoardInput`), so scenery can never catch the pointer; the menus are on overlay canvases above it.
- No scene fog: Unity Toon Shader objects turn completely into the fog colour. The haze behind the table is `PubHaze`.

## Match light, storm and oil

- The match scene has no sun. Everything under its "Atmosphere" object (key light, fire and candle light, `PubHaze`, the
  `ArenaTone` volume) can be tuned by hand and stays. Delete the object and run "Mashed! > 17" to have it built again.
- `ArenaStorm` runs while a wizard that came back to life is on the board: clouds, rain, lightning and a `CrystalRing` per
  wizard. It ends with the last of them, with a reset and with the end of the match.
- `OilFlood` answers `BoardWiped`: the oil crosses the wiped side, hides who is under it and dries. Clicks hurry it, like the
  moon's show: `ArenaView.Skip`.

## Pot scene

- `BlenderSource/build_pot.py` builds the pot, its shards, three crack stages, soil and stump and exports to `Assets/Art/Pot`;
  run it whole. Menu "Mashed! > 13" creates the materials, `Pot.prefab` and the effects in `Assets/Prefabs/Pot`; what exists
  there already is kept. "> 14" rebuilds the scene `Hatch`.
- `HatchStyle.asset` holds the show per rarity: charge, held breath, hit-stop, slow motion, shake, leap, light, effects.
- `HatchClock` bends `Time.timeScale` for hit-stops and always gives it back. The choreography runs on its `Delta`.
- The potato stands left of 55 percent of the picture (`HatchCamera.heroAt`, `HatchStage.potatoBox`); the rest is its page.

## Importing models by hand

| | Rule |
|---|---|
| Scale | 1 Blender unit = 1 Unity unit, scale factor 1. Arena 14.4 x 16.5, table in the same units |
| Pivot | Arena: centre, top of the soil at y 0. Table: top of the boards at y -0.35 (just under the arena). Furniture and guests: floor, centre. Pint: bottom centre |
| Facing | Scenery exports facing -Z: rotate 180 degrees on Y. Potatoes, spells and projectiles face +Z |
| Layer | Scenery `Ignore Raycast`, colliders off |
| Materials | `materials.json` next to the models; "Mashed! > 4" (world), "> 5" (pub), "> 10" (valley) or "> 13" (pot) creates them. `lit` = URP Lit, `alpha` below 1 = glass, `unlit` with a texture = painted backdrop, otherwise toon |
| Shadows | URP asset shadow distance at least 75, or the pub loses its shadows ("Mashed! > 7") |

## Highlights

`Highlight` lists the states and `HighlightStyle` their colours. `TargetingPreview.Compute` works out every slot's state
from the board, the selection and the pointer; `BoardHighlighter` shows it. Splash comes from `PlayerView.SplashSlots`.

## Where to tune

| What | Where |
|---|---|
| player HP, bot speed | `Match Controller` in the scene |
| Share of the player HP that Fritöz costs, astronaut shield, vampire's share | the card > Passive |
| Shield of a synergy at once | `Shields At Once` in `Assets/Cards/Synergies/*.asset` |
| Texts | `Assets/Resources/Localization/strings.csv` |
| Dialogues, remarks in a match | `Assets/Cards/Diyalog`, `Assets/Cards/Diyalog/Resources/MatchDialogue.asset` |
| Sniper chance | Keskin Nişancı card > Passive > Intercept Chance |
| Flight time, trail, shake, hit-stop | `Assets/Cards/SpellVfx/*.asset` |
| Music, fades | `Assets/Audio/Muzik.asset` |
| Unit attack, death and passive looks | `Assets/Cards/UnitVfx/*.asset` |
| Pint visits | `PubAmbience` in the match scene |
| Synergy tiers and bonuses | `Assets/Cards/Synergies/*.asset` |
| Shield points, poison | `koruma_kalkani` and `zehir_sisesi` in `Assets/Cards/Spells` |
| Pace of the menu battle | `Battle Showcase` in the main menu scene |
| Upgrades, XP and its multiplier, levels, the player's HP, protection of new units | `Assets/Cards/_Ekonomi.asset` |
| Tutorial: both decks in draw order, who begins | `Assets/Cards/Egitim/TutorialRules.asset` |
| Campaign: chapters, rival decks, HP and upgrades | `Assets/Cards/_Macera.asset` |
| Revive multiplier, splash, dodge, moon | the card > Passive |
| Prices, exclusives, medals per match | `Assets/Cards/_Magaza.asset`. `ShopRulesTests` prints how long the collection takes |
| Pot odds, number of starter pots | `Assets/Cards/_Saksi.asset` |
| Length and size of the pot show, per rarity | `HatchStyle` asset in `Assets/Prefabs/Pot` |
| Rival decks: size, rarity, synergies, how closely they follow the player's deck (`playerInfluence`) | `Assets/Cards/_Rakip.asset` |
| Sounds | `attackClip`, `deathClip`, `passiveActivationClip` on units, `castClip`, `impactClip` on spells; defaults on `Audio Manager` |

## Card values are yours

- No menu writes to a field of a card that already has a value. Menu 1 creates only missing cards; menu 4 fills only an
  empty `vfx` and Joe's empty quote.
- New serialized fields get their C# default on old assets (`interceptChance` 0.4, clips empty = silent). Never rename a
  serialized field without `[FormerlySerializedAs("oldName")]`: Unity would drop the saved value.
- Menu 2 rebuilds the whole match scene, menu 6 the main menu scene. Menu 2 carries over `playerDeck`, `rivalRules`,
  `progression`, `playerHp`, `seed`, `slotPause` and `opponentThinkTime`; other manual scene edits are lost. Menus 11 and 12 add
  their parts to the scenes as they are.
- Values edited in the Inspector reach the disk with File > Save Project (Cmd+S also saves them).
