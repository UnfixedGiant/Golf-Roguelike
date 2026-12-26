# Golf Roguelike: Build History

Every finished phase, moved here unchanged from [PLAN.md](PLAN.md). It has two parts:

- **[How it works now](#how-it-works-now):** short summaries of Phases 0-10, the [decisions already made](#decisions-already-made), and [where things live](#where-things-live) in the code.
- **[Build logs](#build-logs):** the full notes on Phases 3-14b and the finished parts of Phase 15, with test results, old values and design choices. **Some numbers are out of date:** later sections, the assets and the code win over earlier ones.

The logs of Phases 3-10 use some old phase numbers:

| There | Now |
|---|---|
| Phase 6 (polish) | Phase 18 |
| 7d Handicap | Phase 16 |
| 7e clubs | Phase 14 |
| 7e ball types | Phase 16 |
| 9c, 9d, 9e, 9f, 9g (the Glacier) | 15a, 15b, 15c, 15d, 15e |
| The Golf Cart boss and balance passes, under Phase 5 | Phase 6 |

**The Blood element was removed on 2026-12-22 (user's call).** Bloodthirst, Blood Spikes and Blood Trail below no longer exist, and Full House has no reward for now.

---

# How it works now

Short summaries of how things work now. Tuning values live in the assets and prefabs, not here. Phases 11-15 have no summary: their build logs are recent enough to read as they are.

## All finished phases

| Phase | What | State |
|---|---|---|
| 0 | Cleanup: player build fixes, folder tidy-up | Done |
| 1 | Movement feel and Cinemachine camera | Done |
| 2 | Generated holes, cup and flag, par/strokes/gold HUD | Done |
| 3 | Rooms that lock, enemy waves, room-clear gold | Done |
| 4 | Golf obstacles | Done |
| 5 | Run structure: 18 + 5 holes, favors, blessings, clubhouse, shop, new enemies | Done |
| 6 | Golf Cart boss and the first balance passes | Done |
| 7 | Progression and build depth: run stats, rewards, rarities, evolutions, upgrades, achievements | Done |
| 8 | Minimap, harder enemies, enemy bosses and the finale | Done |
| 9 | Course framework and the fuller Forest | Done |
| 10 | New Forest enemies | Done |
| **11** | **New blessings and the Void element** | **Built, needs a hand play-test** |
| **12** | **Evolution remakes** | **Built, needs a hand play-test** |
| **13** | **Relics** | **Built, needs a hand play-test** |
| **14** | **Clubs** | **Built, needs a hand play-test** |
| **14b** | **Relics, gold, elements, clubs and abilities within a run** | **Built, needs a hand play-test** |
| **11b** | **Seven blessings per element** | **Built, needs a hand play-test** |
| **15a** | **Glacier Links: tiles, surfaces and obstacles** | **Built, needs a hand play-test** |
| **15b** | **Glacier Links: enemies and frost** | **Built, needs a hand play-test** |
| **15c** | **Glacier Links: the Snowplow** | **Built, needs a hand play-test** |
| **15d, first part** | **Glacier Links: the Snow Baron and the Emperor** | **Built, needs a hand play-test** |
| **15f** | **Unlocks, shop tabs and relics** | **Built, needs a hand play-test** |
| **15g** | **Enemy groups, on both courses** | **Built, needs a hand play-test** |

## Phases 0-2: Foundations

- **Phase 0:** player build fixes and a tidier folder structure.
- **Phase 1:** movement feel, and Cinemachine in place of the old follow script.
- **Phase 2:** BSP-generated holes with a cup and flag, and the par, strokes and gold HUD.

## Phase 3: Locked rooms

- Gates close once the ball is a full tile inside, and reopen when the room is clear.
- Enemies spawn away from where the ball will come to rest.
- Clearing a room heals 10 HP, and sinking the ball heals 20.

## Phase 4: Golf obstacles

- Sand, water, rough, windmill, bumper, sprinkler, slope, runaway mower, trees and bushes.
- Surfaces share one `SurfaceZone` component. `ObstaclePlanner` places everything, keeps doorways clear and checks that the cup can be reached.
- Water costs a stroke and 10 HP, and the ball goes back to where the shot was taken.

## Phase 5: Run structure

- **Run loop:** holes 1-18, then a choice to stop or play 5 bonus holes for double gold (endless since 2026-12-26, see [Endless holes](#endless-holes-2026-12-26)). Every run ends on the results screen, then back in the clubhouse.
- **Favors:** pick 1 of 3 after each sunk hole. They're separate from level-ups, which give blessings.
- **Blessings:** ScriptableObjects in five elements: Fire, Winter, Lightning, Holy and Weapon. At most 5 per run, and one per family.
- **Rolling shots:** the ball can be hit again once it slows down, so you don't wait for it to stop.
- **Clubhouse:** the main menu, played with the ball. It has the pro shop (balls, hats, trails, clubs, upgrades) and four course bays.
- **Enemies added:** wind flag, laser flag, gopher and ball machine.
- **Esc menu** with settings.

## Phase 6: Golf Cart boss and first balance passes

- **Golf Cart** on hole 9, and a harder version on 18: laps and mines, then rams, then the caddie hops off and calls in tees. Its arena replaces the green.
- **Contact damage:** the ball only wins a touch if it overpowers the enemy (`PlayerDamage.Overpowers`).
- **Blessing damage** ignores enemy invincibility frames, so stacked blessings don't cancel each other out.
- **Timed blessings** only count down while an enemy is near.

## Phase 7: Progression and build depth

### 7a: Run stats and card control

- A golf scorecard, the final build and damage per blessing on the results screen, plus a clubhouse scoreboard with run history.
- **Reroll, Banish and Skip** on level-up and favor cards. Only new cards can be banished, and a banished card isn't replaced until a reroll.
- **Trick shots** pay gold: multi-kills, Bank Shot, Pinball, Trick Putt and Chip-in.

### 7b: Rewards inside a run

- Side rooms show their reward on a sign: gold, heal, a blessing or favor hand, a chest or the Caddie Shack.
- **Elites** have 2.5x HP and one trait (Shielded, Swift, Splitter, Volatile or Leech), and drop a chest.
- **Caddie Shack:** a mid-run shop after holes 6, 12 and 18, paid with run gold. It always stocks one relic (14b-2).
- **Caddie items:** Bump or Stop on Space, picked at a clubhouse stand, with a 5 s cooldown.

### 7c: Rarity and evolutions

- Cards roll Common 80%, Rare 15% or Epic 5%, and Luck moves the odds.
- A blessing card is always one level. Rare adds +25% damage to that blessing and Epic +50%.
- Each of the 31 blessings evolves on its own at level 5. Phase 12 remade 18 of these evolutions.

### 7d: Meta progression

- An upgrade board of 11 upgrades, with Refund All.
- 31 achievements, some of which unlock blessings, favors, upgrades and cosmetics, and a trophy case in the clubhouse.

## Phase 8: Minimap, harder enemies and bosses

### 8a: Minimap

- Top right, revealed as you explore, with the flag always marked. M opens and closes the full map (it was "hold Tab" until 2026-12-23).

### 8b: Harder enemies

- Enemy HP grows 7% per hole, on top of a global scale.
- Blessings need line of sight, waves arrive in groups, and ambushes start at hole 4.
- Enemies aim ahead of the ball, and later holes shorten their telegraphs.
- **Umbrella Caddie:** a support enemy that shelters others from blessings.
- Par comes from the number of rooms and enemies, with no cap. Side rooms add theirs when they lock (Phase 10).

### 8c: Enemy bosses

| Holes | Boss |
|---|---|
| 3, 6, 12, 15 | Tee Rex, Gopher Queen, The Windsock and The Lighthouse, each once per run (The Lighthouse from hole 6). On the Glacier: The Snow Baron, The Emperor, The Windsock and The Lighthouse (hole 3 is one of the first two) |
| 9, 18 | Golf Cart (the Snowplow on the Glacier) |
| 23 (24 since 2026-12-26) | Two enemy bosses at once. When one falls, the other enrages |

- Every boss has 3 phases, can't be frozen solid, and can't be slowed below 35% speed.
- The enemy bosses take reduced or no ball damage outside their openings.

## Phase 9: Courses

### 9a: Course framework

- Each course is a `CourseDefinition` asset: tiles, obstacle art, enemies, difficulty bands, boss holes and hole cards. Its difficulty multipliers go on top of the global scales.
- Finishing the Forest's hole 18 already saves the Glacier as unlocked. Bay 2 opens once the Glacier asset exists.

### 9b: Forest pass

- Ground decals, wall furniture, hole signs (boss holes too) and water banks.
- Six more obstacles: hollow log, rotten log, creek, beehive, bounce mushrooms and rabbit warren.
- **Hole cards** give each Forest hole a fixed name and set piece. The layout stays random.
- 2-5 pieces of cover in fight rooms.

## Phase 10: New Forest enemies

- **Angry Goose** (from hole 1): comes as a pair, honks and then charges. When one dies, the other gets angry.
- **Rake Knight** (from hole 4): balls bounce off his front (`FrontGuard`), so hit him from behind. Blessings ignore the guard.
- **Magpie** (from hole 4): grabs a ball that sits still and drops it somewhere worse.
- **Robo-Mower** (from hole 10): drives laps of the room with blades in front, and leaves short grass that the ball rolls faster on.
- **The Marshal** (from hole 10): never attacks, but adds a stroke every 15 s, up to 2 per room.
- Side rooms add to par when they lock, and par per enemy falls by band. Each level needs 17.5% more XP than the last.
- Trophy case pages, the market-stall pro shop, and the Goose Chase and Pace of Play achievements.
- **Check again:** par after the evolution remakes (Phase 12), and blessing pace now that relics have replaced the chest cards (Phase 13).

## Decisions already made

The rules that new work must follow are in [PLAN.md](PLAN.md#rules-for-new-work).

- **Rooms lock** until their enemies are cleared. Rake gates rise on the doorways.
- **Strokes matter.** Every hole has a par, and your score against par pays gold:

  | Result | Gold |
  |---|---|
  | Hole in one | 100 |
  | Eagle | 40 |
  | Birdie | 25 |
  | Par | 15 |
  | Bogey | 10 |
  | Worse | 5 |

  Holes after the 18th pay double.
- **No last hole:** after hole 18 the player can play on for as long as they like, and may stop after every third hole (details in PLAN-HISTORY.md, "Endless holes").
- **Gold** also comes from clearing rooms: 10 per room, plus side-room rewards (7b).
- **Camera:** Cinemachine 2.10.7 replaces the old follow script.
- **Damage feedback:** sprites never disappear when hit.
  - The ball pops white, then flashes soft red.
  - Enemies pop white, then flash red.
  - Flashes keep the dark outline, so sprites stay readable.
- **Ball combat** (2026-12-25):
  - A kill by the ball itself makes it ready to hit again at once, for one shot. Blessing kills don't.
  - A gold streak behind the ball means it's fast enough to bowl through enemies unhurt (7 u/s, 8 from hole 10). Boss rams and dashes still hurt.
  - Hit-stop and shake follow the hit: light for a tap, heavy for a full shot, heaviest for a kill.
  - The Forest's hole 3 boss has a third less HP (`health` 600, was 900), as most runs ended there. The Glacier's is unchanged.
- **Par 3 holes** (2026-12-25): Forest holes 5 (Rabbit Run) and 16 (Hive Grove), set by `Par3` on the hole card.
  - Every one has at least one shot from the tee that drops in one, usually off one wall. It is found when the hole is built, for the ball's bounce and roll at that moment. Obstacles, fights and the tee sign stay off its line.
  - The fights are in side rooms, so they are optional. No Magpie comes before the first stroke.
  - The Ace trophy unlocks the Ace ball in the shop (1000 gold).
- **No tees in rooms** (2026-12-22): waves are a mix of the other enemies, at most 2 of a kind (one pair of geese, one Umbrella Caddie). Tees only appear when the Golf Cart's caddie calls them in. The Glacier is the exception (your choice, 2026-12-24): its Frost Tee is one of the mix there. Waves are smaller to make up for the tougher mix, and `parPerEnemy` went from 1.2 to 1.5.

## Where things live

| Area | Files |
|---|---|
| Ball, aiming, abilities and clubs | `Assets/Scripts/Player/` (Ball, BallVisuals, AimPreview, BallAbilities, SpaceItems, SpaceBlock, Clubs, ClubUpgrades); widget in `UI/SpaceItemHud` |
| Blessings | `Assets/Scripts/Abilities/` (AbilityDefinition, EnemyStatus, EnemyShove, one folder per element); assets in `Assets/Resources/Blessings/` and `Assets/Resources/Legendaries/` |
| Hole generation | `Assets/Scripts/Generation/` (BspGenerator, CourseGenerator, CourseDefinition + Courses, LevelLayout, LevelSettings, HoleCards, ObstaclePlanner) |
| Hole loop and scoring | `Assets/Scripts/Hole/` (HoleManager, Cup, FlagPin, TrickShots); results screen in `UI/RunSummary`; choice screens (with Reroll / Banish / Skip) in `UI/ChoiceScreen` |
| Locked rooms | `Assets/Scripts/Rooms/` (RoomController, RakeGate) |
| Tee enemy | `Assets/Scripts/Tee/` (TeeMovement / TeeEnemy, TeeVisuals) |
| Bosses | `Assets/Scripts/Boss/` (BossBase, BossKind + BossCatalog, BossRoom (one or more bosses), DrivingBoss (what GolfCart and Snowplow share), GolfCart, Snowplow, SnowBaron, Emperor, CartMine, Caddie, TeeRex, GopherQueen, Windsock, Lighthouse, ArenaPillar, BossArt); arenas (and the finale's per-pair map) in `Generation/BossArenas`; boss bar in `UI/BossBar`; boss holes in `Assets/Resources/Courses/Forest.asset` (`bossHoles`); sprites in `Assets/Resources/BossArt.asset` |
| Wind flag, laser flag, gopher, ball machine, Umbrella Caddie, Angry Goose | `Assets/Scripts/Enemies/` (PlantedEnemy base, WindFlag, LaserFlag, BallMachine + RangeBall, Gopher, UmbrellaCaddie, AngryGoose, DriftFx); prefabs in `Assets/Prefabs/` |
| Camera | `Assets/Scripts/CameraSystem/` (CameraRig, CameraShake) |
| Game feel and run state | `Assets/Scripts/Core/` (GameFeel, SpriteFx, DamageFlash, RunState, EnemyDifficulty) |
| HUD | `Assets/Scripts/UI/` (CourseHud, Inventory, Minimap, ScreenFader, HealthBar, ExperienceBar); HUD sprites in `Assets/Resources/HudArt.asset` |
| Courses: tiles, obstacle art, enemies, bands, boss holes, hole cards, course multipliers | `Assets/Resources/Courses/` (Forest.asset, Glacier.asset); the Glacier's sprite bank is `Assets/Resources/GlacierArt.asset` |
| Global tuning (enemy and boss HP scale, per-hole growth), surfaces, hole and gate sprites | `Assets/Resources/CourseGenerator.prefab` |
| Clubhouse menu level | `Assets/Scripts/Clubhouse/` (Clubhouse, ShopDoor, WorldLabel, Scoreboard, TrophyCase); map in `Assets/Resources/Clubhouse.prefab` |
| Save, settings, session, achievements | `Assets/Scripts/Core/` (SaveData, GameSettings, GameSession, Achievements); Esc menu in `UI/PauseMenu` |
| Run rewards (7b) | `Assets/Scripts/Rewards/` (RoomRewards, RewardPickup, RewardSign, RunRewards, EliteEnemy, VolatileBlast, CaddieShackStock); art in `Assets/Art/UI/Rewards/` |
| Pro shop | `Assets/Scripts/Shop/` (ShopCatalog, ShopStock, ShopScreen, ShopSlot, BallCosmetics, MetaUpgrades, ShopArt); sprites in `Assets/Art/Shop/`, bank in `Assets/Resources/ShopArt.asset` |
| Art generator | `Tools/ArtGen/generate_art.py`, with one Aseprite file per sheet in `Tools/ArtGen/Source`; the rules for new sprites are in `ART-PLAN.md` |
| Full build logs of finished phases | `PLAN-HISTORY.md` |

---

# Build logs

## Phase 3: Locked rooms and encounters

- [x] Play-test room locking:
  - Gates close only once the ball is a full tile inside the room, and they hold a full-power shot.
  - Gates reopen when the room is clear, and gold and the banners appear.
  - Waves now spawn away from the ball's whole remaining roll (`Ball.PredictRestPosition`), not just where it is when the room locks.
- [x] Tune the tee enemy. The dash is now speed 12 for 0.15 s (1.8 tiles), after a 0.35 s wind-up.
- [x] The smaller mid-fight banners don't get in the way.
- [x] Tune encounters per difficulty band:
  - `parPerEnemy` is now 0.7. Play-testing measured about 0.7–0.9 shots per enemy.
  - New `maxRouteEncounters` setting: 2 fight rooms per route, 1 on bonus holes. Side rooms don't count toward it.
  - Simulated par now averages 5, 7, 12 and 15 for holes 1, 4, 10 and 16, and 15 on bonus holes. Uncapped, hole 16 averaged 26.
- [x] Fixes found while play-testing:
  - A kill no longer also hurts the ball: enemy contact damage is skipped while the ball is fast enough to deal damage.
  - Healing: +10 HP for clearing a room and +20 HP for sinking the ball. Both show in the banners.
  - Running out of HP shows KNOCKED OUT, then restarts the run by reloading the scene. This stands in until the Phase 5 results screen.
  - Tile sheets have a 1px extruded border, so tile seams don't bleed at odd window sizes.
  - The placeholder "Ice Nova Something" card is out of the level-up pool.
- [x] A minimap showing visited rooms and which way the flag is: built in Phase 8a.

## Phase 4: Golf obstacles (done; play-tested in the editor)

Every surface obstacle uses one shared **`SurfaceZone`** component, which changes drag or bounce while the ball is inside it. New obstacles should be cheap to add.

| Obstacle | Behaviour | Art |
|---|---|---|
| Sand bunker | Heavy drag. The next shot loses about 30% power. Sand puff. | Sand tile, SandPuff |
| Water hazard | Splash, damage, and the ball respawns where it last stopped. One stroke penalty. | Water tile, Splash |
| Rough | Mild drag. The rough band along the rails is already painted. | Rough tile |
| Windmill | Kinematic rotating blades that block a gap. | Windmill |
| Bumper | Pinball-style boost, useful for trick shots. Squashes when hit. | Bumper |
| Sprinkler | Rotating spray that pushes the ball. | Sprinkler, Spray |
| Slope tiles | Constant push in one direction, shown with arrows. | SlopeArrows |
| Runaway mower | Patrols a corridor and deals contact damage. Can't be killed. | Mower |
| Trees and bushes | Solid decoration that breaks up the room. | Tree, Bush |

**Placement rules**, applied when the course generator builds a hole:
- Hazard rooms get 2–3 obstacles, fairway rooms get 0–1, and the tee and green rooms get none.
- Never put obstacles on or next to doorways (the floor tiles just outside a room's edge).
- Never block the only path. Re-check that the cup can be reached after placing obstacles.
- Obstacle count and type scale with the difficulty band.

**Tasks**
- [x] `SurfaceZone` (drag multiplier, next-shot power multiplier, push) plus Ball hooks. The ball reads the zones under its centre every physics step: the strongest drag wins, the weakest shot power wins, and pushes add up. The aim preview shortens on sand.
- [x] Sand and water painted into rooms, each with an invisible trigger tilemap. Rough (the band along the rails) has mild drag. Water: splash, +1 stroke, 10 damage, and the ball respawns where the last shot was taken (`HoleManager.WaterPenalty`). If that spot is somehow wet, it falls back to the last dry position (`Ball.RespawnPosition`), and a shot can't be taken from inside water, so the splash can never loop.
- [x] Windmill (kinematic sails), bumper (minimum kick 8, ×1.25 boost, squash frames), sprinkler (rotating jet that pushes the ball), slope (animated arrow overlay plus push zone) and runaway mower (patrols a lane; `ContactHazard` hits for 10 and knocks the ball sideways out of its lane).
- [x] `ObstaclePlanner` (pure, seeded), used by `CourseGenerator`:
  - Encounters are rolled first, then obstacles are planned, then everything is built.
  - Combat rooms get at most one piece of cover: a tree, bush or bumper.
  - Enemies never spawn on solid or wet cells.
  - Tees path round solid props (trees, bushes, windmills, bumpers, walls). With a clear line they charge straight in. Otherwise they follow `EnemyNav`, a shared 0.5-unit grid around the ball with a breadth-first distance field, and a look-ahead cast smooths the turns. They only dash with a clear lane, and a tee that stops making progress takes a forced detour.
  - Bands unlock obstacle kinds through `LevelSettings.obstacles`: holes 1+ sand, tree, bush and bumper; 4+ water and slope; 10+ sprinkler and windmill; 16+ mower.
- [x] Tests run through `execute_code` over 2,500 holes across all bands: everything is reachable, and nothing sits on or next to a doorway, in the tee or green room, or in a combat room (other than cover).
  - Average obstacles per hole: about 1.2 on holes 1–3, 4 on holes 4+, 7 on 16+, 11 on the bonus holes.

## Phase 5: Run structure (from the README)

- [x] **Run loop** (in `HoleManager`, play-tested):
  - Holes 1–18. After hole 18, a choice: **Call it a round**, or **Bonus holes** (5 harder holes, gold ×2).
  - End-of-run results screen: holes, strokes against par, gold, rooms cleared, level and favors, with **Play again**.
  - A knockout now goes to the same results screen instead of restarting straight away. Hole 23 no longer wraps back to 1.
  - Choices use `ChoiceScreen` (UI/), a runtime-built card picker and results panel. It pauses the game, animates on unscaled time and takes number keys 1–3 (Enter or Space for the button). It waits for any open level-up cards first.
- [x] **Favor upgrades:** after each sunk hole (except the last), pick 1 of 3 (`Favors` in Core/, stacks in `RunState`):

  | Favor | Effect | Max |
  |---|---|---|
  | Power Drive | +12% shot power | 4 |
  | Tough Shell | +20 max HP and heal 20 | 5 |
  | Rubber Core | wall bounce +0.08 (0.70 base, cap 0.95) | 3 |
  | On The Move | hit the rolling ball sooner: once it slows below 4.5 / 6 / 7.5 u/s (base 3; a full shot launches at 14), at most once per 0.85 / 0.7 / 0.55 s (base 1 s). A full shot gives control back after 1.9 / 1.4 / 1.1 s (base 2.5 s) (`Ball.RollingShotSpeed`, `RollingShotCooldown`) | 3 |
  | Thick Skin | −10% damage taken (`HealthController.DamageTakenMultiplier`) | 3 |
  | Smooth Roll | rolling drag ×0.88, so the ball rolls further | 3 |
  | Sponsor Deal | +25% gold from holes (`RunState.GoldMultiplier`) | 3 |
  | Quick Study | +20% experience (`ExperienceController.ExperienceMultiplier`) | 3 |
  | Water Break | heal 30 HP; only fills the row once the others are maxed out | – |

  These stay separate from XP level-ups, which grant blessings. Quick Reset (hit the ball again sooner) was removed: On The Move made it pointless.
- [x] *(Follow-up)* Play-test the favor balance over a full run.
- [x] **Blessings rework** (play-tested):
  - `AbilityDefinition` ScriptableObjects replace the `AbilityType` enum and its switch statements. Each blessing is a subclass plus an asset in `Resources/Blessings`, tagged Fire, Winter, Lightning, Blood, Holy or Weapon. Hooks: level changed, wall hit, enemy hit, ball stopped, shot, enemy killed, player hurt.
  - You can own at most 3 blessings (raised to 5 on 2026-12-19, user's call: `BallAbilities.MaxBlessings`). After that, level-ups only offer upgrades to those 3. If none of them can be upgraded, a **Second Wind** card (heal 25) fills in. Fewer than 3 options no longer breaks the screen.
  - Cards show the element in its colour, plus what the next level changes (for example "Damage 12 > 16").
  - Freeze and chill live in `EnemyStatus`, which is added to an enemy on demand. Tees stop or slow down, and a frozen tee deals no contact damage. The ice tint goes through `DamageFlash`, so a red tee still reads as frozen.

  | Blessing | Element | Effect | Per level |
  |---|---|---|---|
  | Fire Explosion | Fire | Hitting a wall hard sets off an explosion | +4 damage (12 at level 1), blast +10% |
  | Infernal Spinner | Fire | Embers circle the ball and burn enemies | Alternates: +1 ember / +3 damage (6 at level 1) |
  | Ice Nova | Winter | Hitting an enemy freezes enemies around it | +0.4 s freeze (1.2 s at level 1), +0.2 radius |
  | Frost Trail | Winter | A fast ball leaves frost that slows enemies | +8% slow (40% at level 1), frost lasts +0.5 s |
  | Chain Lightning | Lightning | Hitting an enemy arcs a bolt to the nearest others | +1 jump (1 at level 1), +2 damage (10 at level 1) |
  | Thunder Strike | Lightning | When the ball stops, lightning hits the nearest enemy | +3 damage (12 at level 1), +0.4 range; extra bolt at levels 3 and 5 |
  | Bloodthirst | Blood | Kills drop a blood orb that drifts to the ball and heals it | +1 HP (3 at level 1) |
  | Blood Spikes | Blood | Taking damage fires a ring of spikes | +2 spikes (6 at level 1), +2 damage (8 at level 1) |
  | Halo Ward | Holy | A halo blocks one hit, then bursts and damages enemies nearby | recharge −1.5 s (12 s at level 1), +3 burst damage (8 at level 1) |
  | Sanctuary | Holy | Where the ball stops, a holy circle heals the ball and burns enemies every 0.6 s | +0.15 radius, +0.5 s, +1.5 damage (4), +0.25 heal (1) |
  | Boomerang | Weapon | Every shot throws a boomerang that curves out and back | +2 damage (8), +0.25 range; extra boomerang at levels 3 and 5 |
  | Flying Sword | Weapon | Swords launch on their own and home in on enemies | −0.3 s between volleys (3 s), +2 damage (10); extra sword at levels 3 and 5 |
  | Shuriken | Weapon | Hitting a wall throws a fan of shuriken that pierce and ricochet | +2 damage (6); +1 shuriken and +1 ricochet at levels 3 and 5 |

  Weapon blessings share `Abilities/Projectiles/` (`BlessingProjectile` base class, plus straight/ricochet, boomerang and homing movers). Projectiles are drawn at the ball's 0.6 scale.

  Every blessing maxes out at level 5. Tees have 10 HP, so most blessings kill a tee in one hit. Retune them once flag enemies and the boss arrive.
- [x] **Card redesign:** blessings, favors and the bonus-holes choice share one card style (`CardStyle` in Resources, art from `card_layers` and `icons_cards` in the art generator). Level-ups now use the shared `ChoiceScreen` too; the old in-scene card panel stays hidden.
  - Each card is layered pixel art at 9 screen px per art px: a dark base, a rim tinted with the card's colour, and a header in a darker shade of it (brighter colours get darkened more).
  - There's a 12x12 icon in a socket for every favor and blessing, plus Second Wind, Finish and Bonus.
  - Level pips replace the "2/5" text, and the pip this pick adds blinks. Cards also get a gold NEW badge and a tag line ("FIRE BLESSING", "FAVOR").
  - Animation: the icon bobs one pixel, and the card glows in its colour on hover.
- [x] *(Follow-up)* List the blessings on the results screen. Done in 7a: the run summary shows the build, favors and damage per blessing.
- [x] **Clubhouse (main menu level):** the game starts in the clubhouse, played with the ball (`Clubhouse/`, prefab `Resources/Clubhouse`).
  - The grounds are a text map in the prefab: `#` wall, `.` fairway, `P` ball start, `S` pro shop doormat, `1`-`9` course flags, `G` rake gate, `T` tree, `B` bush, `O` bumper, `s` sand.
  - Layout: one wide room with the pro shop in the middle of the top wall, and four course bays stacked down the right wall (1 at the top). Each bay's sign stands on the wall above it and shows its number, name and difficulty.
  - Roll onto the pro shop's doormat to open the shop. Sink the ball at a course flag to start a run. Courses are listed in the prefab's `courses`, in map-digit order. Only bay 1 (Forest, difficulty 1) is open. Courses 2-4 are `locked`: their signs read "??? / LOCKED", their bays are shaded, and closed rake gates (`G` cells, which belong to the nearest flag) block the mouth.
  - The camera stays at 384x216 there and scrolls around the grounds.
  - Every run ends back in the clubhouse (results button, or Esc > Quit to clubhouse), and its gold is banked in `save.json` (`SaveData`).
  - `GameSession` holds the picked course across the scene reload. Difficulty is stored but doesn't change anything yet.
- [x] **Esc menu** (`PauseMenu`): Resume, Settings, Quit to clubhouse (in a run, asks to confirm), Quit game. Settings (`GameSettings`, PlayerPrefs): volume, screen shake (off/low/full), display mode, resolution, vsync. Esc still cancels an aim first, and the menu won't open while cards are up or the ball is out of play.
- [x] **Clubhouse shop stock** (`Shop/`, play-tested): rolling onto the doormat opens `ShopScreen`, with four shelves (keys 1-4 or Q/E), item slots in the card style, and a details panel with one Buy / Upgrade / Equip button. Purchases and equipped items are saved in `save.json` (version 2). The catalogue lives in `ShopCatalog`; art is in `Resources/ShopArt`, written by the art generator.

  | Shelf | Stock (price in banked gold) |
  |---|---|
  | Balls (palette swaps of the roll and sink frames) | Classic (free), Neon 30, Bubblegum 30, Midnight 50, Crystal 60, Ember 80, Gold 150 |
  | Hats (ride the ball's squash and stretch) | Cap 25, Beanie 35, Party Hat 40, Top Hat 60, Crown 150 |
  | Trails (pixel particles behind a moving ball) | Sparkle 40, Bubbles 50, Flame 70, Confetti 90, Rainbow 150 |
  | Upgrades (permanent, applied when a run starts; `MetaUpgrades`) | Conditioning +10 max HP per level (40/80/120), Range Practice +6% shot power per level (60/120), Caddie: 4 favor cards instead of 3 (150), Mulligan: once a run, a knockout revives at 50% HP (200) |

  Cosmetics are worn in the clubhouse too, so you see the change behind the shop screen (`BallCosmetics`).
- [x] *(Follow-up)* Tune shop prices once a full run's gold income is known.
  - 2026-12-19 (user's call): every shop price ×10 (`ShopCatalog.All`). Cosmetics now cost 250–1500, and upgrades 400–2000 per level.
- [x] **New enemies** (`Enemies/`, prefabs in `Prefabs/`, all play-tested). Ranged enemies stand where they spawn and attack on a loop (cooldown, telegraphed wind-up, attack) through the shared `PlantedEnemy` base: it faces the ball and handles death frames and XP. A frozen enemy cancels its attack; a chilled one runs slower.

  | Enemy | HP | Telegraph | Attack | XP |
  |---|---|---|---|---|
  | Wind flag | 16 | 0.8 s: puffs its cheeks while wind is sucked in along the cone | 0.75 s gust in a 6-tile, 56° cone: a 4 u/s kick plus a steady push away, 6 damage once per gust. Stops at walls and props | 30 |
  | Laser flag | 16 | 1 s: the eye charges while a red aim line follows the ball, then locks for 0.3 s | 1.6 s beam that swings after the ball at 50°/s and stops at walls. 10 damage on every touch (0.5 s cooldown, plus the ball's 1 s invincibility) | 35 |
  | Gopher | 12 | 0.55 s: its dirt mound shakes | Tunnels under the turf towards the ball (can't be hit underground), pops up with a bite (10 damage, knocks the ball away), stays up 1.7 s (only hittable after the bite), then dives | 30 |
  | Ball machine | 20 | 0.7 s: lamp flashes, it rattles | Two volleys of 3 range balls in a fan (8 damage each, bounce off walls once), re-aimed each volley. It turns to fire from whichever chute faces the ball: side (flipped for left), a tube at the back for shots up the screen, or a port on its front for shots down it | 35 |

- [x] **Harder encounters** (`LevelSettings`): more enemies per wave, more locked rooms, an `enemyHealthMultiplier` per band, and `enemies` / `specialChance` / `maxSpecialsPerWave` for the mix (specials are every type but the tee). `parPerEnemy` rises with the HP multiplier, since tougher enemies cost more shots.

  | Holes | Locked rooms | Enemies per wave | Waves | Specials | Enemy HP | Par (sampled) | Enemies on route |
  |---|---|---|---|---|---|---|---|
  | 1–3 | 60% | 2–3 | 1 | gophers, 20%, max 1 | ×1 | 5.8 | 2.7 |
  | 4–9 | 75% | 2–3 | 1–2 | + wind flag, ball machine, 35%, max 1 | ×1 | 11.0 | 7.5 |
  | 10–15 | 85% | 3–4 | 1–2 | + laser flag, 40%, max 2 | ×1.3 | 15.8 | 10.8 |
  | 16–18 | 95% | 3–5 | 1–2 | all, 45%, max 2 | ×1.6 | 17.6 | 11.5 |
  | Bonus | 100% | 4–5 | 2–3 | all, 50%, max 3 | ×1.8 | 20.7 | 11.7 |

  Before this, par averaged 5, 7, 12 and 15 for holes 1, 4, 10 and 16, and 15 on bonus holes.
  - Rooms take a prefab per enemy per wave (`RoomController.Setup(..., GameObject[][] waves, ...)`), rolled in `CourseGenerator.RollWave`.
  - Art (generator): flag sheets at 48x32, `Enemies/Gopher`, `Enemies/BallMachine`, `Enemies/RangeBall`, plus `FX/WindStreak`, `FX/LaserBeam` (1 px cross-sections stretched along the beam) and `FX/LaserHit`.
- [x] *(Follow-up)* Play-test the new difficulty over a full run: healing (+10 per room, +20 per hole) and favor/shop prices may need retuning with it.
- [x] **Golf Cart boss** (`Boss/`, play-tested with a bot on holes 9 and 18):
  - **Arena:** on holes 9 and 18 the green is a hand-built 20x12 arena (`BspGenerator.GenerateWithArena`). It's added beyond the BSP map's right wall and joined to the room that reaches furthest right by a straight fairway into its left wall. The tee is the room furthest from it. The arena has a 2x2 sand bunker in each corner, and the cup sits on the far side, hidden until the cart is wrecked. At most 1 locked room on the way there.
  - **Fight** (`BossRoom`): the ball rolls a tile in, the gates close, the camera zooms out to 384x216 and leans halfway towards the arena's middle, then the cart appears in a dust puff and revs. Once it's wrecked: gates open, camera back, the cup pops up, +12 gold (+20 on hole 18) and +30 HP. The wreck stays as scenery the ball rolls over.
  - **The cart** (`GolfCart`, built in code from `Resources/BossArt`): any fast ball hit hurts it, like every enemy. It takes no damage while changing phase, or for 0.3 s after knocking the ball away. Winter blessings slow it to no less than 35%. Bosses can't be frozen solid.

    | Phase | HP | Behaviour |
    |---|---|---|
    | 1 | 100–67% | Drives laps 2.6 tiles in from the walls, dropping a golf-ball mine every 1.5 s (max 5). Every 4.5–6.5 s it swerves to chase the ball for 1.4 s. |
    | 2 | 67–33% | Between 2.2–3.4 s of laps it stops and revs for 0.95 s. A red lane shows where it will go; the aim locks for the last 0.3 s. Then it rams at 12 u/s until it hits a wall (16 damage plus a sideways knock if it hits the ball; a ram always hurts, even a fast ball). It is stunned for 1.7 s (dizzy stars), then backs off. |
    | 3 | below 33% | The caddie riding on the back hops off (`Caddie`, 60 HP): every 6 s it whistles in 2 tees (max 3 alive), then runs to a new spot. The cart is 15% faster and revs quicker. |

    Driving into the ball does 10 damage (a ram 22). Mines (`CartMine`) arm after 0.7 s, light a 0.45 s fuse when the ball comes within 0.9 tiles or after 10 s, and blow for 14 damage in a 1.3-tile radius. Rolling over an armed mine (within 0.5 tiles, checked along the ball's whole path each frame) sets it off at once, however fast the ball is. Damage is scaled by the hole's band (`enemyDamageMultiplier`).
  - **Hole 18** (hard): 2600 HP (hole 9: 1800), 15% faster, revs and stun 20% shorter, mines every 1.2 s (max 7), rams from phase 1, ram 24 / contact 11 / mine 15 damage, caddie 90 HP calling up to 4 tees every 5 s. XP 220 (hole 9: 150).
  - Boss HP is high because the ball hits for its speed x 20 (a full shot is about 200–280). The bot needed 13 shots (41 s) on hole 9 and 29 looser shots (1:53) on hole 18 at 3000 HP, which was then cut to 2600. Par adds 8 and 12 for the fight. Settings live in `CourseGenerator.bossHoles` (prefab) and on `GolfCart`.
  - Art (generator): `Enemies/GolfCart` (side, back and front views; drive, rev and stun; wreck), `Enemies/Caddie`, `Enemies/CartMine`, `FX/DizzyStars`, `FX/CartLane`, `FX/CartBoom`, `UI/BossBar`. `BossArt` (and `ShopArt`) now share the `SpriteBank` base class.
  - UI: `BossBar`, the name over a 104x10 bar at 6 screen px per art px, with notches at the phase marks and a pale trail behind each hit. Banners: BOSS!, IT'S REVVING UP!, THE CADDIE HOPS OFF!, CART WRECKED!
- [x] **Balance pass (play-tested with a bot on holes 1, 5, 9, 12 and 17):**
  - **Collision fixes.** The Enemy and Player layers don't collide, so the cart never got collision callbacks: its contact and ram damage never landed. `GolfCart.CheckBallContact` now tests the ball against its box every physics step (swept along the lane while ramming). Mines go off on contact (above). Enemy contact damage is only ignored when the ball *overpowers* the enemy (`PlayerDamage.Overpowers`: 5+ u/s, or the hit kills it); a slow ball that only wounds an enemy gets hurt.
  - **Enemies.** HP was cosmetic (the weakest damaging hit is 30): Tee 30, Gopher 36, Ball Machine 55, Wind/Laser Flag 45 (were 10-20). Damage: tee 12, gopher bite 12, range ball 10, wind 8, laser 12. Bands add `enemyDamageMultiplier` (1 / 1.1 / 1.15 / 1.25 / 1.35, applied to the ball's `HealthController.DifficultyMultiplier` per hole) and more enemies (max 3 / 4 / 5 / 5 / 6 per wave; bonus HP x2).
  - **Blessings.** Damage raised about 1.5-1.8x to keep pace with enemy HP (Fire Explosion 20+6, Infernal Spinner 10+4, Chain Lightning 16+4, Thunder Strike 22+5, Blood Spikes 12+3, Halo burst 14+4, Sanctuary 6+2, Boomerang 12+3, Flying Sword 15+3, Shuriken 10+3). Sanctuary only heals while an enemy is within 8 tiles.
  - **Rolling shots by default.** The ball used to be hittable only below 0.5 u/s: 4.3 s without control after a full shot, 3.1 s after a half shot. It can now be hit again while rolling below 3 u/s (about 21% of a full shot), at least 1 s after the last shot: 2.5 s and 1.4 s (`Ball.readySpeed`, `rollingShotCooldown`; below `restSpeed` 0.5 it's always ready). The blessings that fire when the ball stops (Thunder Strike, Sanctuary) now trigger only if the player lets it settle.
  - Bot results (perfect aim, no dodging): hole 5 lost 57 HP over 12 enemies; hole 12 about 70 over 7. Hole 17 at the first tuning lost 193 in one 9-enemy room, so bands 10+ were toned down; not re-measured since.
- [x] **AoE blessings pass (bot-tested on hole 1):**
  - **Timed blessings.** `AbilityDefinition` has a timer hook (`TickInterval`, `TickRange`, `OnTick`), run by `BallAbilities.FixedUpdate`. A timer only counts while an enemy is within `TickRange`, and between fights it waits at half an interval. Thunder Strike and Sanctuary used to need the ball to stop; both are timed now. Thunder Strike fires every 3 s (−0.25 per level), and each bolt does half damage to enemies within 1.2 tiles of its target. Sanctuary places a circle under the ball every 3 s, and several can be up at once (`SanctuaryZone` pools them). The ball heals at most once per tick.
  - **New projectile blessings** (art from the generator, plus 3 card icons):
    - **Fireball** (Fire, `ExplodingProjectile`): every 2.6 s it throws a fireball at the nearest enemies, one extra fireball at levels 3 and 5. It explodes on contact, at a wall, or where the enemy stood, for 24+6 damage in 1.25 tiles.
    - **Ice Shards** (Winter): every 2.8 s a ring of 6+1 shards bursts out. Each does 10+3 damage, passes through 2 enemies and chills them by 40% for 1.5 s.
    - **Ball Lightning** (Lightning, `BallLightningProjectile`): every 3.5 s a slow orb drifts towards the enemies and bounces off walls. Every 0.4 s it zaps 2 enemies within 2.2 tiles (3 at level 3, 4 at level 5) for 9+2.5.
  - **Reworks.**
    - Ice Nova now also deals damage (16+5 in a 1.6-tile radius).
    - Frost Trail drops frost from 1.5 u/s (was 2.5), and frost hurts: 4+1.5 every 0.5 s.
    - Bloodthirst heals 5+1.5 per kill (was 3+1).
    - Blood Spikes reach 4 tiles (was 3).
  - **Blessing damage ignores enemy invincibility frames.** Before, every enemy hit started 0.5 s of immunity to all damage. Stacked blessings cancelled each other out, and a blessing tick made the enemy immune to the ball's next hit. `AbilityUtil.Damage` now calls `HealthController.TakeDamage(amount, fromBlessing: true)`, which skips invincibility frames and doesn't start new ones (`InvinController` checks `TakingBlessingDamage`). Each blessing already limits how often it hits the same enemy. Fire Explosion's trigger prefab still goes through the normal path.
  - **Enemies.** HP: Tee 45 (was 30), Gopher 50 (was 36), Ball Machine 75 (was 55), Wind/Laser Flag 60 (was 45). Tees walk at 1.15 (was 0.8), and their dash cooldown is 2.1 s (was 2.5).
  - Bot result: with Fireball, Thunder Strike and Ball Lightning at level 1, five tees around a resting ball died in about 6 s.
  - **More enemies early** (`CourseGenerator.prefab` bands):
    - Holes 1–3: 3–4 enemies per wave (was 2–3), up to 2 waves (was 1), and rooms lock 75% of the time (was 60%). Wind flags join tees and gophers, with a 25% special chance (was 20%).
    - Holes 4–9: 3–5 per wave (was 2–4) and 85% locked rooms (was 75%). Every enemy type, laser flags included, at a 35% special chance with up to 2 specials per wave (was 1).
    - Holes 10+ (bands 10 and 16): 4–6 per wave (was 3–5).
    - A sampled hole 1 had one locked room on the route with waves of 3 and 4 enemies (par 9). Par still adds `parPerEnemy` for each one.
- [x] *(Follow-up)* Play-test the AoE blessings over a full run by hand. (Line of sight for blessings: done in Phase 8b.)
- [x] *(Follow-up)* Play-test the boss by hand: HP, par bonus, ram damage and the boss reward all came from bot runs.

## Phase 7: Progression and build depth

Chosen on 2026-12-19 after comparing the game with The Binding of Isaac, Vampire Survivors, Death Must Die and Hades. The gaps they fill:
- **Builds don't combine.** Blessings level up on their own, so there's no build to chase.
- **Few choices inside a run.** You can't pick a room for its reward, and gold isn't spent until the run ends.
- **Thin meta progression.** Gold buys cosmetics and 4 upgrades. Courses 2–4 have no unlock rule, and difficulty does nothing.
- **Skill and progress aren't shown.** A great shot earns nothing extra, and the results screen hides your build.

Numbers below are starting points to tune in play-tests.

**Parts.** Handicap (7d), clubs and ball types (7e) are still to do.

| Step | Items | Why this order |
|---|---|---|
| 7a | Scorecard and run stats, Reroll / Banish / Skip, trick-shot bonuses | Small and self-contained. The run stats feed achievements later. |
| 7b | Doorway rewards, elite enemies and chests, Caddie Shack, caddie items | Gives rewards somewhere to come from. Chests and the shop sell rerolls. |
| 7c | Card rarity tiers, blessing evolutions | Deeper builds once the reward flow exists. |
| 7d | Bigger upgrade board, achievement unlocks, course progression, Handicap | Meta layer: needs the run-side features to have things to unlock and upgrade. |
| 7e | Clubs, ball types | New ways to play, unlocked through achievements. |

### 7a: Quick wins (done; play-tested through MCP)

- [x] **Scorecard and run stats** (also covers the Phase 5 follow-up "List the blessings on the results screen"):
  - `RunState` records strokes and par per hole, kills, damage dealt per blessing (summed in `AbilityUtil.Damage`), trick shots, and gold earned and spent.
  - The results screen shows a golf scorecard: front 9, back 9 and bonus rows, with each hole's score against par. Mark results like a real card: a circle for a birdie, a double circle for an eagle, a square for a bogey.
  - Below it: the final build (blessing icons with level pips, then favors with stack counts) and a damage-per-blessing bar chart.
  - `SaveData` keeps a run history (the last 20 runs: course, holes played, score against par, gold, and where the run ended) and a best score per course.
  - A scoreboard in the clubhouse, near the bays, shows each course's best score and recent runs.
  - **Built:**
    - `RunState` keeps a `HoleScore` per hole, kills, gold earned and spent, ball damage, damage per blessing, trick counts, and whether the round was completed.
    - Damage is credited through `AbilityUtil.Source`. `BallAbilities` wraps every blessing hook in `AbilityUtil.Attribute(blessing)`. Objects that deal damage later (projectiles, swords, orbits, zones, trails, explosions) capture the source when they're created.
    - The results screen is `UI/RunSummary`, built on the new `ChoiceScreen.ShowPanel`. Score marks are sprites `Score_*` in HudArt. The knockout hole's cell is red, and boss holes have orange numbers.
    - `SaveData` is now version 3: `history` (`RunRecord`, newest first, 20 kept) and `bests` (`CourseBest`).
    - The clubhouse scoreboard is `Clubhouse/Scoreboard`, map character `R` (row 4, next to the pro shop). Its chalk lines show each course's best and the last run. The mat opens a full screen with bests and the last 8 runs.
  - **My choices (change if wanted):**
    - The damage chart includes a green "BALL HITS" bar for the ball's own damage.
    - The chart uses the element colours. They fail the dataviz palette check (Holy cream and Weapon steel are close), so every bar also has its icon and name.
    - A course's best score counts only full 18-hole rounds. Until a run finishes, it shows the furthest hole reached instead.
- [x] **Reroll / Banish / Skip** on `ChoiceScreen` (level-ups and favor picks, not the bonus-holes choice):
  - **Reroll** (R): deal a new hand. **Banish** (B, then pick a card): remove that card from the pool for the rest of the run. **Skip** (S): take nothing and get 3 gold.
  - Charges live in `RunState`. A run starts with 1 reroll and 0 banishes; skip is always free. More charges come from the upgrade board, the Caddie Shack and chests.
  - Show the charges as small buttons under the cards, in the card style.
  - **Built:** `ChoiceScreen.HandActions` (Reroll / CanReroll / Banish / Skip) is used by `LevelUpUI.ShowLevelUp` and `HoleManager.OfferFavors`. Banished blessings and favors leave `BallAbilities.OfferPool` and `Favors.Pool`.
    - The action bar sits under the cards, clear of the XP bar. Each button reads like "REROLL [R]" and shows its charges.
    - Banish mode: press B, then pick a card. B, Esc or a right-click cancels.
    - **Only NEW cards can be banished** (blessings or favors you don't own yet), not upgrades. The banished card isn't replaced: the hand shrinks (3 cards to 2) until a Reroll deals a full hand again. Second Wind or Water Break stands in only if the last card is banished. (User's call, 2026-12-19.)
    - Card slots are renamed "Card 1".."Card N" after each change, so they stay in step with the number keys.
  - **My choices:**
    - The Banish button shows, greyed out, even at 0 charges, so players learn it exists.
    - Skip gold goes through the Sponsor favor's multiplier, like other gold.
- [x] **Trick-shot bonuses.** Track each shot from `Ball.Shoot` until the next shot. Only kills by the ball itself count, not blessing kills.

  | Trick | Condition | Reward |
  |---|---|---|
  | Double / Triple / Clean Sweep | 2 / 3 / 4+ kills with one shot | 3 / 6 / 10 gold, plus bonus XP |
  | Bank Shot | A kill after at least one wall bounce | 3 gold |
  | Pinball | A kill after touching a bumper | 4 gold |
  | Trick Putt | Sinking the ball after a wall bounce | 5 gold |
  | Chip-in | Sinking from more than 8 tiles away | 5 gold |

  - Each trick pops a small mid-fight banner and counts in the run stats.
  - **Built:** `Hole/TrickShots`, owned by `HoleManager`, listens to `Ball.OnShot / OnBounce / OnTeleported` and `PlayerDamage.BallKilled`. The callout is `CourseHud.ShowCallout`.
  - **My choices:**
    - Bonus XP: 10 for a Double, 25 for a Triple, 45 for a Clean Sweep.
    - Each trick pays at most once per shot. Multi-kill tiers pay only the difference (a Triple after a Double adds 3 gold).
    - A bumper bounce counts as Pinball, not Bank Shot.
    - A teleport ends the shot.

### 7b: Choices and rewards inside a run (built; bot-tested through MCP on holes 14 and 15)

- [x] **Doorways show rewards** (Hades door rewards):
  - `CourseGenerator` rolls a reward for each optional side room. A sign by its doorway shows the reward's icon (reuse the 12x12 card icons), so you see it before going in.
  - Rewards: gold (+12), heal (+30 HP), a blessing hand, a favor hand, a chest (rare) or the Caddie Shack (rare).
  - The reward appears as a pickup in the middle of the room once it's cleared; roll over it to collect. Bonus holes roll better rewards.
  - Rooms on the main route keep the normal +2 gold and +10 HP.
- [x] **Elite enemies and chests** (Isaac champions, Death Must Die elites):
  - `LevelSettings` gets `eliteChance` and `maxElitesPerWave`: none on holes 1–3, 8% on 4–9, 12% on 10–18, 18% on bonus holes, at most 1 per wave.
  - An elite has 2.5x HP, 3x XP and a gold outline (through `DamageFlash.SetStatusTint`), plus one trait:

    | Trait | Effect |
    |---|---|
    | Shielded | Ignores ball hits under 8 u/s |
    | Swift | +40% move speed, 30% shorter wind-ups |
    | Splitter | Splits into 2 half-HP copies on death (tees and gophers only) |
    | Volatile | Explodes 1 s after death for 10 damage in 1.2 tiles |
    | Leech | Heals 20% of the damage it deals |

  - An elite drops a **chest**. Rolling over it opens a pick of up to 3 cards: +1 level to a blessing you own (if one can level), a pile of gold (15–25), and 2 reroll charges. Chest cards roll one rarity tier higher (see 7c).
- [x] **Caddie Shack** (mid-run shop):
  - Comes up between holes after holes 6 and 12, before the bonus holes, and as a rare doorway reward.
  - It reuses the `ShopScreen` layout with stock rolled for this run, paid with this run's gold. **Gold spent here is not banked**, so every purchase weighs now against the clubhouse.
  - Stock: 4 items rolled from heal 30 HP (10g), full heal (25g), reroll charge (8g), banish charge (12g), a blessing hand (30g), a favor hand (20g). Prices rise 20% with each visit.
- [x] **Caddie items** (Bump and Stop, on Space):
  - The player has one of the two, picked at the stand in the clubhouse. Details are under "My choices" below.
  - **Changed 2026-12-22 (user's call):** these replace the old caddie bag on Q. Its five items (Mulligan, Magnet Putt, Tee Bomb, Slow-mo Swing, Rake Wall), its kill charge, its HUD widget and the Full Bag upgrade are gone, and Q does nothing on the course. The Mulligan *upgrade* (revive once a run) stays.

- **Built:**
  - All the code is in `Assets/Scripts/Rewards/`. Art comes from the generator's "run rewards (Phase 7b)" section: reward icons, elite markers, chest, reward plate, doorway sign, warning ring, and 7x7 minimap reward marks. All of it is in `HudArt`.
  - **Doorway rewards.** `CourseGenerator.RollEncounters` rolls `RoomRewards.Roll` for each side room from its own seeded RNG. Weights for gold / heal / blessing / favor / chest / shack are 30/22/20/16/7/5 on the main holes and 15/15/25/20/15/10 on bonus holes, where gold also pays double. There's at most one Caddie Shack per hole. `BuildRewardSigns` puts a `RewardSign` on the wall at each doorway's end. Once the room is cleared, `RewardPickup` puts the reward on a plate in the middle of the room (`RoomController.PickupPoint`). Collecting it fades the signs, and `RunRewards` grants it.
  - **Minimap.** A known side room shows its reward mark (`Map_Reward_*`) in place of the "?" until the reward is collected (`RoomController.RewardCollected`).
  - **Elites.** `LevelSettings.eliteChance` / `maxElitesPerWave` are rolled per wave from their own RNG. `EliteEnemy.Make` gives 2.5x HP, a pulsing gold tint (`DamageFlash.SetEliteTint`) and the trait's marker above the head. A callout reads "ELITE {NAME}!" with the trait. Shielded is checked in `PlayerDamage` (`ShieldBlocks`). Swift uses `EnemyStatus.BaseSpeed` 1.4 and `EnemyDifficulty.TelegraphFor`. Leech is called by each enemy's hit on the ball. On death, `HandleDeath` gives the bonus XP and then the Splitter copies (`RoomController.SpawnSplit`, 0.8 scale), the Volatile blast (`VolatileBlast`), or a chest.
  - **Chests.** `RunRewards.OpenChest` deals the blessing, gold and reroll cards, or just the last two when no blessing can level. Enemy bosses (holes 3, 6, 12, 15; not the Golf Cart or the finale) also drop a chest beside the ball (`HoleManager.HandleBossDefeated`).
  - **Caddie Shack.** `ShopScreen` now runs on an `IShopStock`: `ProShopStock` is the old pro shop and `CaddieShackStock` is the shack. Bought items show SOLD. A blessing or favor hand hides the shop while it's dealt, then the shop comes back. The shack opens between holes after 6, 12 and 18 (`HoleManager.shackAfterHoles`) and as a doorway reward, which pauses mid-hole. `RunState` tracks shack visits, elites killed and chests opened.
- **My choices (change if wanted):**
  - **Ball bump (Space, always available):** `Ball.Bump` adds 4 units/s towards the mouse, on top of how the ball is already rolling. It has a 1.5 s cooldown (`Ball.BumpCooldown01`). It isn't a stroke: it doesn't fire `OnShot` or move the water respawn point. It doesn't work while frozen or in water, and the Space press that closes a choice screen or the shop is ignored. All three values are serialized fields on `Ball`.
  - **Caddie items** (2026-12-20, user's request; built and play-tested; called Space items until 2026-12-22, and still `SpaceItem` in code): Space uses one of two items, picked at the **Caddie Item stand** in the clubhouse (map character `K`, on the top wall between the scoreboard and course 1's sign). Rolling onto its mat opens a two-card pick, and the choice is saved (`SaveData.SpaceItem`).
    - **Bump:** the push above.
    - **Stop:** brings the ball to a dead stop where it is (`Ball.Brake`), ready for the next shot. It does nothing, and costs no cooldown, if the ball is already still. A slope, wind or creek still pushes the ball afterwards.
    - Both share one **5 s cooldown** (`Ball.spaceCooldown`; it was 1.5 s for the bump).
    - **HUD:** the bottom-left corner shows the item's icon in a card-style frame, with a shade that drains as the cooldown runs, the name, and READY [SPACE] or the seconds left (`UI/SpaceItemHud`). It shows in the clubhouse too, where the Esc hint moved up above it.
    - Code: `Player/SpaceItems.cs` (the items), `Clubhouse/SpaceStand.cs`, `UI/SpaceItemHud.cs`. Art: `Space_Bump`, `Space_Stop` and `SpaceStand` in HudArt, from the generator's `space_item_icons()` and `space_stand()`.
  - Leech heals **20% of its max HP** per hit on the ball, not 20% of the damage dealt: enemy hits are small, so 20% of the damage was barely visible.
  - A side room with a reward doesn't also pay the old +4 side-room gold.
  - Rewards left lying around are collected automatically when the ball is sunk.
  - An elite on the main route adds 1 to par, like an extra enemy.
  - Elite XP is the enemy's normal XP plus 2x as a bonus (3x in all).
  - The shack after hole 18 only comes up if you play on into the bonus holes.

### 7c: Build depth

- [x] **Card rarity tiers** (Hades, Death Must Die):
  - Blessing and favor cards roll Common (80%), Rare (15%) or Epic (5%). Luck moves those odds. (Lowered from 70/22/8 on 2026-12-19, user's call.)
  - **Blessings** (changed 2026-12-20, user's call): every blessing card is **one level**, whatever its rarity. A Rare card also gives that blessing **+25% damage** and an Epic **+50%** for the rest of the run, and bonuses from several cards add up (`RunState.BlessingBonus`, applied in `AbilityUtil.Damage` and `ExplosionDmg`). The card shows the bonus in the rarity's colour, with the running total once there is one ("+25% damage (+25% > +50%)"); a chest's card tag reads "+1 LEVEL  +50% DAMAGE". Cards are no longer lowered to Common near the level cap. *(Before: a Rare card gave +2 levels and an Epic +3.)*
    - The bonus only raises damage. Healing, slows, radii and counts still come from the level alone, so a Rare card on a mostly-utility blessing (Halo Ward, Sanctuary's healing) is worth less.
  - **Favors:** Rare is 1.5x the effect and Epic is 2x, but each still counts as one stack.
  - Art: rim variants for `CardStyle` (silver-blue Rare, purple-gold Epic with a shine sweep), plus a rarity word on the tag line.
  - New favor: **Lucky Tee**, +Luck (max 3).
  - **Built:**
    - `Core/CardRarity.cs`: the `CardRarity` enum and `Rarity` (odds, `Roll(boost)`, levels per tier, favor multiplier). `RunState.Luck` is the Lucky Tee's power plus `BonusLuck` (for the 7d upgrade board and 7e ball types).
    - Blessings: `LevelUpUI.Deal` rolls a rarity per card, and `BallAbilities.Upgrade(blessing, gain)` adds the levels. Every blessing's `UpgradeText(level)` is now `UpgradeText(level, next)`, so a Rare card reads "Damage 24 > 36".
    - Favors: `Favors.Card/Apply` take a rarity, and `RunState.FavorPower` keeps the rarity-weighted total that On The Move, Thick Skin, Sponsor Deal, Quick Study and Lucky Tee are worked out from.
    - Chests: the blessing card rolls `Rarity.Roll(1)` (Rare at least), and its tag reads "+2 LEVELS" / "+3 LEVELS". This closes 7b's open "one tier higher" item.
    - Cards: `ChoiceScreen.Card.Rarity/Gain`. The rim overlay (`Card_RimRare` silver-blue, `Card_RimEpic` gold with a purple inner ring) goes over the tinted accent rim, and a corner badge (`Badge_Rare/Epic`) sits top left. Epic cards get a 12-frame glint (`Card_Shine_*`) every ~2 s. Every pip a pick adds blinks. The art is from the generator's "card rarity (Phase 7c)" section, and the sprites are on `CardStyle`.
  - **My choices (change if wanted):**
    - Luck: each point moves 6% to Rare and 4% to Epic (three Common Lucky Tees: 40% Common / 40% Rare / 20% Epic; Common never drops below 20%).
    - The rarity word is a corner badge, not on the tag line: tags like "LIGHTNING BANK SHOT" already fill it.
    - A blessing card's tier is lowered to the levels it has left (Rare on a 4/5 blessing shows as Common), so a card never promises wasted levels.
    - On The Move is now a formula: 4.5 u/s after 0.85 s for one Common stack, +1.5 u/s and −0.15 s per extra point of power, capped at 9 u/s / 0.4 s (Common x3 is the same as before). Thick Skin is capped at −60% damage.
    - Fillers (Second Wind, Water Break) are always Common. Smooth Roll's card now shows its drag (100% > 88%).
    - A new blessing taken as Rare or Epic says "Starts at level N" under its summary.
- [x] **Blessing evolutions** (Vampire Survivors evolutions):
  - **Changed on 2026-12-19 (user's call):** blessings no longer merge in pairs. Each blessing evolves **on its own** into a stronger version of itself (Infernal Spinner becomes Ring of Fire). No slot is freed.
  - Once a blessing reaches level 5, every level-up hand leads with its evolution card until it's taken. Chests can deal it too.
  - Evolved blessings have no levels: they sit at level 6 (`AbilityDefinition.EvolvedLevel`), so their level formulas carry on one step, and `IsEvolved(level)` switches on the new behaviour.

    | Blessing | Evolution | Effect |
    |---|---|---|
    | Infernal Spinner | Ring of Fire | A closed ring of 14 flames, wider and 1.4x hotter, that flares out to 2.4 tiles every 2.5 s |
    | Fire Explosion | Inferno | Wall blasts 35% bigger and set enemies burning; 3 aftershocks (90% size and damage) ripple out from the wall into the room |
    | Fireball | Meteor Shower | Meteors fall onto every enemy in range (up to 6), over walls (blast radius 1.3) |
    | Fire Trail | Scorched Earth | Flames 35% wider, last twice as long, and set enemies burning |
    | Combustion | Wildfire | Bursts 40% bigger; survivors are left burning |
    | Ice Nova | Absolute Zero | Novas 35% bigger; kills shatter into 6 piercing ice shards |
    | Ice Shards | Glacier Burst | 2 more shards, which ricochet once and freeze (0.6 s) instead of chill |
    | Frost Trail | Permafrost | Frost lasts twice as long; enemies standing in it for 0.8 s freeze for 1.5 s |
    | Frost Orbit | Diamond Dust | 8 crystals that freeze what they touch (0.8 s, then 2 s before the same enemy freezes again) |
    | Blizzard | Whiteout | Storms 60% bigger, with 1.5x damage, that travel with the ball |
    | Chain Lightning | Forked Lightning | Every jump forks into two bolts (up to 10 enemies) |
    | Thunder Strike | Thunderstorm | A bolt for every enemy (up to 4) in a range 1.5 tiles wider, with a bigger shock |
    | Ball Lightning | Plasma Swarm | Two orbs at a time |
    | Static Trail | Live Wire | Static lasts 1.5x; the rolling ball arcs into the nearest enemy within 2.5 tiles every 0.25 s (4x a zap) |
    | Bloodthirst | Blood Feast | Drops heal 1.5x; blood the ball has no room for bursts out as 6 spikes |
    | Blood Spikes | Iron Maiden | Two rings of spikes, 0.2 s apart; spike hits heal 1 HP each (up to 6 per hurt) |
    | Blood Trail | River of Blood | Pools 35% wider, last 1.5x, 1.6x damage, a 1.25x heal cap; kills in the blood send back a 2 HP drop |
    | Halo Ward | Divine Aegis | Holds two charges (recharged one at a time), a 50% bigger burst, and each block heals 8 HP |
    | Sanctuary | Hallowed Ground | Circles 30% bigger, heal twice as much, and end in a holy blast (2x a tick's damage) |
    | Smite | Judgement | A pillar on up to 3 enemies in a range 1.5 tiles wider; each sears the enemies around it for a quarter |
    | Boomerang | War Glaive | Glaives 1.5x bigger, fly 50% further, hit 1.3x harder, and are thrown again once caught |
    | Flying Sword | Thousand Swords | One more sword per volley; each pierces 2 enemies |
    | Shuriken | Shuriken Storm | A fan of 7 shurikens that ricochet 3 times, pierce 4 and last 3 s |
    | Whirling Blades | Blade Cyclone | A second ring of 8 blades (1.9 tiles out, 1.6x damage) spins the other way |

  - **Built:**
    - `AbilityDefinition`: `evolvedName`, `evolvedSummary`, `evolvedIcon` (in each asset), `HasEvolution`, `EvolvedLevel`, `IsEvolved`, `NameAt`, `IconAt`, `EvolutionTag`. Each blessing's evolution tuning is under an "Evolution: <name>" header in its asset.
    - `BallAbilities.CanEvolve / EvolvePool / Evolve`. `RunState.Evolutions` counts them.
    - `LevelUpUI.Deal` puts one evolution card first while any blessing can evolve (a reroll shows another if there is one), and the subtitle reads "A BLESSING CAN EVOLVE!". `EvolutionOption` builds the card: evolved name and summary, an "Evolves <blessing>" line, footer EVOLVE. It has no rarity and can't be banished. `RunRewards.OpenChest` can deal it as the chest's blessing card.
    - New shared pieces: a **Burn** status (`EnemyStatus.Burn`, orange tint, damage every 0.5 s); `OrbitRing.SetFlare`; `GroundCircles.FollowBall` and `OnCircleEnded`; `GroundTrail.PatchScale`; `ExplodingProjectile.Falling`; `BoomerangProjectile.OnCaught`; `BloodOrb.OnOverflow`; `HaloWard` charges; `SwordVolley.SetPierce`; `BladeOrbitOuter`.
    - Cards: `ChoiceScreen.Card.Evolved` draws a prismatic rim (`Card_RimEvolved`), an EVO corner badge (`Badge_Evolved`) and the Epic shine. Evolved icons are `Icon_<Name>Evo` (the base icon on a pink aura ring with a star; Ring of Fire has its own drawing), in `UI/Cards/EvolvedIcons.png` from the generator's "blessing evolutions" section. All of it is on `CardStyle`.
    - The results screen shows the evolved name and icon, with a gold EVOLVED line in place of the level pips.
    - Fixed while here: 7c's rarity code had split the card's base-layer if/else, so every non-Epic card got a flat panel drawn over its art.
  - **Balance pass (2026-12-19, user asked to test and retune):** a bench (`Tools/Dev/BlessingBench.cs`; copy it into Assets/Scripts to use it, then take it out again) runs each blessing at level 1, level 5 and evolved for 25 s in a walled box. A bot shoots at the nearest of 6 tees (250 HP, respawned) and the bench measures each blessing's damage per second from the run stats. Results are in Temp/BenchFull1-3.txt. The ball's own hits do about 65-80 dps there. Targets: about 10-25 at level 1, 50-80 at level 5 and 110-170 evolved, lower for utility blessings (freezes, slows, heals).
    - **Too strong, cut:** Ball Lightning (147/341 to 85/164), Fireball (142/243 to 69/157), Static Trail (48/141/196 to 30/88/155), Flying Sword's evolution (221 to about 150), Smite's and Thunder Strike's evolutions (175/172 to 136/125), Sanctuary slightly.
    - **Too weak, raised:** Fire Explosion (3/10/87 to 5/15/144), Chain Lightning (10/24/130 to 23/29/136), Ice Shards (9/24/93 to 11/45/120), Flying Sword at level 1-5 (3/28 to 7/60), Whiteout (95 to 135), Blade Cyclone (83 to 108), Frost Orbit, Combustion, Shuriken, River of Blood's damage.
    - **Blood Trail nerf (user: "too strong"):** its heal cap was applied up to 10 times a second instead of once per 0.5 s damage tick, so it healed about 5x what was intended. Heals are now limited to one per damage tick, and lifesteal, heal cap and level-1 damage are lower. Healing went from 4.2/9.6/13 HP/s to 1.3/2.9/3.7. Damage went from 26/50/94 to 21/50/94 dps.
    - **Bench limits:** the bot shoots again 0.3 s after the ball stops, so trails and moving blessings score higher than in real play. Enemies crowd the ball, which flatters area damage. Kill-triggered blessings (Combustion, Bloodthirst) rarely see kills in a crowd there; a direct test confirmed Wildfire bursts and burns as designed. Wall-hit blessings (Fire Explosion, Shuriken) depend on bank shots the bot doesn't aim for. Results vary about ±20% between runs.
  - **My choices (change if wanted):** every name, effect and number in the table above. The evolution card always leads the hand once it's ready, so the player can't miss it. There is no "evolves at level 5" hint on cards yet. Most evolutions reuse their blessing's art, bigger or in larger numbers; only the cards and icons are new.

### 7d: Meta progression

- [x] **Bigger upgrade board** (Vampire Survivors PowerUps) (built; tested through MCP). The Upgrades shelf becomes a grid of about 12 `MetaUpgrades`, each with several levels:
  - Already there: Conditioning, Range Practice, Caddie, Mulligan.
  - New: Luck (3 levels), Rerolls (+1 per level, 3), Banish (+1 per level, 2), Starting Gold (+10 run gold per level, 3), Study Hall (+8% XP per level, 3), Head Start (start the run at level 2, with its card pick; it gave a random level-1 blessing until 2026-12-20), Tough Love (+5 HP heal per sunk hole per level, 3). (Full Bag was removed with the caddie bag on 2026-12-22, which leaves 11 upgrades.)
  - Prices rise with each level. A Refund All button gives the gold back.
  - Some upgrades only appear once an achievement unlocks them. *(Done with achievement unlocks: Luck and Head Start; Banish was opened up later.)*
  - **Built:**
    - `MetaUpgrades` has the 7 new ids and values. `ApplyToRun(ball, health, experience)` applies the run-start ones (HP, power, XP, luck, rerolls, banishes, starting gold, Head Start) and returns the Head Start blessing; HoleManager announces it with a "HEAD START" callout once hole 1 is live. Tough Love is added to `healOnHoleSunk` in `HoleManager.FinishHole`. Starting gold goes through `RunState.AddStartingGold` (no Sponsor multiplier, not counted as earned).
    - `ShopCatalog`: 11 upgrades in board order (stats on the first row, run extras on the second). `RefundValue` / `RefundAll` (through `SaveData.RefundUpgrades`, one save).
    - `ShopScreen`: a shelf with more than 7 items is a grid of 6 per row, with slots at 0.75 scale (6 screen px per art px) so two rows fit between the tabs and the details panel. Up/Down (W/S) change row. Stocks that implement `IRefundStock` (the pro shop) get a REFUND ALL button right of Leave on the upgrade shelf; it shows the gold it would give back and asks for a second click within 3 s (CONFIRM, in red).
    - Art: 7 new 12x12 icons in the generator's `shop_icons` (Tough Love: a heart over the cup; Study Hall: an open book; Luck: a clover; Starting Gold: a coin pouch; Rerolls: a die and arrow; Banish: a struck-out card; Head Start: a blessing card with an up arrow).
    - Tested through MCP: the grid at 2x6, buy, refund with its confirm, row keys, and a run started with every upgrade maxed (130 max HP, x1.24 XP, luck 1.5, 4 rerolls, 2 banishes, 30 starting gold, a level-1 blessing, +15 heal per hole). The save was restored afterwards.
  - **My choices (change if wanted):**
    - Luck is +0.5 per level (half a Common Lucky Tee), so the maxed board equals 1.5 Lucky Tees.
    - Prices: Tough Love 300/600/900, Study Hall 400/800/1200, Luck 500/1000/1500, Starting Gold 150/300/450, Rerolls 300/600/900, Banish 500/1000, Head Start 1200 (the old four are unchanged). Everything maxed costs 20,300.
    - **Head Start changed 2026-12-20 (user's call):** instead of a random blessing, the run starts at level 2. `MetaUpgrades.ApplyToRun` now returns whether it's owned. 1.2 s after the first hole goes live, `HoleManager.GiveHeadStart` shows a "HEAD START / LEVEL 2" callout and calls `ExperienceController.GainLevel`. That fills the bar exactly, with no XP multiplier, so the normal level-up card pick opens and the player chooses the blessing, with rerolls, banishes and rarity as usual.
    - Refund All covers every upgrade at once (no per-item refund) and needs a confirming second click.
- [x] **Achievement unlocks** (Vampire Survivors, Isaac) (built; tested through MCP):
  - An `Achievements` catalog, with lifetime counters in `SaveData` (kills, holes in one, bosses beaten, runs, trick shots, gold banked, best handicap).
  - The starting pool shrinks to about 9 of the 16 blessings and most favors; the rest are unlocked. Achievements also unlock upgrade-board entries, clubs, ball types and cosmetics.
  - Examples: a hole in one unlocks Ice Shards; beating the Golf Cart unlocks Fireball and course 2; 500 total kills unlocks Flying Sword; a Clean Sweep unlocks Shuriken; finishing the bonus holes unlocks the Wedge.
  - New unlocks pop up on the results screen ("NEW: Fireball"). A trophy wall in the clubhouse shows locked achievements as "???" with a hint.
  - **Built:** 20 achievements. 15 of the 24 blessings (Ice Shards since 2026-12-20) and 8 of the 10 favors (Water Break included) are open from the start. (Since 2026-12-20, the user's call: Ace, Elite Hunter, Trick Artist and Pinball Wizard give no reward for now, so Ice Shards and the Banish upgrade are open from the start.)

    | Achievement | How | Unlocks |
    |---|---|---|
    | Tee Time | Sink your first hole | Sponsor Deal (favor) |
    | Ace | Sink a hole in one | Nothing for now (was Ice Shards; removed 2026-12-20) |
    | Big Game | Beat an enemy boss | Ball Lightning |
    | Cart Wrecker | Wreck the Golf Cart | Fireball |
    | Clean Sweep | 4+ kills with one shot | Shuriken |
    | Card Signed | Finish an 18-hole round | Blizzard |
    | Evolution | Evolve a blessing | Head Start (upgrade) |
    | Full House | Own 5 blessings in one run | Blood Trail |
    | Big Spender | Spend 100 gold in Caddie Shacks in one run | Nothing for now (was Full Bag; removed 2026-12-22) |
    | Treasure Hunter | Open 10 chests | Lucky Tee (favor) and Luck (upgrade) |
    | Elite Hunter | Defeat 25 elites | Nothing for now (was Banish; removed 2026-12-20) |
    | Birdie Watcher | Sink 25 holes under par | Combustion |
    | Trick Artist | Land 50 trick shots | Nothing for now (was Magnet Putt; removed 2026-12-20) |
    | Pinball Wizard | 10 Pinball kills | Nothing for now (was Slow-mo Swing; removed 2026-12-20) |
    | Regular | Play 10 runs | Static Trail |
    | Groundskeeper | Defeat 500 enemies | Flying Sword |
    | Royal Court | Beat all four enemy bosses | Smite |
    | Overtime | Finish the bonus holes | Crown (hat) |
    | Chip Shot | 10 Chip-ins | Rainbow (trail) |
    | Nest Egg | Bank 5000 gold in total | Gold (ball) |

    - `Core/Achievements.cs`: the catalog (`Achievement`: id, name, hint, condition, optional count and goal, `Unlock`s). An unlock is a blessing asset name, a `FavorType` or a `ShopCatalog` id; anything no achievement lists is open from the start. The pools filter on it: `BallAbilities.OfferPool` (so Head Start too), `Favors.Pool`.
    - `SaveData` is version 4: `Lifetime` totals, earned `achievements` and `unseen` ones. An older save gets its totals seeded from its run history (kills, holes, tricks, rounds, bonus rounds, gold), so earlier play counts; the user's save earns Tee Time, Card Signed, Trick Artist, Regular and Groundskeeper that way on the next clubhouse visit. `RunState` adds `BossesBeaten` and `MostBlessings`.
    - Checked after every sunk hole (lifetime plus the run so far; a "TROPHY: ACE / NEW: ICE SHARDS NEXT RUN" callout), when a run ends (`GameSession.FinishRun` -> `Achievements.CompleteRun` banks the run's totals), and when the clubhouse loads. Earned achievements are saved at once.
    - Results: if the run earned any, the results button reads NEXT and a "TROPHIES EARNED!" panel follows (`TrophyCase.ShowUnlocks`).
    - **Trophy case** (`Clubhouse/TrophyCase`, map character `A`, top-left corner): a glass cabinet of cups on the wall with a brass plate showing "5/20". Its mat opens the full list: 3 columns, earned entries in gold with the unlock's icon and a cup, locked ones as a padlock, "???", the hint, progress ("312/500") and what they unlock. NEW marks clear once it's closed. The clubhouse banner says when new trophies are waiting.
    - **Shop:** a locked item shows as a dark silhouette with a padlock, LOCKED under it, and "TO UNLOCK: ..." in the details. Anything already bought stays open. `IShopStock` gained `DetailBody` and `IsLocked`.
    - Art (generator): `Clubhouse/TrophyCase.png` and `UI/Trophies/TrophyIcons.png` (`Trophy_Cup`, `Trophy_Lock`), both in `HudArt`.
  - **My choices (change if wanted):**
    - Every achievement, condition and unlock in the table, and which 10 blessings are locked (the starting 14 keep 2-3 per element; the Volley family, Fireball, Ball Lightning and Flying Sword, is all locked).
    - What an achievement unlocks is shown even while it's locked (only its name is "???"), so players know what they're chasing.
    - An unlocked shop item still has to be bought.
    - Clubs, ball types, the Wedge and course 2 aren't built yet, so nothing unlocks them; best handicap waits for Handicap. Add them to the catalogue with 7e and course progression.
- Course progression moved to Phase 9. Handicap is still to do (see Phase 7 under "Still to do").

## Phase 8: Minimap, enemy bosses and harder enemies

Chosen on 2026-12-19. The game still felt too easy, for two reasons: **enemies die too fast** (blessings clear rooms on their own) and **enemies rarely hit the ball**. Healing stays as it is for now.

**Tuning after play-tests (2026-12-19, user's requests):**
- **Later changes (2026-12-20):** `enemyHealthScale` is now 1.5 on the prefab (it went 2, 1.7, 1.5). `bossHealthScale` is still 2.
- **All enemy and boss HP doubled:** `CourseGenerator.enemyHealthScale` 2 (room enemies and the tees and gophers bosses call in) and `bossHealthScale` 2 (every `BossHole` health, and the Golf Cart's caddie). The 7%-per-hole growth stays on top, so room enemies have x2 HP on hole 1, x3.1 on hole 9 and x4.4 on hole 18.
- **Boss camera zoomed in:** 320x180 (6x at 1080p, the same zoom as an ordinary hole; was 384x216). The view follows the ball and leans only 30% towards the arena's middle (was 50%), because seeing projectiles matters more than seeing the boss. The Range Master lost its fixed whole-arena view (480x270): it follows the ball too, free of the hole's bounds so the top wall isn't under the HUD. The finale went from 640x360 to 480x270, following the ball and leaning 40% towards its old focus. The pixel-perfect camera only zooms in whole steps, so 6x was the only step between 5x and an ordinary hole.
- **Enemies move 20% faster** (`EnemyDifficulty.MoveSpeed`): tee walks and dashes (a dash is quicker but keeps its length), gopher tunnelling and the Umbrella Caddie. Telegraphs and attack timers are unchanged, and bosses aren't affected.
- **Ball impact damage −31%:** `Player.prefab` damageMultiplier went from 13 to 9. Boss HP wasn't retuned, so watch for long boss fights.

**Also decided:**
- **Aiming stays calm.** Enemies don't speed up while the ball sits still for aiming; difficulty comes from the changes below instead.
- **The Umbrella Caddie stays**, as an enemy that counters blessings.
- **Hole 23 is a two-boss finale.**

### 8a: Minimap (done; play-tested through MCP on holes 1 and 9)

- [x] **Placement.** Top-right corner, at 6 screen px per art px like the health bar. During a run the scorecard panel (hole, par, strokes, gold) sits just below the map (`CourseHud.SetScorecardTop`).
- [x] **Scale and scrolling.** The map is drawn at 1 art px per tile, inside a frame showing a 40x26-tile window (240x156 screen px at 1080p). The window follows the ball in whole tiles and stops at the map's edges; a hole smaller than the window is centred.
- [x] **Reveal as you explore** (Isaac style):
  - A floor cell is revealed once it has been inside the camera's view. Nothing is revealed while the ball is frozen, so a hole change can't reveal cells from the last hole's camera position.
  - Rooms joined to a seen room by a fairway show as a dim grey outline with a "?" until any of their cells has been seen. Rooms are joined when a fairway (floor outside every room) touches both rooms' doorways.
  - The flag icon shows from the start. Outside the window it sticks to the frame's edge (slightly faded), so you always know which way to go. The green room gets no "?", since the flag already marks it.
- [x] **What it shows.**

  | Thing | How |
  |---|---|
  | Seen floor | Dark green; the current room a shade lighter |
  | Locked, uncleared room (once seen) | Red outline; its doorways turn red while the gates are closed |
  | Cleared room | Normal floor |
  | Ball | 2x2 white dot, blinking |
  | Cup | Flag icon |
  | Boss arena | Red outline like a locked room, plus a skull icon over its entrance once the arena is known, until the boss is beaten |
  | Side-room rewards (7b) | Done: a 7x7 mark (`Map_Reward_*`) over a known side room until its reward is collected |

- [x] **Full map.** Holding Tab shows the whole revealed hole in the middle of the screen, at the biggest whole scale up to 16 px per tile that fits 1500x820. The game doesn't pause, and the corner map hides meanwhile. `Minimap.HoldFullMap` does the same from code (play-tests, a future gamepad button).
- [x] **When it hides.** Only created during a run, so never in the clubhouse. Hidden behind choice screens, the results screen, the pause menu and the shop. Fades to 40% while a boss fight's camera is zoomed out.
- [x] **Build.** `UI/Minimap`, built at runtime into the course HUD's canvas:
  - A `Texture2D` at 1 px per tile (point filtered) in a `RawImage` that moves inside a `RectMask2D` viewport; the icons ride along as child Images placed by cell.
  - Pixels are only rewritten when cells are revealed, the ball changes room, or a room or the arena changes state (`CourseGenerator.Encounters`, `BossArena`).
  - The viewport background is opaque: the project renders in linear colour space, where even 95% alpha let the bright turf show through.
  - Art (generator): `UI/Minimap/MapFrame` (9x9, 9-sliced with a 3 px border: `write_sheet` now takes `borders`) and `UI/Minimap/MapIcons` (7x7 flag, skull and "?"), listed in the new `Resources/HudArt` sprite bank (`UI/HudArt.cs`).

### 8b: Harder enemies (done; bot-tested on holes 1, 5, 8, 10, 11, 14 and 16)

**Targets.** These replace "it feels easy" with something to measure in bot tests:
- **Rooms take longer to clear.** With 3 level-1 blessings, five tees around a resting ball currently die in about 6 s. Aim for about 12–15 s.
- **Enemies land hits.** A bot that doesn't dodge should be knocked out around holes 10–12 unless its build heals.

**Enemies die too fast:**
- [x] **Enemy HP scales every hole, not just per band.** `CourseGenerator.enemyHealthPerHole` (0.07): ×1 + 7% per hole, so 1.0 on hole 1, 1.56 on hole 9, 2.19 on hole 18 and about 2.5 on the bonus holes (`EnemyHealthMultiplierFor`). It used to step ×1 / ×1 / ×1.3 / ×1.6 / ×2. The band's `enemyHealthMultiplier` is now an extra factor on top, set to 1 in every band.
- [x] **Blessings need line of sight** (closes the Phase 5 follow-up).
  - Auto-aiming blessings ignore enemies behind walls: Thunder Strike (and its splash), Fireball, Ball Lightning (seeking and zaps), Chain Lightning jumps, Flying Sword and Boomerang. Timed blessings only count down while an enemy is in sight.
  - Blasts (Fire Explosion, Ice Nova, Halo burst, Fireball) stop at walls.
  - `AbilityUtil.HasLineOfSight` / `CanSee` raycast against the Wall layer (walls, closed gates, trees, windmills, bumpers); `EnemiesInRadius` and `NearestEnemy` take `inSight`. The ray starts 0.12 tiles along the line, so a blast set off on a wall's face still sees into the room.
- [x] **Waves arrive in groups.** 1 group for 1–2 enemies, 2 for 3–4, 3 for 5+, dealt round like cards so specials split up, 1.5 s apart (`RoomController.groupGap`). Each group gets its own dust-puff telegraph and avoids enemies already standing. A wave counts as cleared only once all its groups have spawned and died.
- [x] **New support enemy: Umbrella Caddie** (holes 4+; `Enemies/UmbrellaCaddie`, prefab `Prefabs/UmbrellaCaddie`, `EnemyKind.UmbrellaCaddie`).
  - It opens a red and white golf umbrella (0.3 s, then 0.45 s to open), and a faint dashed dome shows the 2-tile shelter.
  - Blessing projectiles fizzle when they enter the dome (`BlessingProjectile` asks `UmbrellaCaddie.BlocksProjectile`; fireballs don't explode). Every other blessing hit on an enemy under it is halved (`AbilityUtil.Damage` and `ExplosionDmg`), the caddie included.
  - It never attacks. It shuffles (1.1 u/s) towards the middle of the other enemies within 9 tiles, keeping 3 tiles from the ball.
  - 30 HP (scaled like any enemy) and any hit from the ball itself kills it (`PlayerDamage` uses `LethalDamage`). 25 XP.
  - At most one per wave, never in a wave of one. Art: `Enemies/UmbrellaCaddie` (the caddie under the umbrella: idle, walk, open, death) and `FX/UmbrellaDome`.

**Enemies rarely hit the ball:**
- [x] **Telegraphs get shorter in later bands.** `LevelSettings.telegraphMultiplier`: 1.0 / 0.9 / 0.8 / 0.7 / 0.65 by band. It applies to the tee wind-up, flag wind-ups (wind, laser, ball machine lamp) and the gopher shake.
  - The band's enemy settings reach enemies through the static `EnemyDifficulty` (Core/), set by `CourseGenerator.Generate` for each hole.
- [x] **Enemies aim ahead of the ball.** Tee dashes, ball machine volleys and the laser's aim line aim where the ball will be 0.25 s ahead (`LevelSettings.aimLead`, `EnemyDifficulty.LeadTarget`: stopped short of the first wall). From hole 10 on, tees dash twice in a row (`teeDashes`); the second dash re-aims after 60% of the wind-up.
- [x] **A rolling ball is no longer untouchable.** `PlayerDamage.Overpowers` now needs 7 u/s, 8 from hole 10 (`LevelSettings.bowlThroughSpeed`); it was 5.
- [x] **Ambushes.** From hole 4 (`LevelSettings.ambushes`), one enemy in each group (its first tee, else any but a caddie) lands 3–4 tiles from where the ball will stop (`Ball.PredictRestPosition`), after a 1 s telegraph (the dust puff repeats every 0.3 s).
- [x] **Shorter invincibility in later bands.** The ball's 1 s of invincibility after a hit drops to 0.7 s from hole 10 (`LevelSettings.ballInvincibility`, set on the ball's `DamageInvin.Duration`).

**Balance pass after the changes above.** With only the changes above, the benchmark (five tees round a resting ball, Fireball + Thunder Strike + Ball Lightning at level 1) still died in 3.9 s on hole 5. Each of those blessings alone took about 12 s (Thunder Strike 26 s), so stacked blessings add up fast. Two more changes:
- **Base enemy HP doubled** (the ball still kills them with a decent shot: it hit for speed x 20 then; it's x 13 now, see below): Tee 90 (was 45), Gopher 100 (50), Wind and Laser Flag 110 (60), Ball Machine 140 (75).
- **Blessing damage about 25% lower** (asset values, so the cards stay accurate): Fireball 18+5, Thunder Strike 17+4, Ball Lightning 7+2, Chain Lightning 12+3, Fire Explosion 15+4, Ice Nova 12+4, Ice Shards 8+2, Frost Trail 3+1, Infernal Spinner 8+3, Sanctuary 6+2, Blood Spikes 9+2, Halo burst 11+3, Boomerang 9+2, Flying Sword 11+2, Shuriken 8+2.
- `parPerEnemy` by band: 0.7 / 0.75 / 0.85 / 0.95 / 1.0 (was 0.7 / 0.7 / 0.8 / 0.9 / 0.9 for holes 1–3 / 4–9 / 10–15 / 16–18 / bonus).

**Ball damage cut 35% (user's call, 2026-12-19, after 7a).** `PlayerDamage.damageMultiplier` on `Player.prefab` went from 20 to 13, so a full shot hits for about 130–180 (was 200–280). This also means a slower ball wins fewer touches (`Overpowers` compares this damage with the enemy's HP), and boss fights take more ball hits. Boss HP wasn't changed; re-check the bosses in play-tests.

**Par from rooms and enemies (user's call, 2026-12-19).** Par was far too low for real play.
- It is now `LevelSettings.ParFor`: parBase + parPerRoom × (route rooms − 1) + parPerEnemy × (enemies in the locked rooms on the route), rounded. There's no cap (`maxPar` is gone), and the count is kept in `LevelLayout.RouteEnemies`.
- Values: parBase 2, parPerRoom 1 (was 0.8), parPerEnemy by band 1.5 / 1.6 / 1.7 / 1.8 / 1.9 (was 0.7 / 0.75 / 0.85 / 0.95 / 1.0).
- Boss holes' extraPar ×1.5, because the ball damage cut means more hits: 8 / 9 / 12 / 12 / 14 / 18, and 18 for the hole-23 finale.
- Sampled over 4 seeds, an 18-hole round is now par 491–552 (hole 1: 4–26, hole 17: 33–42).
- A 2.4–2.6 per-enemy rate for late holes was tried first. It gave par 53 on hole 17, too steep once 5 levelled blessings do much of the killing.
- Re-check par against real stroke counts.

**Results.**

| Benchmark (five tees, three level-1 blessings, resting ball) | Hole 1 | Hole 5 | Hole 10 | Hole 16 |
|---|---|---|---|---|
| Tee HP | 90 | 115 | 147 | 185 |
| Time to kill all five | 6.7 s | 11.8 s | 18.3 s | 22.4 s |
| HP the ball lost | 48 | 92 | 83 | 120 |

A no-dodge bot (same three blessings, always picking the first level-up card, no favors, 100 HP at the start) fighting every locked room on holes 5, 8, 11 and 14: rooms took 8–18 s and cost 0–37 HP, and it was knocked out on hole 11. An Umbrella Caddie turned up on hole 5.

- [x] *(Follow-up)* Play-test by hand over a full run: whether the early holes now feel slow, whether par and gold still fit (the bands' `parPerEnemy` was only nudged), and whether boss fights need retuning (summoned tees now have 90 base HP, and blessings hit the bosses 25% softer).

### 8c: Enemy bosses

**The Range Master was removed on 2026-12-20 (user's call).** Four enemy bosses remain, so holes 3-15 deal all of them and the hole 23 finale is two rematches. Notes below that mention the Range Master, or five bosses, are from before that. Later tuning of each boss is under "Hand play-test pass".

**Schedule.** A boss every 3 holes:

| Hole | Boss |
|---|---|
| 3 | One of Tee Rex, Gopher Queen or The Windsock (built from enemies you've already met) |
| 6 | Any enemy boss not yet fought this run |
| 9 | Golf Cart (unchanged) |
| 12 | Any enemy boss not yet fought |
| 15 | Any enemy boss not yet fought |
| 18 | Golf Cart, hard (unchanged) |
| 23 | Finale: two enemy bosses at once in a 24x14 arena, each at 60% HP |

- Bonus holes 19–22 have no boss. No boss repeats within a run before hole 23. Later courses (7d) get their own boss rosters.

**Format.** Each boss works like the Golf Cart:
- Its arena replaces the green.
- The gates close, the camera zooms out, and the cup appears once the boss is beaten.
- Any fast ball hit damages it.
- It takes no damage while changing phase.
- Bosses can't be frozen solid, and Winter blessings slow them to no less than 35%.
- Every boss has 3 phases, at 100–67%, 67–33% and below 33% HP, shown as notches on `BossBar`.

**Starting numbers.** The Golf Cart on hole 9 has 1800 HP. All boss damage is scaled by the band's `enemyDamageMultiplier`.

| Hole | HP | Extra par | Gold | XP | Also |
|---|---|---|---|---|---|
| 3 | 900 | +5 | 8 | 100 | +30 HP and a chest (7b) |
| 6 | 1300 | +6 | 10 | 130 | +30 HP and a chest |
| 12 | 2000 | +8 | 14 | 180 | +30 HP and a chest |
| 15 | 2300 | +9 | 16 | 200 | +30 HP and a chest |

**Framework work** (done; bot-tested with Tee Rex on hole 3 and the Golf Cart on hole 9):
- [x] `BossHole` has a boss `pool` (`BossKind`), plus `gold` and `experience` per hole (they used to be fixed on `HoleManager` and `GolfCart`).
  - A pool of one is fixed: the Golf Cart on 9 and 18.
  - A bigger pool deals a random boss that is built (`BossCatalog.IsBuilt`) and not yet dealt this run (`RunState.BossDealt`). If none is left, the hole is an ordinary one.
  - All five enemy bosses are built, so holes 3-15 deal from all of them with no repeats (The Lighthouse and The Range Master only from hole 6: hole 3's pool is the bosses built from enemies already met). The Tee Rex-only version was checked over 3 sampled runs.
- [x] `BossBase` (Boss/) holds what every boss shares: health, the three phases, phase-change immunity, the 35% slow floor for Winter blessings, the defeat (`DeathSequence`, then `CompleteDefeat` gives the XP), and the banner texts (`DisplayName`, `PhaseBanner`, `DefeatTitle`). `GolfCart` now runs on it with unchanged behaviour (bot: wrecked in 54 s, 29 shots).
  - `BossRoom` builds any boss through `BossCatalog.Create` from a `BossContext` (arena, prop root, tee prefab, HP, XP). `HoleManager` takes the banners from the boss and the gold from the room.
- [x] Arena variants as text maps (`Generation/BossArenas.cs`, `ArenaMap`): `#` wall, `.` floor, `s` sand, `P` pillar, `o` burrow, `C` cup. `BspGenerator.GenerateWithArena` takes the map. `Standard` (the 20x12 room with corner bunkers) `Burrows` (the Gopher Queen's: 20x12 open turf with 6 burrows in a ring round the middle) and `Pillars` (The Lighthouse's: four 2x2 pillars) exist so far. Burrows are only parsed and listed (the boss builds them); pillars are built with the hole (`ArenaPillar`). `BossCatalog.SpawnPoint` lets a boss move its spawn spot (the Gopher Queen comes out of the nearest burrow).

**The bosses:**

- [x] **Tee Rex** (from the tee; `Boss/TeeRex.cs`, bot-tested on hole 3). A 2x2-tile tee in royal purple with a tiny crown, so it stands out from the red tees it summons.
  - **Phase 1:** stalks the ball (stops 2.2 tiles short) for 1–1.8 s, then a combo of 3 dashes: a 0.6 s wind-up, then 0.35 s between dashes while it re-aims (both scaled by the band's telegraph multiplier, aiming ahead like the tees). Each dash covers 2.5 tiles at 13 u/s and tilts tip first. After a combo it's dizzy for 1.2 s.
  - **Phase 2:** combos alternate with a ground pound. A 0.3 s crouch, then 0.8 s in the air while a red-rimmed shadow marks the landing spot (it grows as Tee Rex comes down). It can't be hurt in the air. The landing sends out a shockwave ring that grows to 3 tiles in 0.45 s and hits the ball once as it passes (14 damage), then knocks loose 2 tees (max 4 alive).
  - **Phase 3:** enraged: it turns the tees' red, with steam puffs, moves 20% faster, and does 4-dash combos. Dashes leave a divot every 0.8 tiles (rough with drag x2.4, lasting 9 s, max 16).
  - **Openings** (added while play-testing): ball hits only do half damage unless it's dizzy or getting up from a stomp. Without this, a full hit (about 200) landed at any time and the fight was over in 6 hits. Blessings always hit in full.
  - **Contact:** a dash always hurts (16 damage, knocks the ball to the side); walking into it does 10 unless the ball overpowers it.
  - **Defeat:** it wobbles, its crown flies off, and it topples over; the body and crown stay as scenery. The tees it knocked loose and its divots vanish with it. Banners: TEE REX STOMPS! / STAY OFF ITS SHADOW, TEE REX IS ENRAGED! / FOUR DASHES, AND DIVOTS, TEE REX TOPPLED!
  - **Arena:** the standard one (corner bunkers).
  - **Art** (generator, in `BossArt`): `Enemies/TeeRex-Sheet` (40x40: idle, wind-up, dash, dizzy, crouch, air, land, each also as `TeeRexRage_`; 3 death frames and the corpse), `Enemies/TeeRexCrown`, `FX/LandingShadow`, `FX/Shockwave` (96x96 ring), `FX/Divot`.
  - **Bot result** (hole 3, 900 HP, perfect aim every time the ball was ready, no dodging): beaten in 26 s with 12 shots, losing 84 HP. Before the openings: 23 s and 6 hits.
- [x] *(Follow-up)* Play-test Tee Rex by hand: HP (900 on hole 3 is the plan's starting number; a perfect bot needs only 26 s), the half-damage guard, and whether 84 HP lost without dodging is too much for hole 3.
- [x] **Gopher Queen** (from the gopher; `Boss/GopherQueen.cs`, bot-tested on hole 3). A 2x2-tile gopher in a red cape with an ermine collar and a gold tiara (a pink gem, so it reads apart from Tee Rex's crown).
  - **Arena:** `Burrows`, with 6 burrows (`o`). She's underground most of the time: only her mound (with the tip of the tiara poking out) and its dirt trail show, so a sharp player can follow her.
  - **Phase 1:** whack-a-mole. She tunnels at 6 u/s to a random one of the 3 burrows nearest the ball (never the one she's in), the burrow shakes for 0.6 s, then she's up for 2 s. 0.5 s after surfacing she spits a fan of 3 dirt clods (10 damage each, 18° apart, aimed ahead like the tees). Surfacing bites the ball if it's within 1.1 tiles of the burrow (12 damage). She can only be hit while she's up.
  - **One hit per surfacing** (added while building): a ball hit makes her duck back down 0.35 s later, so each surfacing is one chance. Blessings don't send her down.
  - **Phase 2:** decoys. 2 more burrows near the ball shake with hers; she comes out of one, the others each spit out a gopher (max 3 alive). Every dive also sends a big mound after the ball (3.2 u/s, up to 3 s); it stops, shakes for 0.55 s and erupts (16 damage within 1 tile).
  - **Phase 3:** cave-in. The arena's edge ring cracks in 12 batches over 2.4 s and turns to rubble (rough, drag x2.2). She rests 0.15 s instead of 0.5 s underground, tunnels 30% faster, shakes for 0.45 s, and bites a second time 0.75 s after surfacing with a 1.6-tile lunge. Her angry (orange-eyed) poses show.
  - **Phase change:** she stays up and roars (can't be hurt), then dives at once.
  - **Defeat:** dazed with stars, the tiara flies off and lands beside the burrow (it stays as scenery), and she sinks out of sight. Her gophers and the mound go with her; the rubble stays. Banners: ROYAL DECOYS! / AND A MOUND HUNTS YOU, CAVE-IN! / THE EDGES ARE CRUMBLING, QUEEN DETHRONED!
  - **Art** (generator, in `BossArt`): `Enemies/GopherQueen-Sheet` (40x40, pivot on the burrow: Up, Spit, Bite, Hurt, Roar, each also as `GopherQueenRage_`; Mound, Rise, Dive, Dizzy, 3 death frames and the empty Burrow), `Enemies/GopherQueenTiara`, `FX/BigMound`, `FX/DirtBurst`, `FX/DirtTrail`, `FX/DirtClod` (fired as `RangeBall`s), `FX/Crumble` (cracks, rubble).
  - **Bot result** (hole 3, 900 HP, perfect aim whenever she was up and the ball was ready, no dodging): beaten in 22 s with 7 shots, losing 48 HP. A ball left still is sniped by the centre clod every surfacing (it lost 60 HP while the test was being set up).
- [x] *(Follow-up)* Play-test the Gopher Queen by hand: whether 2 s up is enough time to reach her, whether one hit per surfacing feels fair, and whether the bot's 22 s is too short. Also: the arena's top-right burrow sits under the minimap and scorecard while the camera is pulled back (the same is true for Tee Rex in that corner).
- [x] **The Windsock** (from the wind flag; `Boss/Windsock.cs`, bot-tested on hole 3). A pole on a round concrete base in the middle of the arena, with an orange and white striped sock (an angry face by the hoop) that swivels round the collar. It never moves, so the fight is about controlling the ball in wind.
  - **Wind** goes through the new `Ball.WindPush` (units/s², set every physics step, keeps the ball from snapping to a stop like a slope). Note: above about 1.25 u/s² a resting ball runs away with the wind (the settle drag can't hold it), so steady winds stay at or below 1.
  - **Phase 1:** the gust cone (22° half-angle, reaching the walls) sweeps round at 40°/s. It kicks the ball as it first catches it (+4 u/s) and pushes it while it stays inside (16 u/s² at point-blank, 35% at the far end), so a shot into the gust arrives slower and hits softer. A ball the gust has held in the last 0.8 s takes **8 damage when it hits a wall** at 2.5 u/s or more (1 s cooldown).
  - **The breath** (every 8 s, 7 s in phase 3): it breathes in for 1.8 s, pulling the ball towards it (2.6 u/s², fading out within 1.2 tiles of the pole), then hangs limp for 1 s. All other wind stops meanwhile.
  - **Openings** (like Tee Rex's): ball hits do half damage except while it breathes in or hangs limp. Blessings always hit in full.
  - **Phase 2:** a crosswind of 1 u/s² over the whole arena, from one of 8 directions; it turns every 5 s (at least 90°), and a blinking arrow above the windsock shows the new direction 1 s ahead (scaled by the band's telegraph multiplier). The sock swings round to point downwind, and the gust blows that way, so it's safest upwind. 2 small tornadoes roam (1.5 u/s, blown along a little) and fling the ball round their spin (8 damage, 9 u/s, 1.2 s cooldown each).
  - **Phase 3:** hurricane. The tornadoes are sucked into the eye. The wind carries the ball anticlockwise round the windsock, onto a 4-tile orbit, at up to 2.2 u/s: kept under the 3 u/s rolling-shot speed so the ball can always be hit again (the first version reached 3-4 u/s and the bot couldn't shoot for 7 s). A hard hit breaks free (the radial pull is capped at 3 u/s²). A branch or tee spirals in every 1.1 s (max 5, 3.5 s life, harmless while fading in or out), hitting once for 8 damage. The sock turns red, with yellow eyes.
  - **Defeat:** it flaps wildly, then the sock tears off and tumbles away on the wind; the bare pole (with a rag on the collar) stays as scenery. Tornadoes and debris go with it. Banners: CROSSWINDS! / AND TORNADOES, HURRICANE! / HIT HARD TO BREAK FREE, WINDSOCK TORN!
  - **Arena:** the standard one (corner bunkers); `BossCatalog.SpawnPoint` puts it in the middle.
  - **Art** (generator, in `BossArt`): `Enemies/Windsock-Sheet` (48x24 sock, pivot on the hoop: Blow0-3, Breath0-1, Hurt, each also as `WindsockRage_`; Limp0-1, Torn), `Enemies/WindsockPole` (Pole, PoleBare), `FX/Tornado-Sheet` (20x28), `FX/HurricaneDebris` (branch, tee), `FX/WindArrow`, plus the wind flag's streaks.
  - **Bot result** (hole 3, 900 HP, perfect full-power aim whenever the ball was ready, no dodging): beaten in 29-30 s with 10-13 shots, losing 24 HP (gust wall slams, a tornado). That's about as long as Tee Rex (26 s) but cheaper on HP (Tee Rex 84, the Gopher Queen 48).
- [x] *(Follow-up)* Play-test The Windsock by hand: whether the wind feels controllable or just annoying, the half-damage guard, the phase 2 crosswind strength (1 u/s²), and whether it hurts enough (the bot only lost 24 HP; a human who can't aim through the wind will lose more).
- [x] **The Lighthouse** (from the laser flag; `Boss/Lighthouse.cs`, bot-tested on hole 6). A red and white lighthouse on a rock in the middle of the arena; its lamp is a great angry eye. It never moves.
  - **Arena:** `Pillars` (20x12): four stone pillars round the middle, plus the standard corner bunkers. Each pillar is a **2x2 block** of `P` cells, not one cell: the beam hurts within about 0.36 tiles of its centre line, so a 1-tile pillar left almost no shadow to hide in. Pillars are `ArenaPillar` (Boss/), built by `CourseGenerator` with the hole (`BossContext.Pillars`), so they stand before the fight. They're solid (Wall layer): the ball bounces off them and the beams stop at them.
  - **Beams** come from the lamp, 2 tiles above the rock, and stop at walls, gates and pillars (never at its own rock). They reuse the laser flag's art. Any beam hurts once per 0.5 s (so crossing grid lines hit once). The rock is solid, so the ball bounces off the base; ball hits land on a slightly wider circle round it.
  - **Phase 1:** a sweep, then cooling, then an aim shot, then cooling. The sweep shows its aim line for 0.6 s and then turns all the way round at 40°/s (10 damage), starting opposite the ball. The aim shot tracks the ball (aiming ahead) for 0.5 s, locks for 0.3 s and fires for 0.45 s (14 damage).
  - **Phase 2:** two beams pointing opposite ways, sweeping 270° (they start square to the ball), then two aim shots in a row. Each new beam hit on a pillar counts: it cracks after 3 and turns to rubble (no longer solid) after 6.
  - **Phase 3:** the grid. Lines every 3 tiles across the arena at a random offset, each fired from one end, so a standing pillar shades the far side of its line. They show as 3 px aim lines for 0.9 s, then fire for 0.5 s (12 damage). Cycle: grid, aim shot, grid, cooling, a two-beam 180° sweep at 55°/s, cooling. It opens with its cooling, so the first grid's warning isn't hidden under the phase banner. The white stripes turn black and the eye red.
  - **Openings** (like the other enemy bosses; my addition): after each attack its lamp goes dark to cool down for 1.6 s (1.3 s in phase 3). Ball hits do half damage while the lamp is lit; blessings always hit in full. Without this a perfect bot just kept shooting at a target that never moves. Warnings scale with the band's telegraph multiplier.
  - **Defeat:** the lamp flickers out, the tower cracks twice, and the lamp room breaks off and tumbles down beside the rock (it stays as scenery, with the stump and the rock). Banners: TWIN BEAMS! / THE PILLARS WON'T LAST, LIGHT GRID! / FIND A DARK SQUARE, LIGHTS OUT!
  - **Art** (generator, in `BossArt`): `Enemies/Lighthouse-Sheet` (32x48, pivot on the rock: Idle, Charge, Fire, Dark, Hurt, each also as `LighthouseRage_`; Crack0-1, Stump), `Enemies/LighthouseTop`, `Obstacles/Pillar-Sheet` (32x32: whole, cracked, badly cracked, rubble), plus the laser flag's `LaserBeam_*`, `LaserAim`, `LaserHit-Sheet_*` and `HitSpark-Sheet_*`.
  - **Bot result** (hole 6, 1300 HP, perfect full-power aim whenever the ball was ready, no dodging, no hiding): beaten in 32.6 s with 17 shots, losing 90 HP (it finished on 10). An earlier run, before the phase 3 opening cooldown, was knocked out with the boss on 52 HP. Phase 3 is where it hurts: a ball sitting still is caught by every grid. This is the hardest enemy boss so far for a bot that never hides (Tee Rex lost 84 on hole 3, the Gopher Queen 48, The Windsock 24).
- [x] *(Follow-up)* Play-test The Lighthouse by hand: whether hiding behind the pillars works and reads, whether 90 HP lost by a no-dodge bot is too much for hole 6, and the half-damage guard. Also: the top-right pillar sits under the minimap and scorecard while the camera is pulled back.
- [x] **Fix: blessings couldn't see The Lighthouse** (found while building The Range Master). Line of sight (`AbilityUtil.CanSee`) aimed at an enemy's centre, where The Lighthouse's solid rock stands, so auto-aimed blessings and blasts never hit it. It now aims at the nearest point of the enemy's own collider; pillars and walls still block it (checked from behind all four pillars). The Range Master's solid cabinet would have had the same problem. Its bot tests had no blessings, so its numbers stand, but The Lighthouse will now go down faster for a player with blessings.

- [x] **The hole 23 finale** (bot-tested with three pairs). Two enemy bosses at once in a 24x14 arena, each on 1680 HP (60% of a lone hole-23 boss's 2800). +12 par, 30 gold, 300 XP shared out (150 each).
  - **The pair** (the user's choice): the one enemy boss not met this run (holes 3-15 deal four of the five), plus a rematch with one that was. `BossHole.bosses = 2` (prefab entry for hole 23), `CourseGenerator.PickFinale`.
  - **When one falls** (the user's choice): the other enrages straight to phase 3 (`BossBase.Enrage`: the usual phase-change pause, unhurt, no healing). Banner: its defeat title / `<SURVIVOR> IS ENRAGED!` (or `FIGHTS ON` if it was already in phase 3), then the survivor's own phase 3 banner. The arena is won (FINALE WON!) once both are down.
  - **The arena** (`BossArenas.Finale`, built per pair): the corner bunkers. A boss that stands still (The Windsock, The Lighthouse, The Range Master's track) gets the middle; two of them get a side each, 10 tiles apart, The Range Master or else The Lighthouse on the right, away from the door (`BossContext.Anchor`). The Lighthouse gets its four 2x2 pillars round its spot (a tile closer in than in its own arena). The Gopher Queen gets 6 burrows by the corners and near the long walls, off the middle column where The Range Master's cabinet passes. The cup goes 4 in from the right wall, or top middle when two still bosses share the arena.
  - **Screen:** the camera pulls out to 3x (640x360: 40x22.5 tiles), 2 tiles right of the arena's middle and half a tile up, so the arena is clear of the scorecard and the boss bars. Two boss bars side by side at 5 px per art px, left to right in the order the bosses stand.
  - `BossRoom` now runs a list of bosses (`Bosses`, `Contexts`, `Finale`; events `OnBossPhase(room, boss, phase)` and the new `OnBossDown`).
  - **Bot results** (hole 23, perfect full-power aim at the nearest boss, no dodging, 3100 HP so it couldn't die; the ball starts with 140):
    | Pair | Time | Shots | HP lost | Enrage |
    |---|---|---|---|---|
    | The Lighthouse (unmet) + The Windsock | 49 s | 27 | ~170 | The Lighthouse fell; The Windsock enraged from phase 2 at 47% |
    | Gopher Queen (unmet) + The Range Master | 72 s | 36 | ~178 | The Range Master fell; the Gopher Queen enraged from phase 2 |
    | Tee Rex (unmet) + Gopher Queen | 75 s | 40 | ~430 | Tee Rex fell; the Gopher Queen enraged from phase 1 at 68% |
- [x] *(Follow-up)* Play-test the finale by hand. The two bosses that move about (Tee Rex + Gopher Queen) hit about 2.5 times as hard as the other pairs for a no-dodge bot, because both chase the ball: consider less HP for that pair, or a longer enrage pause. Also check the 3x camera (sprites are small) and the boss bars at 1920x1080 (the play-tests ran in an odd-sized Game view).

**Art (generator):** sprite sheets for the 5 bosses (idle, attack, hurt, defeat), dirt trail and mound, shockwave ring, tornado, the lighthouse beam (reusing the laser's 1 px cross-sections), arena props (burrow, pillar plus its cracked frames, the rail), and skull and minimap icons.

## Phase 9: Courses (framework and Forest pass)

Asked for on 2026-12-19, as the next step after 7d's achievements. The user wants:
- **Course 2 to be a winter, ice-themed course**, with new enemies that suit it and new bosses on top of them.
- **More obstacles in the Forest**, which can feel bare.
- **Obstacles that are specific to each hole**, so holes stop blurring into one another.

This phase takes over **course progression** from 7d. Handicap stays in 7d and gets per-course bests from 9a.

The Glacier (9c-9g) is designed but not built: see "Still to do".

### 9a: Course framework (built 2026-12-20)

The goal is to move everything the Forest hard-codes into a course asset, with no change to how the Forest plays.

**What was built:**
- `Generation/CourseDefinition.cs`: the `CourseDefinition` asset (`CourseTiles`, `CourseObstacleArt`, `CourseEnemy[]`, bands, boss holes, hole cards, multipliers) and the `Courses` catalog (`All` by bay, `Default`, `Find`, `ForBay`, `IsUnlocked`). `Resources/Courses/Forest.asset` holds the values that were on the CourseGenerator prefab (removed from it) and the hole cards that were `HoleCards.Forest` (removed).
- `CourseGenerator` loads the run's course in `Awake` (`GameSession.ActiveCourse`, else `Courses.Default`: the clubhouse and test runs). Waves roll specials in `EnemyKind` order from the course's enemy table, so a new course's enemies need no generator code. Obstacle art comes from the course; the 9b obstacles, decals and furniture look their sprites up in the course's art bank (`obstacleArt.bank`, the Forest uses `CourseArt.asset`).
- The global tuning stays on the generator prefab: `enemyHealthPerHole`, `enemyHealthScale` (1.5) and `bossHealthScale` (2). The course's multipliers go on top.
- **Check passed:** the same seeds build the same 2,530 Forest holes (seeds 1-110, holes 1-23) before and after the move. Every hole's layout, par, card, obstacles, tilemaps, props, waves, elites, rewards and boss setup hash the same (`Tools/Dev/GenHashCheck.cs`).
- `GameSession.ActiveCourse` and `RunState.Course` are the `CourseDefinition`; `CourseInfo` is gone. The run history keeps the course's `id` (still "Forest", so old records match). The results screen's subtitle starts with the course name.
- `SaveData` version 5: `courses` (unlocked ids), `newCourses` (not yet shown), `CourseBest.fastestRound` and `RunRecord.roundSeconds`. `RunState.PlaySeconds` counts scaled time while a hole is live (choice screens and the pause menu don't count). The scoreboard has a FASTEST column.
- The clubhouse builds bay N from the course whose `bay` is N. A bay with no course built yet reads ??? / LOCKED, as before. A course unlocked since the last visit starts with its gate shut; after the fade-in a "NEW COURSE!" banner shows and the gate lowers.

**Changed from the design:**
- **Unlocks:** a course names the course it unlocks (`unlocks`; the Forest's is "Glacier"), instead of the course holding the achievement that unlocks it. Finishing hole 18 adds that id to the save. 9g still adds the Glacier's achievements; they just don't gate it.
- **No Glacier.asset yet:** it comes with 9c. Until then the save can hold "Glacier" as unlocked (the user's save does, from its finished Forest round), and bay 2 stays shut. Bay 2 opens with the banner on the first visit after the asset exists.
- **No tagline** on the bay sign: the sign has room for the name and the difficulty only.
- **Bests per course** already existed (version 3); version 5 adds the fastest round. Best handicap waits for Handicap (7d).

**Also in 9a:**

- [x] **Flags.** `EnemyKind` gains the six Glacier enemies. `ObstacleKind` gains the 6 new Forest and 10 Glacier obstacles below. That makes 25 flags in an int, so both still fit.

**Course difficulty:**

| | Forest | Glacier |
|---|---|---|
| Enemy HP | ×1 | ×1.3 |
| Enemy damage | ×1 | ×1.2 |
| Elite chance | +0 | +5% |
| Gold | ×1 | ×1.5 |
| XP | ×1 | ×1.15 (so builds keep up) |

These stack on the bands and the 7% per hole growth, like `enemyHealthScale`.

### 9b: Forest pass: more obstacles and signature holes (built)

Built first, before 9a, at the user's request (2026-12-19).

The Forest felt bare for three reasons:
- About 1.2 obstacles per hole on holes 1-3, and 4 later.
- Fairways with nothing on them.
- No decoration at all between the walls.

Three changes fix that: dressing, six new obstacles, and a hole card for every hole.

**1. Dressing** (no effect on play):
- [x] Decals on a tilemap (`CourseGenerator.PaintDecals`), seeded on their own generator so they never shift the layout:
  - About 6 per room and 1 per 6 fairway tiles between rooms, half as many in a boss arena.
  - Never on obstacles, hazards, the tee box, the putting green or a doorway.
  - Ten kinds: three sorts of flowers, clover, two kinds of fallen leaves, pebbles, a fern, toadstools and a twig. Now and then a broken tee as an easter egg.
- [x] **Wall furniture** (`ObstacleKind.Furniture`, planned last by `ObstaclePlanner.PlanFurniture`), in about every other room except the green:
  - Benches and ball washers stand against top walls (where the 3/4 view shows them leaning on the wall). Yardage posts and bins go along any wall.
  - Solid, and counted by the reach check.
- [x] A **hole sign** beside the tee box on every carded hole: "HOLE 7  PAR 9 / MUSHROOM HOLLOW" on a wooden board, in the HUD font (`CourseGenerator.SignFont`, handed over by HoleManager).
- [x] Edges, on their own tilemap (`PaintEdges`):
  - Earth banks with a foam line wherever water or a creek meets dry turf (closes the Phase 4 nit).
  - A turf lip round every bunker.
  - A soft shadow on the turf under each top wall.

**2. Six new Forest obstacles** (scripts in `Obstacles/`; art from the generator's Phase 9b section, looked up by name in `Resources/CourseArt`):

| Obstacle | Behaviour as built | Where |
|---|---|---|
| **Hollow log** (`HollowLog`) | 4x1. Its two sides are solid and its ends are open. The log is drawn over the ball, which hides it while inside. | Fairways, hazard rooms; holes 4+ |
| **Rotten log** (`RottenLog`) | 3x1 solid cover. A ball hit at 8 u/s or more cracks it, and the second crack breaks it into flat splinters the ball rolls over. Enemies path through the gap at their next probe. | Combat rooms (as cover), hazard rooms; holes 1+ |
| **Creek** | 2 wide and 5-9 long, flowing one way. It pushes the ball 6 u/s² downstream (1.7× a slope) with ×1.3 drag. Half of creeks end in a 4x2 pond (normal water penalty); the rest end in a drain grate onto open turf. A plank footbridge crosses the middle with no push. | Hazard rooms, fairways; holes 4+ |
| **Beehive** (`Beehive`, `BeeSwarm`) | A tree with a hive. A hit at 5 u/s or more drops the hive, and a swarm flies (over walls) after the nearest enemy within 4 tiles, else the ball, for 4 s. Every 0.5 s it stings: 6 × the hole's enemy HP multiplier to enemies, 4 to the ball. The hive grows back after 20 s. | Combat and hazard rooms; holes 10+ (earlier on cards) |
| **Bounce mushrooms** (`Mushroom` on a `Bumper`) | Clusters of 2-3 caps (a triangle or a diagonal pair). Kick ×1.35 (max 17 u/s), and spores daze enemies within 1.2 tiles for 1 s (`EnemyStatus.Daze`: stopped like a freeze, tinted yellow-green; bosses are immune). They count for Pinball trick shots. | Hazard rooms, combat rooms (as cover); holes 1+ |
| **Rabbit warren** (`Warren`) | Two burrows at least 6 tiles apart in one room. The ball drops in (`Ball.Burrow`: hidden and out of play) and pops out of the other 0.4 s later with the same velocity (at least 2.5 u/s). The pair then rests for 1 s. The camera glides rather than snaps (`Ball.IsWarping`). | Hazard rooms; holes 10+ (earlier on cards) |

- [x] All go through `ObstaclePlanner` with the old reach and doorway rules. Logs count as solid there, so no hole depends on breaking one or rolling through one.
- [x] **Density** (bands in the CourseGenerator prefab; fairway chances unchanged at 0.65 / 0.75 / 0.75 / 0.8 / 0.85):

  | Band | Hazard features | Cover chance | Max cover |
  |---|---|---|---|
  | Holes 1+ | 2-3 (unchanged) | 0.35 → 0.5 | 1 → 2 |
  | 4+ | 2-3 → 3-4 | 0.4 → 0.6 | 1 → 2 |
  | 10+ | 2-3 → 3-4 | 0.4 → 0.6 | 1 → 2 |
  | 16+ | 2-3 → 3-4 | 0.45 → 0.65 | 1 → 2 |
  | 19+ | 2-3 → 3-5 | 0.5 → 0.7 | 1 → 2 |

  A second piece of cover rolls at half the cover chance (`LevelSettings.maxCombatDecor`). Most of the extra density comes from the new kinds, the set pieces and the furniture.
- [x] **More cover in fight rooms** (2026-12-20, after the user's play-test: more to dodge enemies behind). The cover chance is gone. Each band now sets a min-max count (`LevelSettings.minCombatDecor` / `maxCombatDecor`): 2-3 from hole 1, 2-4 from 4, 3-4 from 10, 3-5 from 16 and 19.
  - Smaller rooms get fewer: one piece per 12 tiles inside the room (`ObstaclePlanner.TilesPerCover`), at least one.
  - Fight rooms now favour solid cover that blocks charges and shots: trees, bushes and rotten logs weigh 4, mushrooms 2, bumpers 1.
  - Tested over 300 layouts per band. Fight rooms average 2.3 pieces of cover on holes 1-3, rising to about 2.8 from hole 16 (it was 0.5-0.9), and small rooms about 1.8. Every room keeps space to spawn enemies, and the reach check still guarantees every hole can be finished.
- [x] **Fix found in testing:** a water respawn could land in a creek, whose current carried the ball straight back into the pond. Creeks now never count as a safe spot (`Ball.RespawnPosition` / `IsUnsafeAt`).
- [x] **Tested over 2,560 generated holes** (160 per carded hole, through `execute_code`): everything reachable, nothing on or next to a doorway, nothing in the tee or green rooms apart from the moat.

  | Holes | Obstacles per hole before | Now (not counting furniture) |
  |---|---|---|
  | 1 | about 1.2 | about 3.3 |
  | 2-14 | 1.2-4 | 4.6-7 |
  | 16-22 | 7-11 | 9.6-13 |

  Furniture adds another 1.5 pieces per hole early, rising to about 6 late.

- [x] **Tested in Play mode:**
  - The warren tunnelled the ball 6 tiles at the same speed.
  - Two hard hits broke a rotten log.
  - The ball rolled through a hollow log end to end.
  - A creek carried a resting ball into its pond, and after the fix it respawned on dry ground once.
  - A beehive's swarm came out and stung the ball twice.
  - Mushroom spores dazed a tee for about 1 s.
  - Island Green is a true island in 300/300 test holes: with the bridge blocked, the cup can't be reached.
  - The tee sign, Mill Pond, Babbling Brook and the banks were checked in screenshots.

**3. Hole cards** (what makes obstacles hole specific):

- [x] `Generation/HoleCards.cs`: a `HoleCard` (name, `SetPiece`, favoured kinds at ×3 weight, an enemy bias, a tint) for every Forest hole except the boss holes. It's a code table for now; 9a moves it into the course asset.
- [x] The name shows in the hole intro banner ("HOLE 7/18 / MUSHROOM HOLLOW   PAR 9") and on the tee sign.
- [x] `ObstaclePlanner.ChooseSetPieceRoom` picks the biggest route room (the green for Island Green). CourseGenerator keeps fights out of that room, and the planner builds the set piece there first, with more attempts per part.
  - Mill Pond builds a big pond with a footbridge.
  - Island Green builds a water ring round the cup, out to the walls, with one bridge towards the entrance.
  - Babbling Brook adds creeks in up to two more rooms without fights.
  - Groundskeeper's Yard adds two ball washers.
- [x] Rabbit Run's bias makes specials 1.5× as likely, and half of them are gophers.
- [x] Deep Woods tints the turf darker.
- [x] Layouts stay random per run; the names and set pieces don't.
- How often every part of a set piece fits: 80-100% on most holes. Exceptions: Mushroom Hollow 16%, Ricochet 30% and The Gauntlet 43%; their 3x3 clusters crowd one room. Every hole always gets part of its set piece.

**Dropped or changed from the design (change if wanted):**
- Fire blasts don't crack rotten logs. Only ball hits do, because blasts only look for enemies.
- Enemies don't wade slower in creeks, because enemy movement doesn't read surfaces.
- No lost-ball decal: in play it looked like the real ball.
- Beehives and warrens unlock with the holes 10+ band (no band starts at 7); hole cards bring them in on holes 2 and 5.
- Bee damage to enemies grows with enemy HP, so the swarm stays worth aiming late on. It was 4, flat, in the design.

**My choices (change if wanted):** every number in the tables above, the decal and furniture density, the set-piece parts of each card, and sorting the hollow log over the ball.

**Forest hole cards:**

| Hole | Name | Set piece | Favoured |
|---|---|---|---|
| 1 | Opening Drive | A tree-lined fairway with a bunker pair | Sand, trees |
| 2 | The Copse | A grove of tree clusters with one beehive (early) | Trees, bushes |
| 4 | Mill Pond | A pond room crossed by a footbridge | Water, creek |
| 5 | Rabbit Run | Two warren pairs, gophers more likely | Warrens |
| 7 | Mushroom Hollow | A room of bounce mushrooms and bumpers (pinball) | Mushrooms, bumpers |
| 8 | Timber Yard | Rotten logs as walls, with a hollow-log shortcut | Logs |
| 10 | The Old Mill | A windmill fed by a creek | Windmill, creek |
| 11 | Sprinkler Lawn | A grid of sprinklers on a slope | Sprinklers, slopes |
| 13 | Babbling Brook | One creek that crosses the hole 2-3 times, with footbridges | Creek, water |
| 14 | Groundskeeper's Yard | A shed with one mower lane (early) and ball washers | Mower, slopes |
| 16 | Hive Grove | Beehives in a bush maze | Beehives, bushes |
| 17 | The Gauntlet | Slopes running into water, with bumpers to save you | Slopes, water, bumpers |
| 19 | Island Green | The green room ringed by water, with one bridge | Water |
| 20 | Ricochet | Bumpers and mushrooms everywhere | Bumpers, mushrooms |
| 21 | Deep Woods | Dense trees, a darker tint | Trees, beehives |
| 22 | Long Haul | The largest map, with a creek and a mill | Creek, windmill |
| 3, 6, 9, 12, 15, 18, 23 | (boss holes) | The arena | – |

## Phase 10: New Forest enemies

Asked for on 2026-12-20: six new enemies for the Forest (course 1), picked by the user from a longer list; the Tee Totem was dropped on 2026-12-22, which leaves five. They're built to ask for things the current six don't: hitting from behind, not standing still, killing in a set order, and racing the clock. Glacier Links keeps its own roster (15b).

**Tasks**
- [x] Hand-check what's left from 7b (2026-12-22, user: fine): the Swift and Leech traits, the Volatile blast's damage, the shack between holes, and balance (elite chance, reward weights, shack prices).
- [x] **Angry Goose** (2026-12-22). `Enemies/AngryGoose`, on every band and featured on Opening Drive. The pair takes two places in a wave, and arrives in the same spawn group. It can be any elite except a Splitter.
- [x] **The Marshal** (2026-12-22). `Enemies/Marshal`, from hole 10 and featured on Long Haul. The +2 cap is counted by its `RoomController`. Each marshal's ring starts when it appears, not when the room locks. Freezing it stops its watch and a chill slows it. It never ambushes. It shares its steering with the Umbrella Caddie (`EnemyNav.Steer`).
- [x] **Rake Knight** (2026-12-22). `Enemies/RakeKnight`, from hole 4 and featured on Groundskeeper's Yard. The guard is its own component, `Enemies/FrontGuard`, for the Snowplow (15c) to share; a blocked ball keeps 80% of its speed. He only sweeps when the ball is in reach, and can't turn while he winds up. Any elite except a Splitter or Shielded.
- [x] **Magpie** (2026-12-22). `Enemies/Magpie`, from hole 4 and featured on Timber Yard (the Copse is hole 2, too early for it). `Ball.StartCarry`, `CarryTo` and `Drop` move the ball. While it's carried nothing can hurt it, but blessings keep firing. Bump, Stop, freezing or killing the bird frees it. A missed swoop also leaves the bird low, taking ×2 damage, for 1 s. Any elite except a Splitter or Leech. Hand play-tested 2026-12-22: fine.
- [x] **Robo-Mower** (2026-12-22). `Enemies/RoboMower`, from hole 10 and featured on Groundskeeper's Yard along with the Rake Knight (a hole card can now favour several enemies). `RoomController.MowPath` finds its way from corner to corner, round bunkers, water and anything solid; if something blocks it, it turns back. The blades are a `ContactHazard`, and its front has a `FrontGuard` (90°), so a ball that hits the blades never hurts it. Freezing it stops both. The short grass is `Enemies/MownGrass`, whose ×0.6 multiplies whatever drag is already there. Any elite except a Splitter, Leech or Shielded.
- [x] **Trophy case layout** (2026-12-22): pages of 18 at full size, turned with A/D, the arrow keys or the buttons. New pages appear as achievements are added.
- [x] **Shop remodel** (2026-12-22): the clubhouse pro shop is now a market stall (`pro_shop()` in the art generator) with real stock on show: three hats on the shelf and five balls on the counter.
- [x] The two achievements below (2026-12-22). Older saves start at 0. Each puts a cosmetic on sale for 1000 gold: the Goose hat and the Stopwatch ball.
- [x] Benchmark and par checks (2026-12-22, results below).
- [x] Hand play-test of all five (2026-12-22, user: fine).

**Shared rules:**
- HP is given with the Tee at 90; the Tee's prefab has 65, so prefabs get 65/90 of the table's number. Every number goes through the usual scaling: `enemyHealthScale`, the per-hole growth, and the band's damage and telegraph multipliers.
- Each enemy gets a prefab, art from the generator, an `EnemyKind` flag (1 << 6 to 1 << 11; the Glacier's follow from 1 << 12), band settings and line of sight. They follow the 8b rules: spawn groups, ambushes, aim lead and telegraph multipliers.
- Elite traits apply as usual, except that The Marshal can't be an elite, and a Rake Knight can't be Shielded (he'd be blocked from every side).

| Enemy | From hole | HP (Tee = 90) | What it does | How to beat it |
|---|---|---|---|---|
| **Angry Goose** | 1 (spawns as a pair, one pair per wave) | 60 each | Honks for 0.5 s (the telegraph), then charges in a straight line at 9 u/s for up to 5 tiles (10 damage). It keeps flapping after the ball at 4 u/s for 2 s, then waddles for 1 s and honks again. It hurts the ball at most once per attack, and never while honking or waddling. When one goose of a pair dies, the other gets angry: +30% speed and a shorter honk. | Side-step the charge, then hit it while it waddles. Kill both close together so neither gets angry. |
| **Rake Knight** | 4 (special, max 1 per wave) | 160 | A groundskeeper holding his rake like a shield. **Hits from the front 120° bounce off** (sparks, as off a Shielded elite); blessings do full damage from any side. Turns towards the ball at 90°/s and walks at 1.5 u/s. Every 2 s it sweeps the rake through a 1.2-tile cone in front (0.5 s wind-up, 12 damage). | Bank shots into its back, or roll past and hit it while it turns. Blessings ignore the guard. |
| **Magpie** | 4 (special, max 1 per wave) | 50 | Flies over walls and hazards. Circles **high**, out of reach of the ball (blessings that aim can still hit it), with its shadow on the ground. If the ball has sat still for 1 s, it swoops: the shadow grows for 0.6 s, then it **grabs the ball** and carries it 3-4 tiles in 1 s before dropping it. It prefers to drop the ball in sand or among enemies, never in water. While carrying, and for 1 s after the drop, it flies low and slowly and takes ×2 damage. A ball in flight can bat it down when it dips low every 4 s. | Don't sit still. Shoot again quickly, or punish it after the drop. Bump or Stop used mid-carry breaks the ball free. |
| **Robo-Mower** | 10 (special, max 1 per wave) | 140 | A small robot mower that drives laps of the room at 3 u/s. Its **front blades** deal 10 and shove the ball aside, even when the ball is fast enough to bowl through anything else. Behind it, a strip of short grass lasts 6 s, where the ball rolls faster (drag ×0.6). Unlike the runaway mower obstacle, it can be killed and gives XP. | Hit it from the side or back. Use its strips for long shots. |
| **The Marshal** | 10 (max 1 per wave, route rooms only) | 120 | A course marshal with a whistle and a stopwatch. It keeps its distance like the Umbrella Caddie and never attacks. It blows the whistle as it arrives, and a 15 s ring fills round it. When the ring fills, the banner reads **SLOW PLAY! +1 STROKE**, a stroke is added and the ring starts again (at most +2 per room). Killing it before its first penalty whistle pays +3 gold ("PACE OF PLAY"). | Make it the first target. Blessings that aim for you reach it. |

**Where they show up:**
- Band unlocks: the Goose from hole 1, the Rake Knight and Magpie from 4, the Robo-Mower and The Marshal from 10.
- Hole-card biases (9b), so some holes feature them:
  - Timber Yard: the Magpie.
  - Groundskeeper's Yard: the Robo-Mower and the Rake Knight.
  - Long Haul: The Marshal.
  - Opening Drive: the Goose.
- Holes 16+ and the bonus holes mix all five.

**Checks:**
- [x] **Fight length** (2026-12-22, `Tools/Dev/RoomBench.cs`). A bot fought 14 real rooms per hole with three level-1 blessings and no elites. "Before" is the mix from before Phase 10: mostly tees, in bigger waves.

| Seconds per room | Hole 1 | Hole 5 | Hole 10 | Hole 16 |
|---|---|---|---|---|
| Before Phase 10 | 23.0 | 21.3 | 27.1 | 37.4 |
| Now | 25.1 (+9%) | 29.7 (+39%) | 38.7 (+43%) | 44.5 (+19%) |
| Now, without the five new enemies | - | 30.7 | 42.2 | 56.3 |
| Now, with 20% less enemy HP | - | 25.0 | 33.7 | 41.3 |
| Now, with one enemy fewer per wave | - | 25.9 | 29.9 | 44.9 |

  The new enemies pass: rooms are about 13% quicker with them than without. The slowdown comes from taking tees out of rooms, because what replaced them is tougher. That misses the 10% aim on holes 5, 10 and 16.
- [x] **Decide:** keep the longer fights, or cut enemy HP on holes 4+. A 20% cut still leaves them 10-25% longer than before.
- [x] **Par** (2026-12-22, retuned after a full round that finished 192 under). Two causes: side rooms never counted, and 1.5 shots per enemy was far too many late on.
  - A side room now adds its own enemies to par when it locks ("PAR +9" on the banner and scorecard).
  - `parPerEnemy` by band: 1.5 (holes 1-3), 1.25 (4-9), 0.9 (10-15), 0.8 (16+).
  - Boss par: hole 3 is 16 (was 8), 6 is 12 (9), 9 stays 12, 12 is 10 (12), 15 is 10 (14), 18 is 12 (18).
  - That round (349 shots) would have been at least 83 under, and more with its side rooms counted. Check again after the evolution remakes (Phase 12).
- [x] **Blessing pace** (2026-12-22): each level now needs 17.5% more XP than the last (was 10%). That round had all 5 blessings evolved by hole 15; the same XP now reaches about level 20 at hole 18 instead of 29. Check again when relics replace the chest cards (Phase 13), which slows it further.
- [x] A hand play-test of The Marshal in particular: is it fun or annoying?

**Achievements** (they unlock cosmetics):

| Achievement | How |
|---|---|
| Goose Chase | Defeat 50 geese (unlocks the Goose hat) |
| Pace of Play | Kill 10 Marshals before they whistle (unlocks the Stopwatch ball) |

**My choices (change if wanted):**
- Every number above.
- One hit per goose attack: without it, a goose sat on a resting ball and hurt it every second.
- The Magpie never dropping the ball in water.
- The Marshal's +2 cap per room.
- The Robo-Mower's blades hurting even a ball moving fast enough to bowl through.
- The hole-card biases.
- The two achievements.

## Hand play-test pass (2026-12-20, done)

What was checked by hand once Phases 5 to 9b were built, and what changed as a result. Where this differs from a phase above, this is newer.

- [x] **9b Forest pass:**
  - Obstacle density and creek push.
  - Whether hole names and set pieces read in play.
  - The set pieces that often don't fit whole: Mushroom Hollow (16%), Ricochet (30%) and The Gauntlet (43%).
- [x] **Caddie items (Space):** the clubhouse stand, the Stop item, the 5 s cooldown and the bottom-left widget.
- [x] **7c:** card rarity and blessing evolutions. Rare and Epic cards changed on 2026-12-20 to one level plus +25% / +50% damage, so builds now level up more slowly and evolutions come later.
- [x] **7d:** the upgrade board and achievements.
- [x] **8b harder enemies, over a full run:** whether early holes feel slow, whether par and gold still fit, and whether boss fights need retuning. *2026-12-20 (user):* enemy HP is 15% lower: `enemyHealthScale` 1.7 (was 2), since lowered again to 1.5. Bosses are unchanged (`bossHealthScale` still 2).
- [x] **Bosses:**
  - **Golf Cart:** HP, the par bonus, ram damage and the reward. *2026-12-20, after the user played it ("quite slow"):* it now drives at 5.2 (was 3.4), chases at 7 (was 4.6), turns at 480°/s (was 320) and rams at 20 (was 12); the red-lane rev time is unchanged. Mines every 0.85 s (was 1.5), up to 9 (was 5), dropped while chasing too. Hole 18 multiplies speeds and turning by 1.3 (was 1.15), drops mines every 0.6 s and allows up to 13 (was 7). Re-check by hand.
  - **Tee Rex:** its HP (900 on hole 3), and whether 84 HP lost without dodging is too much for hole 3. *2026-12-20 (user):* dashes go further, 4.5 tiles (was 2.5), same speed.
  - **Gopher Queen:** whether 2 s up is long enough, and whether one hit per surfacing feels fair. *2026-12-20 (user):* instead of a fan of 3 clods she spits 3 single clods straight at the ball, 0.75 s apart (0.5, 1.25, 2.0 s after surfacing); she now stays up 2.3 s (was 2) so the third goes before she dives. A ball hit still cancels the rest. *2026-12-21 (user: "attacking when stunned"):* her stars showed the whole time she was up, so she looked stunned while attacking. Now they only show once her clods are spent: she stays up 3 s (was 2.3) and is dizzy for the last 0.8 s. She can still be hit the whole time she's up.
  - **The Windsock:** whether the wind feels controllable, and how hard the phase 2 crosswind pushes. *2026-12-20 (user):* the phase 3 hurricane orbit is wider, radius 5 (was 4).
  - **The Lighthouse:** whether hiding behind the pillars reads. *2026-12-20 (user):* phase 3 is now three grids back to back, then a 3 s stun (dark, full damage), on repeat; no sweeps or aim shots in phase 3. The 2nd and 3rd grids warn for 0.75 s (the first 0.9 s) and shift their lines 1-2 tiles from the last grid's, so the ball has to move. Phase 3 opens with a 1.3 s cool-down. Pillars wear down faster, since there are more grid lines.
  - ~~**The Range Master**~~ **removed 2026-12-20 (user's call):** the script, its art (sheet, ring), its BossArt entries, its generator section, RangeBall's Hold/Linger extras and its pool slots. `BossKind` 5 stays unused. Royal Court is now "Beat all four enemy bosses".
  - **The hole 23 finale:** the Tee Rex and Gopher Queen pair hits about 2.5 times as hard as the other pairs. With four enemy bosses, holes 3-15 deal all of them, so the finale is now two rematches (it was the unmet boss plus a rematch).
- [x] **Phase 5 balance:**
  - Favors over a full run.
  - Shop prices against a full run's gold income.
  - Healing and prices under the new difficulty.
  - AoE blessings over a full run.

Small fixes and nits:

- [x] The sprinkler spray is faint, and the wind streaks may want to be brighter. *2026-12-20:* the spray is redrawn as six droplets per frame (white head, cyan tail, sky-blue underside; it was single ice/cyan pixels). The wind streaks are white with an ice tail and a soft shadow underneath. The faint streaks (sucked in, orbit, arena wind) went from 0.45-0.7 alpha to 0.65-0.85. Checked in the Windsock fight.
- [x] Check the boss camera and the boss bars at 1920x1080. *2026-12-20:* the solo fight is 320x180 (6x) and the finale is 480x270 (4x); both follow the ball as intended. The solo bar is clear of everything. The finale's left bar slid under the health bar, so the pair is now drawn at 4 px per art px (was 5) with a 40 px gap (was 48). It sits at x 524-1396 on the 1920 canvas, clear of the health bar and the minimap.
- [x] **Found in that check:** when the ball sits left of the arena, the camera's lean can put the boss under the scorecard panel. On hole 6 the Lighthouse's lamp was hidden behind it. *2026-12-20 (user: fade it):* while the scorecard covers a boss's body sprites, it fades to 25% (`CourseHud.ScorecardCoversBoss`, `BossBase.SetBodyParts` / `TryGetBodyBounds`; effects such as the cart's ram lane don't count). It fades back once the boss is clear. Checked on hole 6.

## Phase 11: New blessings and the Void element

Asked for on 2026-12-20. The user picked these from a longer list:
- Six blessings for existing elements: Cold Snap, Frostbite, Tesla Coil, Overcharge, Guardian Angel and Caltrops.
- One new element, **Void**, with four blessings.

That's 10 new blessings, 31 in all.

**Blood was removed on 2026-12-22 (user's call):** Bloodthirst, Blood Spikes and Blood Trail, along with the planned Leech Swarm. The Full House achievement stays, with no reward for now. The Leech elite trait isn't part of the element and stays.

**Pro was removed on 2026-12-22 (user's call).** This second new element (golf craft) was built in commit d9e8a65. Its three blessings, Fore!, Eagle Eye and Sweet Spot, are now relics 19-21 in Phase 13. A fourth, Backspin, had already been removed at the user's request. The achievements Scratch Golfer, Eagle Eyed and Pure Strike stay, with no reward for now.

**Tasks**
- [x] Fix `Tools/Dev/BlessingBench.cs` (2026-12-22): it takes the tee from the Forest course asset, and runs one physics step per frame, so a 60 s trial takes about 7 s.
- [x] The six existing-element blessings first, since they reuse the most (orbits, trails, wall and kill hooks, Burn-style statuses):
  - [x] Cold Snap (2026-12-22). `Abilities/Winter/ColdSnapAbility`. Unlocked by the Cold Front achievement. Still to do: a hand play-test.
    - **Changed from the design:** it triggers at 4.5 u/s (was 6, which the bot hardly ever reached), the cooldown is 1 s (was 1.5) and Avalanche does 110 (was 80).
    - **Bench** (60 s, power 0.65, dps at level 1 / 5 / evolved): Cold Snap 5.5 / 8 / 83, Fire Explosion 5 / 5 / 112. Both are far under the level 5 target of 50-80, because the bot aims at enemies, not walls.
  - [x] Frostbite (2026-12-22). `Abilities/Winter/FrostbiteAbility`. Unlocked by the Cold Front achievement. Still to do: a hand play-test.
    - **Changed from the design:** the ball's own hits chill for 4 s. Without that, it did nothing unless you owned another Winter blessing. A one-hit kill on a warm enemy doesn't shatter.
    - **Evolved:** "shatters again" is built as a second ring 0.15 s after the first, for enemies that die frozen.
    - `EnemyStatus` now clears when an enemy is enabled, not when it's disabled: tees switch off as they die, which wiped the chill before Frostbite could see it.
    - **Bench** (power 0.65, dps at level 1 / 5 / evolved): Frostbite 1 / 10 / 9, Combustion 13.5 / 11 / 8. The bot gets few kills, so on-kill blessings score low.
  - [x] Tesla Coil (2026-12-22). `Abilities/Lightning/TeslaCoil` and `TeslaCoilAbility`, built as designed. Unlocked by the Live Current achievement. Still to do: a hand play-test.
    - A beam hits each enemy at most every 0.5 s, and walls block it. The nodes themselves do no damage.
    - New shared pieces: `OrbitRing.FindTouched` (what an orbit touches), `AbilityUtil.EnemiesOnLine` and `LightningArc.Move` (a lasting bolt).
    - **Bench** (45 s, power 0.65, dps at level 1 / 5 / evolved): Tesla Coil 29 / 77 / 120, Infernal Spinner 11 / 32 / 84, Frost Orbit 6 / 18 / 32.
  - [x] Overcharge (2026-12-22). `Abilities/Lightning/OverchargeAbility`, with the charges in `StoredCharge` on the ball. Unlocked by the Live Current achievement. Still to do: a hand play-test.
    - Built as designed, but level 5 is 36 per charge (was 35), so each level adds a round 4. Capacitor deals 40 per charge, and each jump reaches 3.5 tiles.
    - **Fixed on the way:** when a blessing finished off the enemy the ball had just hit (Ice Nova could already do it), `PlayerDamage` reported the kill twice and credited it to the ball for trick shots. Now it counts once, for the blessing.
    - **Bench** (60 s, power 0.65, dps at level 1 / 5 / evolved): Overcharge 16 / 17 / 24, Shuriken 6 / 26 / 44. The bot rarely banks off a wall first. Fully charged, Capacitor does 200 round the target and 120 per jump.
  - [x] Guardian Angel (2026-12-22). `Abilities/Holy/GuardianAngelAbility`, with the spirits in `GuardianSpirits` on the ball. Unlocked by the Guardian achievement. Still to do: a hand play-test.
    - Built as designed, with a range of 7 tiles. Seraph keeps level 5's damage and pace, and each arrow hits up to 2 enemies (3 benched at 187 dps, over the target).
    - A spirit hanging over a wall fires from the ball instead, so resting against a wall doesn't waste arrows.
    - **Bench** (60 s, power 0.65, dps at level 1 / 5 / evolved): Guardian Angel 9 / 40 / 175, Flying Sword 8 / 58 / 155.
  - [x] Caltrops (2026-12-22). `Abilities/Weapon/CaltropsAbility`, with the caltrops in `CaltropTrail` on the ball. Unlocked by the Armoury achievement. Still to do: a hand play-test.
    - Stepping on a caltrop doesn't use it up. An enemy on them is hurt once a second (twice benched at 52 / 116 dps, far over the target).
    - **Changed from the design:** level 5 is 26 damage (was 25), so each level adds a round 4. Bed of Nails also hurts twice as often, the rate it benched on target with.
    - Bed of Nails survives a water respawn, and clears when a room or boss is beaten or a new hole starts.
    - New shared pieces: `EnemyStatus.Hobble` (a slow without the icy tint, which doesn't set off Frostbite), and `GroundTrail.MaxPatches` and `Scatter`.
    - **Bench** (60 s, power 0.65, dps at level 1 / 5 / evolved): Caltrops 30 / 87 / 153, about the same as Static Trail (30 / 88 / 155).
- [x] Void (2026-12-22), which adds the Mark and Pull statuses. In `Abilities/Void`.
  - A mark multiplies the damage an enemy takes, on top of its own state (`HealthController.MarkMultiplier`). The extra damage counts for the blessing that made the mark. A weaker mark never replaces a stronger one.
  - Pulls stop at walls. Bosses, and enemies that don't walk (such as Wind Flags), aren't pulled at all.
  - **Bench** (60 s, power 0.65, dps at level 1 / 5 / evolved): Gravity Well 10 / 92 / 176, Black Hole 15 / 37 / 123, Hex 4 / 11 / 17, Wormhole 0 / 2 / 7. Hex only counts the extra its marks add. The bot rarely hits walls, so Wormhole reads low. Gravity Well's level 5 is still a little over the target of 50-80.
  - [x] Gravity Well. `GravityWellAbility`, with the wells in `GravityWells` on the ball. The collapse does 20 → 48 (was 25 → 70) and Singularity 100 (was 160), because it first benched at 109 and 260 dps.
  - [x] Hex. `HexAbility`. Rare and Epic cards strengthen the mark. Doom's mark jumps up to 6 tiles.
  - [x] Wormhole. `WormholeAbility`, `RiftTears` and `Ball.TryBlink`. It triggers at 4.5 u/s (was 6, like Cold Snap). Rift Walker does 90 at the exit, and its tear does 60 dps (was 30).
    - A blink can pass through an obstacle, but never leaves the room. About 6,150 test blinks on five holes: none ended off the floor, in water, in a wall or in another room.
  - [x] Black Hole. `BlackHoleAbility`, with the vortexes in `Vortexes` on the ball. Level 5 does 20 dps (was 30). Merged vortexes stop growing at radius 3.5 and 6 s.
- [x] The unlock achievements below (2026-12-22). 31 in all, on two trophy case pages. Freezes, bank-shot kills and unhurt holes count from now on, so older saves start at 0.
- [x] The bench at level 1, level 5 and evolved, for all ten.
- A hand play-test of all ten, Wormhole above all. *(Still open: tracked in PLAN.md.)*

**Shared rules** (as for today's 21):
- Each blessing has 5 levels and evolves on its own at level 5 (7c).
- A run holds at most 5 blessings, and only one per family. `None` blessings go with anything.
- Rare and Epic cards add +25% / +50% to the blessing's damage (7c).
- Numbers below are level 1 → level 5, then evolved. They're starting points for the 7c bench (`Tools/Dev/BlessingBench.cs`), whose targets are about 10-25 dps at level 1, 50-80 at level 5 and 110-170 evolved, lower for utility.

### More for existing elements

| Blessing | Element, family | Level 1 → 5 | Evolution |
|---|---|---|---|
| **Cold Snap** | Winter, BankShot | A wall hit at 4.5 u/s or more drops icicles along that wall, 2 → 4 tiles either side of the hit. Shadows show for 0.4 s, then they hit for 15 → 45 and chill for 1.5 s. 1 s cooldown. | **Avalanche:** a snow wave rolls 5 tiles out from the wall: 110 damage and a 1 s freeze. |
| **Frostbite** | Winter, OnKill | The ball's hits chill for 4 s. A chilled or frozen enemy that dies shatters into 4 → 8 ice shards, which fly outwards for 8 → 20 damage each and chill. | **Shatter:** shards freeze for 0.8 s, and an enemy that dies frozen shatters twice. |
| **Tesla Coil** | Lightning, Orbit | Two nodes circle the ball (radius 1.4 → 1.8, 120°/s) with a crackling beam between them, through the ball. The beam deals 20 → 60 dps. | **Arc Ring:** four nodes, with the beams forming a square round the ball: 90 dps. |
| **Overcharge** | Lightning, BankShot | Each wall hit at 5 u/s or more stores a charge (up to 3 → 5, shown as sparks on the ball). The ball's next enemy hit releases every charge as a shock within 1.5 tiles: 20 → 36 per charge. Charges carry over between shots, and are lost at the end of the hole. | **Capacitor:** the shock chains on to 3 more enemies at 60%. |
| **Guardian Angel** | Holy, Volley | A small spirit follows the ball and fires a light arrow at the nearest enemy in sight every 1.2 → 0.7 s: 12 → 30 damage. | **Seraph:** three spirits, and each arrow hits up to 2 enemies. |
| **Caltrops** | Weapon, Trail | A ball moving at 3 u/s or more scatters a caltrop every 0.6 → 0.35 tiles. An enemy on one takes 10 → 26 a second and is slowed 30% for 1 s. They last 4 → 7 s, with at most 20 → 40 on the ground. | **Bed of Nails:** caltrops last until the room is cleared (at most 80), and hurt twice as often. |

### Void: gravity, marks and teleporting

Colour: violet. New status, **Marked:** the enemy takes +25% damage from everything (the ball and blessings) for 4 s, shown as a violet sigil over its head. Bosses take +15%. It's kept by `EnemyStatus` like Burn.

| Blessing | Family | Level 1 → 5 | Evolution |
|---|---|---|---|
| **Gravity Well** | Circle | Every 4 → 2.5 s a well opens under the ball (radius 2 → 3). It pulls enemies in for 1.5 s, then collapses for 20 → 48 damage and marks them. | **Singularity:** radius 4, a 3 s pull and 100 damage, and it leaves a smaller well behind, at half damage. |
| **Hex** | Strike | Every 5 → 3 s it marks the toughest enemy within 6 tiles. Its mark is stronger than the base one: +25% → +50% damage taken. | **Doom:** Hex marks two enemies, and when a marked enemy dies, the mark jumps to the nearest enemy with its time renewed. |
| **Wormhole** | BankShot | A wall hit at 4.5 u/s or more has a 25% → 50% chance to teleport the ball 2 → 4 tiles on along its path, keeping its speed. The exit must be open floor in the same room, never water or a wall. Enemies at the exit take 15 → 40. 2 s cooldown. The camera glides after the ball. | **Rift Walker:** always triggers for 90 at the exit, and leaves a tear where the ball vanished that deals 60 dps for 2 s. |
| **Black Hole** | OnKill | A kill leaves a vortex (radius 1.2 → 2) for 1.5 → 2.5 s. It pulls enemies in, deals 10 → 20 dps and marks them. | **Event Horizon:** vortexes that touch merge into a bigger one with their time added together, and it bursts for 60 when it ends. |

### Unlocks (Achievements, 7d)

Void starts locked, so it arrives as a discovery. The existing-element blessings each get an achievement too.

| Achievement | How | Unlocks |
|---|---|---|
| Into the Void | Beat 3 enemy bosses in one run | Void element: Gravity Well and Hex |
| Void Walker | Own 2 Void blessings at once | Wormhole and Black Hole |
| Cold Front | Freeze 200 enemies (lifetime) | Cold Snap and Frostbite |
| Live Current | 50 bank-shot kills | Tesla Coil and Overcharge |
| Guardian | Finish a hole without taking damage, 10 times | Guardian Angel |
| Armoury | Own 3 Weapon blessings at once | Caltrops |

- [x] **Winter stays locked until the Glacier is unlocked** (the user's call, 2026-12-23). This covers every Winter blessing, on top of any achievement it needs. Ice Pick and Absolute Zero need Winter blessings owned, so they wait too. A new save starts with 9 blessings instead of 13, and every order of picks still fills all 5 slots.

### New pieces of code

- `BlessingElement.Void` and its colour (`ChoiceScreen.Violet`) already exist. Check its element tag on cards and the results screen.
- `EnemyStatus.Mark` (the Marked status) and `EnemyStatus.Pull`, an outside pull for Gravity Well and Black Hole. Bosses resist pulls, like their floor on slows.
- A safe teleport along the ball's path for Wormhole.
- Art from the generator for every blessing, evolution, icon and effect (icons go in `Icon_<Name>` and `Icon_<Name>Evo`, as in 7c).
- New achievement counters for freezes, bank-shot kills and no-damage holes.

**Checks:**
- Every blessing on the 7c bench at level 1, level 5 and evolved.
- A hand play-test of Wormhole in particular. It changes how shots feel, not only the numbers.

**My choices (change if wanted):**
- Every number and evolution above.
- Marked at +25% (+15% on bosses).
- Wormhole never sending the ball into water.
- The unlock achievements, and Void's colour.

## Phase 12: Evolution remakes

Asked for on 2026-12-20. Most 7c evolutions are "more of the same" (two rings instead of one, twice the crystals, an extra sword). The user wants each evolution to **change how the blessing works**, not just upgrade it. The example given: Infernal Spinner's embers should evolve into a Ring of Fire that pulses outwards. The user approved the drafts below.

**Tasks** (one element at a time, playable after each)
- [x] Fire, Winter, Weapon, Lightning and Holy: all 18 remakes below (2026-12-22), with new card text and evolved icons. Live Wire stays; Power Line wasn't built.
- [x] The bench, and an in-game check of each evolution (including evolving mid-shot from level 5).
- A hand play-test of all 18. *(Still open: tracked in PLAN.md.)*

**As built, where it differs from the drafts** (my choices, change if wanted):
- **Ring of Fire** does 60, plus burn. **Wildfire** also lets the ball's own hits set enemies alight, so it can start without another fire blessing.
- **Powder Trail** and **Judgement** go off when the ball stops *or* on the next shot, because rolling shots mean it often never stops.
- **Molten Walls:** any enemy touching a hot wall burns, not only ones that dash, slide or get knocked into it.
- **Black Ice:** the ball only slides further on ice older than 0.75 s, so its own fresh trail doesn't speed it up.
- **Crystal Bulwark:** 8 crystals. Each catch uses one up, and it grows back in 1.5 s. A steady laser can wear them down.
- **Deep Freeze:** blocks stay frozen 5 s, to give time to line up the shot. Planted enemies and bosses can't slide, so they shatter on the spot.
- **Lightning Rod:** the charge lasts 3 s (was 2), because it often ran out between shots.
- **Mirror Halo** keeps one block charge for contact hits. The second charge and the heal are gone.
- **Sacred Geometry** keeps the last three circles until the room or boss is beaten.
- **Afterimage:** the ghost lasts 2 s and hits twice as hard as the ball (was 1 s at ball damage), because it benched at 15 dps.
- **Fixed on the way:** Chain Lightning's jumps after the first weren't credited to the blessing, so they also missed the Rare and Epic bonus. This makes levels 1-5 a little stronger too.

**Bench** (40 s, power 0.65, evolved dps; single runs, so give or take about 20%):

| In range | dps | Low | dps |
|---|---|---|---|
| Linked Current | 171 | Molten Walls | 40-84 |
| Static Mines | 165 | Deep Freeze | 53-78 |
| Black Ice | 160 | Afterimage | 29-43 |
| Judgement | 157 | Crystal Bulwark (defensive) | 37 |
| Sacred Geometry | 143 | Mirror Halo (defensive) | 12 |
| Ring of Fire | 141 | | |
| Thousand Swords | 137 | | |
| Wildfire | 130 | | |
| War Glaive | 104-130 | | |
| Blade Tempest | 119 | | |
| Hailshot | 116 | | |
| Powder Trail | 113 | | |
| Lightning Rod | 105 (without its double hit) | | |

Molten Walls and Afterimage read low because the bot aims at enemies, not walls. Deep Freeze needs a second, aimed hit. The two defensive ones have no shots to catch on the bench. Judge these five by hand.

**Rules:**
- Each blessing still evolves on its own at level 5 (7c).
- `IsEvolved(level)` switches to the new behaviour, and its tuning sits under the blessing asset's "Evolution: <name>" header.
- Where the name stays the same, only the behaviour and the card text (`evolvedSummary`) change, and the evolved icon can stay. New names need a new evolved icon (`Icon_<Name>Evo`).
- Every remade evolution goes back on the 7c bench and should land in the evolved range (about 110-170 dps, lower for defensive ones).

### Fire
| Blessing | Was | Becomes |
|---|---|---|
| Infernal Spinner | Ring of Fire (a ring circling the ball) | **Ring of Fire:** the embers are gone. Every 2.5 s a ring of flame bursts out of the ball, spreads to about 4 tiles and fades. It hits everything it passes once and sets it on fire (`EnemyStatus.Burn`). |
| Fire Trail | Scorched Earth (wider, longer flames) | **Powder Trail:** the trail becomes a fuse. When the ball stops, the fuse burns back along the path it rolled, with explosions as it goes. Long winding shots make big chains. |
| Fire Explosion | Inferno (bigger blasts with aftershocks) | **Molten Walls:** each wall hit makes that stretch of wall red-hot for 5 s. Enemies that dash, slide or get knocked into a hot wall take heavy damage, and the ball's next bounce off it sets off a double-size blast. |
| Fireball | Meteor Shower | **Keep** (already a different shape: meteors on every enemy in range). |
| Combustion | Wildfire (bigger bursts) | **Wildfire:** fire spreads like a contagion. Burning enemies set anyone within a tile alight every second, and a burning enemy that dies explodes. |

### Winter
| Blessing | Was | Becomes |
|---|---|---|
| Ice Shards | Glacier Burst (more bouncing shards) | **Hailshot:** the shards hover round the ball as a crown and fire forward in a cone along the aim line on every shot. |
| Frost Trail | Permafrost (frost that freezes) | **Black Ice:** the trail becomes real ice. Enemies on it slide out of control and take damage when they crash into each other or walls, and the ball also slides further on it. This shares the ice surface with 15a. |
| Frost Orbit | Diamond Dust (twice the crystals) | **Crystal Bulwark:** the crystals form a shell round the ball that catches enemy shots (range balls, snowballs, lasers) and fires them back as ice shards. |
| Ice Nova | Absolute Zero (bigger novas) | **Deep Freeze:** a hit freezes the enemy into an ice block you can **shoot like a puck**. The block slides, bowls over other enemies, and shatters on a wall. This shares the puck physics with 15b's curling stones and 15a's ice blocks. |
| Blizzard | Whiteout | **Keep** (a storm that moves with the ball already plays differently). |

### Lightning
| Blessing | Was | Becomes |
|---|---|---|
| Static Trail | Live Wire | **Keep for now.** The other option, **Power Line**, is still open: a live wire from where you shot to the ball, zapping enemies that cross it. Decide when this batch is built. |
| Chain Lightning | Forked Lightning (every jump forks) | **Linked Current:** enemies the chain hits stay linked by arcs for 4 s. Damage to one is shared with all of them at 50%, and anything crossing a link is zapped. |
| Ball Lightning | Plasma Swarm (two orbs) | **Static Mines:** orbs stick to the floor where enemies walk. They go off when an enemy comes near and chain to other mines. |
| Thunder Strike | Thunderstorm (a bolt per enemy) | **Lightning Rod:** lightning strikes **the ball** every 4 s and charges it. The next hit within 2 s does double damage, stuns, and sends a shock out round the target. |

### Holy
| Blessing | Was | Becomes |
|---|---|---|
| Halo Ward | Divine Aegis (two charges) | **Mirror Halo:** the halo becomes a ring a little way out that reflects enemy shots back at the shooter. |
| Smite | Judgement (a pillar on every enemy) | **Judgement:** after each shot, a huge gavel slams down where the ball comes to rest. The longer the shot, the bigger the slam. |
| Sanctuary | Hallowed Ground (bigger circles, a blast) | **Sacred Geometry:** circles stay. Each new one is joined to the last by a beam of light that hurts enemies crossing it, and three circles form a triangle that heals you inside. |

### Weapon
| Blessing | Was | Becomes |
|---|---|---|
| Boomerang | War Glaive (bigger, thrown again) | **War Glaive:** the glaive sticks in the first wall it hits and spins there as a hazard. Your next shot recalls it through everything between. |
| Whirling Blades | Blade Cyclone (a second ring) | **Blade Tempest:** on each shot the blades fly ahead along the aim line, then swirl back to the ball. |
| Shuriken | Shuriken Storm (more stars) | **Afterimage:** wall hits spawn a ghost ball that copies the ball's path for 1 s, mirrored, and deals ball damage. |
| Flying Sword | Thousand Swords (+1 sword, cuts through) | **Thousand Swords:** swords stick in what they hit. After 3 s, every stuck sword explodes outwards. |

### Shared pieces to build

Building these once and reusing them saves work:
- **An expanding ring** that hits each enemy once: Ring of Fire. Ice Shards' old burst can reuse it too.
- **Reflecting enemy shots:** Crystal Bulwark and Mirror Halo. It needs one way to find and turn round enemy projectiles (range balls, flag lasers, the bosses' shots).
- **A shootable puck:** Deep Freeze, then the Glacier's curling stones and ice blocks.
- **Wall state:** hot stretches of wall for Molten Walls. Cold Snap in Phase 11 also works per wall.
- **Hooks for the ball's shot and where it stops:** Hailshot, Blade Tempest and Judgement. The `OnShot` and `OnBallStopped` hooks exist, but need the aim line and the shot length.
- **Shared damage between enemies** (Linked Current).
- **Projectiles that stick** (War Glaive, Thousand Swords) and a ghost-ball copy of the ball's path (Afterimage).

**My favourites to start with:** Ring of Fire, Deep Freeze, Lightning Rod, Judgement and Blade Tempest. They tie the evolution to your shot.

**My choices (change if wanted):** every number above (timings, ranges, percentages), the new names, and keeping Meteor Shower, Whiteout and Live Wire.

## Phase 13: Relics

Asked for on 2026-12-22. Built the same day; `Tools/Dev/RelicTest.cs` checks every relic with real shots, and all 26 of its checks pass. Relics are passive items that last for the run. They come from **chests, in place of the blessing card**, so blessings now come only from level-ups, blessing hands and the Caddie Shack. Where a blessing adds a new attack, a relic changes how the ball itself plays: bounces, speed, crits and survival.

**Shared rules:**
- A run can hold any number of relics, but only one of each. They have no levels.
- **Chests** show one random relic the player doesn't own yet (a boss's chest shows 3, see 14b-1). They can click it to take it, or leave it. Every chest also gives 50 gold.
- **Ball damage bonuses add up** (+50% and +40% make +90%), then a crit doubles the total. The ball already deals 9 damage per unit of speed, so relics that add speed also add damage.
- **Speed cap:** relics never push the ball past 130% of the speed its shot launched at.
- "Per shot" effects reset on the next shot. Caddie items (Bump, Stop) don't count as a shot.
- **Critical hits are new.** Every ball hit has a 5% chance to deal ×2, with a bigger spark and a CRIT! pop. Blessings can crit.

| # | Relic | Rarity | Effect |
|---|---|---|---|
| 1 | **Solid Core** * | Rare | The ball loses no speed when it bounces off a wall (normally it keeps about 70%). |
| 2 | **Spring-Loaded Core** * | Epic | The first 3 wall bounces of each shot send the ball off 15% faster than it came in. |
| 3 | **Bank Statement** * | Rare | Each wall bounce adds +5% ball damage for the rest of the shot (up to +50%). |
| 4 | **Follow Through** * | Rare | Hitting an enemy speeds the ball up by 15%, up to 3 times per shot. |
| 5 | **Double Eagle** * | Epic | A critical hit has a 30% chance to strike again 0.15 s later for the same damage. The second strike can't trigger a third. |
| 6 | **Down the Middle** * | Common | Enemies hit before the shot touches a wall take +40% ball damage. |
| 7 | **Provisional Ball** * | Epic | Once per run, a knockout revives you with 50% HP. |
| 8 | **Lucky Ball Marker** | Common | +15% critical hit chance. |
| 9 | **Trick Shot Manual** | Rare | The first enemy hit after 3 or more wall bounces in one shot is always a critical hit. |
| 10 | **Cracked Driver** | Epic | +50% ball damage, but −30 max HP. |
| 11 | **Homing Dimples** | Rare | Each wall bounce turns the ball up to 20° towards the nearest enemy in sight within 5 tiles. |
| 12 | **Range Bucket** | Rare | The first wall bounce of each shot throws out 2 practice balls that each deal 25 damage. |
| 13 | **Closing Putt** | Rare | Any ball hit finishes off an enemy left below 15% HP. Doesn't work on bosses. |
| 14 | **Quick Draw** | Common | Shooting within 1 s of the ball being ready gives that shot +25% ball damage. |
| 15 | **Bunker Buster** | Common | Sand no longer slows the ball or weakens the next shot, and shots from sand deal +30% ball damage. |
| 16 | **Headcover** | Common | The first hit you take in each locked room or boss arena does half damage. |
| 17 | **Coin-Op Ball** | Common | Kills with the ball pay +1 gold, up to 10 per hole. |
| 18 | **Second Caddie** | Common | The ability on Space recharges in 40% less time (14b-6). |
| 19 | **Fore!** † | Rare | Each shot shouts FORE!: enemies in a 60° cone 4 tiles ahead take 15 damage and are stunned for 0.7 s. 2 s cooldown. Bosses take the damage but aren't stunned. |
| 20 | **Eagle Eye** † | Common | The aim line is 1.5 times as long and shows the first wall bounce. Sinking a hole under par pays +3 gold per stroke under, for up to 3 strokes. |
| 21 | **Sweet Spot** † | Rare | A shot at 90% power or more deals +70% ball damage to the first enemy it hits. The aim dots flash white at that power, and a ring shows while the bonus is ready. |

\* From the user's list. † Moved here from the Pro element on 2026-12-22 (user's call). The other 11 are additions.

**Builds they point to:**
- **Bank shots:** Solid Core, Spring-Loaded Core, Bank Statement, Trick Shot Manual and Homing Dimples, with BankShot blessings such as Fire Explosion and Shuriken.
- **Crits:** Lucky Ball Marker, Trick Shot Manual and Double Eagle.
- **Straight shots:** Down the Middle, Follow Through, Quick Draw, Sweet Spot and Fore!.

**Tasks**
- [x] `Rewards/Relics.cs`: a `Relic` enum and a static catalog (name, text, icon, rarity, card), built like `SpaceItems`. The owned set lives in `RunState`, so it resets with the run.
- [x] `RunRewards.OpenChest`: replace all three cards (blessing or evolution, gold, rerolls) with one relic to take or leave, and always pay 50 gold. Update its summary comment. Evolution cards still lead every level-up hand.
- [x] **Shot tracking:** wall bounces, enemies hit and launch speed for the current shot, from `Ball.OnShot`, `Ball.OnBounce` and the ball's enemy hits. Used by relics 2, 3, 4, 6, 9, 12 and 21.
- [x] **Speed relics (1, 2, 4):** set the ball's speed after the bounce or hit (`Ball.Redirect`), from the speed it had just before. Only ever raise it, so bumper kicks still work.
- [x] **Ball damage (3, 6, 10, 14, 15, 21):** one relic multiplier in `PlayerDamage.HitMultiplier`, which `Overpowers` already uses too. Then drop `AbilityDefinition.BallHitMultiplier` if no blessing needs it.
- [x] **Crits (5, 8, 9):** roll once when a hit lands, not in `HitMultiplier`, because `Overpowers` also calls that. Blessing hits roll in `AbilityUtil.Damage` and `ExplosionDmg`. Double Eagle's second strike has to skip the enemy's invincibility frames.
- [x] **The Pro relics (19-21):** most of the work is done.
  - The old blessing code is in commit d9e8a65, under `Assets/Scripts/Abilities/Pro/`.
  - Kept in the project, unused until then: `Ball.Redirect`, `EnemyShove`, the `OnHoleSunk` bonus, `AimPreview`'s bounces, length and flash, the card icons, and the effect sheets in `Assets/Art/Abilites/Pro/`.
- [x] **Provisional Ball:** `HealthController.ReviveHealth` holds one callback, already used by the Mulligan upgrade. Try the Mulligan first, then the relic.
- [x] **Showing them:** a row of relic icons under the health bar, and on the results screen with the final build.
- [x] **Art (generator):** 18 icons at 12x12 (relics 19-21 have theirs), a crit spark and the practice ball.

**Checks:**
- [x] A chest never shows a relic you own, and with none left it still pays its 50 gold.
- [x] Solid Core, Spring-Loaded Core and Rubber Core together in a narrow corridor: the ball came to rest after 6.4 s and 21 bounces, with a top speed of 128% of its launch.
- [x] A knockout with both the Mulligan and Provisional Ball uses one, then the other.
- [x] The chest, relic rows, CRIT! pop and results screen at 1920x1080, with all 21 relics and a full build.
- [x] Gold balance: 50 per chest is well above the old 15-25 gold card, so re-check Caddie Shack prices (8-30 gold on the first visit).
- The 7c bench and one enemy boss with a bank-shot set and a crit set. The bench bot doesn't bank shots, so it will read low for the first. *(Still open: tracked in PLAN.md.)*
- A hand play-test of Homing Dimples and Solid Core. They change how shots feel, not only the numbers. *(Still open: tracked in PLAN.md.)*

**Decided while building (change if wanted):**
- Chest odds go by rarity: Common 3, Rare 2, Epic 1 per relic, and Luck raises Rare and Epic. That's about 54% / 37% / 9%.
- Leaving a relic uses the usual Skip button, so it pays +3 gold. The 50 gold goes through the gold bonuses.
- Bumpers count as wall bounces. A graze (under 1 u/s into the wall) doesn't.
- Blessings crit at the same chance as the ball, and Double Eagle works on their crits too.
- Range Bucket's and Fore!'s damage counts as BALL HITS on the results screen.
- `AbilityDefinition.BallHitMultiplier` stays: Lightning Rod uses it.
- On the results screen the relics sit under the damage chart, because a full build leaves no room in its own column.

**My choices (change if wanted):**
- Every number and rarity, the names of relics 1-18, and relics 8-18 themselves.
- Relics have no levels, so 19-21 use values from about the middle of the old blessings' range, without their evolutions.
- A chest with no relics left gives only its gold.
- Bank Statement counts bounces within one shot, not the whole run. Over a run, +5% a bounce would grow without limit.
- The 5% base crit chance, so Double Eagle does something even without the other crit relics.
- Every relic is available from the start. Achievements could lock some later.

## Phase 14: Clubs

**Tasks**
- [x] The club rack in the clubhouse, the saved choice and the HUD icon.
- [x] The inventory on Tab (2026-12-23, `UI/Inventory`): club, ability, ball, blessings with their levels and relics, each described on hover. It replaced the club rack and the Space Item stand: in the clubhouse, clicking the club or the ability in it swaps to the next one owned.
- [x] **Driver.**
- [x] **Iron.**
- [x] **Wedge.** Its lob is `Ball.Lob`, ready for the Glacier's ski jump (15a).
- [x] Clubs are bought in the pro shop before they can be picked (the user's call, 2026-12-22; this replaced the achievement unlocks).
- [x] A hand play-test: how the Wedge aims, and whether the Iron is strong enough.
  - Wedge (user, 2026-12-22): "feels quite bad". Fixed in 14b-5 (it was in the air too long); needs a new try.
- [x] Balance: a full run with each club, and one enemy boss with the Wedge.
  - Driver (user, 2026-12-22): all 18 holes in 401 strokes against par 473 (72 under: 18 on the front nine, 54 on the back), level 20, 276 kills, 1292 gold. Ball hits were about 40% of the damage. The full run before it was 349 against par 541 (192 under), so the Driver isn't too strong on this evidence. Par is still loose late: hole 16 was 11 against 27, hole 17 was 21 against 40.
  - Still to run: Iron and Wedge.

Built on 2026-12-22. `Tools/Dev/ClubTest.cs` checks every club with real shots; all 21 of its checks pass, and so do the 26 relic checks.

**Design** (Hades weapons). Pick one in the inventory (Tab) in the clubhouse before a run (saved in `SaveData`). Each club changes how the ball is shot:

| Club | Shot |
|---|---|
| Putter (default) | Today's balanced shot |
| Driver | +30% launch speed and damage; rolling shots come back later |
| Wedge | Lob shot: the ball flies over enemies, water, sand and low props for the first quarter of its path (with a shadow), and its landing hits nearby enemies |
| Iron | The ball keeps its speed after a kill and passes through |

The club's icon shows on the HUD. Club "aspects" (Hades) could come later.

**Decided while building (change if wanted; the numbers are in `Player/Clubs.cs`):**
- **Prices:** Wedge 500, Iron 750, Driver 1000 banked gold (the user's order: Wedge cheapest, Driver dearest), on the shop's CLUBS shelf (`ShopCatalog`). Buying one equips it. Pure Strike and Trick Artist have no reward for now; Overtime gives only the Crown.
- **Driver:** the ball deals damage per unit of speed, so +30% launch speed is the +30% damage; it isn't added twice. "Later" means a rolling ball must be a third slower, and the wait after a shot is 1.5 times as long. On The Move still helps.
- **Iron:** hitting an enemy never slowed the ball, so "keeps its speed" had to mean something else: after each of the ball's kills it rolls for 1 s with no drag. Walls still take their share.
- **Wedge:**
  - In the air, enemies, their attacks, hazards, surfaces and the cup all miss the ball. Walls, gates, trees, windmills and signs still stop it. It flies over bushes, bumpers, mushrooms, logs, sprinklers and mowers.
  - The landing hits everything within 1.5 tiles as hard as a ball at 1.5 times the launch speed, over a Rake Knight's guard too. It counts as a ball hit for relics, blessings and trick shots.
  - Shots under 20% power roll, so putting stays precise.
  - The aim line runs to the landing spot, with a ring as wide as the landing hits, and the camera leans further to show it.
  - The Stop item drops the ball straight down, landing hit included. Landing in water is a normal splash.

## Phase 14b: Relics, gold, elements, clubs and abilities within a run

Asked for on 2026-12-23, after comparing the game with other roguelikes. There is enough content; these changes connect it. Relics should care about blessings, arrive with a choice, and be something to spend gold on, and a club should grow during a run. Every number is a starting value.

**Built on 2026-12-23, waiting for the hand play-test.** The checks are `ClubTest`, `RelicTest`, `GrowthTest`, `FittingTest` and `InvTest` in `Tools/Dev`, and all of them pass.

**Changed while building (change back if wanted):**
- **Gold:** a cleared room pays 10, not 6. With 6 a full run stayed short of the target. Counted over 8 generated runs, a run that clears every room, side rooms included, should earn about 1,890 (the same count gives 1,290 for the old values, and the real run was 1,292).
- **Shack prices** went up by about half (First Aid 15, Full Rest 35, Banish 18, blessing 45). Starting Gold gives +15 per level, and Big Spender needs 300 gold.
- **The Wedge** felt bad because every lob took 0.85 s however short it was, so walking enemies had left before it landed, and short lobs hit softly. It now flies a quarter of its way (was 40%): 0.48 s, up to 5.8 tiles (was 9.3), and the same distance needs a harder hit. Lobs aimed straight at walking enemies hit 63 of 72 (was 24) for 113 damage (was 71).
- **Thunderhead** strikes every 20 hits for 40, not every 10 for 60: it added 158 damage a second, 5 times what the other legendaries did.
- **Black Hole in One** goes along with a boss, which would otherwise walk out of the burst.
- **Jumper Cables** counts every lightning hit, also several on the same enemy.
- **Follow Up** counts the kills after the first one, as the first starts the glide.
- **Big Dog:** knocked back 3 tiles, and 60 damage to an enemy that hits something. Only enemies that walk can be moved.
- **Block** knocks back the nearest enemy within 3 tiles, as a hit doesn't say who dealt it.
- **Drop** does nothing, and keeps its charge, when the spot is outside a locked room or something now stands there.

**Tasks, in build order**
- [x] 14b-1: chests.
- [x] 14b-2: gold and the Caddie Shack.
- [x] 14b-3: the element limit and legendary blessings.
- [x] 14b-4: relics that work with blessings.
- [x] 14b-5: the Wedge, then club upgrades.
- [x] 14b-6: new abilities.
- A full run by hand on the Forest, checking gold earned, relics found and whether the build felt different. *(Still open: tracked in PLAN.md.)*

### 14b-1: Chests

- [x] **Boss chests offer 1 of 3 relics.** Elite and side-room chests keep showing one, so a boss chest feels special. Skip still works, and with fewer than 3 relics left it shows what there is.
- [x] **The Golf Cart drops a boss chest** on holes 9 and 18 (it drops none today: `HoleManager.HandleBossDefeated` leaves it out). The finale still doesn't, as the run ends there.
- [x] The hole 18 chest matters mostly if you play on to the bonus holes, so it must open before the "stop or play on" choice.

That makes 6 boss chests in an 18-hole run, up from 4.

### 14b-2: Gold and the Caddie Shack

**The problem:** a full run pays about 1,300 gold (1,292 on 2026-12-22), and the whole upgrade board costs 20,300. That is about 16 full runs. Selling relics in the shack would take even more out of what gets banked.

**Target:** about 1,800-2,000 gold earned in a full Forest run, so the board takes 10-11 full runs before any shack spending.

- [x] **Measure first:** count the run's gold by source (rooms, holes, bosses, chests, tricks, side rooms) and log it at the end of a run. Tune from that, not from guesses.
- [x] **Rooms pay more:**

  | Reward | Before | Now |
  |---|---|---|
  | Room cleared (`goldRoomClear`) | 2 | 10 |
  | Extra for a side room without a reward (`goldSideRoomBonus`) | 4 | 6 |
  | Side room with the gold reward (`RoomRewards.GoldAmount`) | 12 | 20 |

- [x] **The shack always stocks one relic**, next to its 4 other items, and never one you own. It counts as taken when bought.

  | Relic | First-visit price |
  |---|---|
  | Common | 60 |
  | Rare | 90 |
  | Epic | 130 |

  The usual +20% per visit applies. A chest pays 50 gold, so a relic costs a bit more than one chest.
- [x] Check the other shack prices (8-30) against the new income, and Starting Gold (+10 per level), which gets weaker as prices rise.
- [x] Check that Big Spender (100 gold in shacks in one run) isn't free now.

### 14b-3: Three elements a run, and legendary blessings

From Death Must Die, where a run commits to three gods and the strongest blessings need another one first. Builds should feel different from each other, and level-ups should still have something to look forward to once the 5 slots are full.

**The element limit**
- [x] **A run can own blessings from at most 3 of the 6 elements.** The first blessing of an element claims it. Once 3 are claimed, the other elements stop being offered, everywhere: level-ups, blessing hands and the Caddie Shack. One check in `BallAbilities.CanUpgrade` covers all of them.
- [x] Show it: "ELEMENTS 2/3" on blessing cards' subtitle and in the inventory, and a line on any card that would claim a new element.
- Checked on 2026-12-23 against the real blessings: with a limit of 3, every order of picks can still fill all 5 slots, on a new save (13 blessings unlocked) and with everything unlocked. A limit of 2 can leave a new player stuck on 4. Banishes weren't part of the check.

**Legendary blessings**
- [x] **One per element.** It can only appear once you own 2 or more blessings of that element.
- [x] **One per run.** Taking one rules out the rest, so a build with two pairs has to choose.
- [x] It has one level, no rarity and no evolution. It sits **outside the 5 slots** and has no family, because most runs fill their slots early and it could otherwise never be taken.
- [x] Once you qualify, each level-up hand has a 15% chance to turn one card into it. It shares the hand with an evolution card if there is one. Passing on it doesn't remove it from later hands.

| Legendary | Element | Effect |
|---|---|---|
| **Eternal Flame** | Fire | All your Fire damage sets enemies burning. Burns never go out, and stack up to 5 times. |
| **Absolute Zero** | Winter | All your Winter hits chill. An enemy chilled for 2 s freezes solid, and frozen enemies take double damage. |
| **Thunderhead** | Lightning | Every 20 hits from your lightning, a bolt strikes every enemy in sight for 40 damage. |
| **Grace** | Holy | Healing past full HP becomes a shield of up to 40 HP. While it holds, the ball deals +50% damage. |
| **Full Bag** | Weapon | Every shot also sets off all your Weapon blessings at once. |
| **Black Hole in One** | Void | Once per locked room, the first enemy hit by a full-power shot becomes a black hole: it drags in everything in sight, then bursts for 200. |

- [x] Bosses can't be frozen or dragged, so Absolute Zero gives +50% damage to a chilled boss instead, and Black Hole in One only bursts.
- [x] A gold card with its own rim, so it can't be mistaken for an Epic or an evolution. In the inventory it gets a slot of its own, under the 5 blessings.
- [x] **Code to watch:** `AbilityLibrary.All` feeds the normal offers, so legendaries must be left out there. They need the same hooks as other blessings (`BallAbilities.Owned`), but must not count towards the 5 slots, the Full House, Void Walker or Armoury achievements, or the "2 of an element" rule. The results screen lists them with the final build.
- [x] Test each one with `Tools/Dev/BlessingBench.cs` and on one boss.

**My choices (change if wanted):** every legendary's name, effect and numbers, the 15% chance, one per run, sitting outside the slots, and being available from the start with no achievement.

### 14b-4: Relics that work with blessings

Today no relic looks at your blessings, apart from crits. These 8 do, for 29 relics in all.

| Relic | Rarity | Needs | Effect |
|---|---|---|---|
| **Ice Pick** | Rare | Winter | +60% ball damage to chilled or frozen enemies. |
| **Matchbook** | Rare | Fire | Hitting a burning enemy with the ball deals the rest of its burn at once. |
| **Jumper Cables** | Rare | Lightning | Each enemy your lightning hits adds +5% damage to the next ball hit, up to +50%. |
| **Prayer Beads** | Common | Holy | For every 10 HP you heal, a bolt of light deals 30 damage to the nearest enemy. |
| **Whetstone** | Common | Weapon | Weapon blessings have +20% critical hit chance. |
| **Loose Gravity** | Rare | Void | Enemies being pulled or marked take +40% ball damage. |
| **Practice Swing** | Epic | Any timed blessing | The first enemy each shot hits takes 1 s off every blessing timer. |
| **Matching Set** | Epic | 2 blessings of one element | Blessings of an element you own 2 or more of deal +25% damage. |

- [x] **A relic is only offered if you own what it needs.** Without that, half of these would be dead picks.
- [x] `RelicEffects.BallDamageMultiplier` doesn't know which enemy is being hit. Ice Pick and Loose Gravity need it passed in, and `PlayerDamage.Overpowers` must get the same answer.
- [x] Being pulled isn't recorded on `EnemyStatus` yet; frozen, chilled, burning and marked are.
- [x] Icons, and one check per relic in `Tools/Dev/RelicTest.cs`.

### 14b-5: Clubs grow during a run

- [x] **Fix the Wedge first.** The user said it "feels quite bad" (2026-12-22) and the cause isn't pinned down. Play it, find out why, and only then design its upgrades.
- [x] **Club fitting:** after the hole 9 boss and its chest, pick 1 of 3 upgrades for the club you're using. It lasts for the run.

  | Club | Upgrade 1 | Upgrade 2 | Upgrade 3 |
  |---|---|---|---|
  | Putter | **Blade:** each enemy hit in a shot adds +15% damage to the next hit | **Short Game:** shots under 50% power deal double damage | **Long Putter:** the ball is ready again 30% sooner |
  | Driver | **Big Dog:** full-power hits knock enemies back, hurting them if they hit a wall | **Light Shaft:** removes the Driver's wait between shots | **Tee It High:** the first shot in each locked room deals +60% |
  | Iron | **Forged:** the glide after a kill lasts 2 s, not 1 | **Stinger:** nothing can hurt the ball while it glides | **Follow Up:** each kill during a glide adds +10% damage, until the ball stops |
  | Wedge | **Flop Shot:** the landing hits 50% wider | **Skip Shot:** the ball hops on for a second, weaker landing | **Sand Wedge:** the landing stuns for 0.7 s |

- [x] Show the upgrade in the inventory: on the club's slot and in its description.
- [x] One check per upgrade in `Tools/Dev/ClubTest.cs`.

### 14b-6: More abilities for Space

Still one ability at a time on one key, picked in the inventory at the clubhouse. The old caddie bag stays gone.

| Ability | Effect | Cooldown | Unlocked by |
|---|---|---|---|
| **Block** | For 1 s, the next hit on the ball does nothing and knocks the attacker back | 8 s | Full House |
| **Deep Breath** | Everything but your aim runs at 40% speed for 1.5 s | 12 s | Scratch Golfer |
| **Drop** | Puts the ball back where the last shot was taken, at rest. Not a stroke | 10 s | Eagle Eyed |

- [x] Those three achievements have no reward today. `UnlockKind` needs an ability kind for them.
- [x] The inventory should cycle only through unlocked abilities.
- [x] Each ability needs its own cooldown, as Bump and Stop share one 5 s value. Second Caddie then takes 40% off any of them, which keeps its 3 s for Bump and Stop.
- [x] Deep Breath must work with hit-stop and the pause menu, which also set the game's speed.
- [x] Drop must not put the ball outside a locked room.

## Why Phases 11-14 came before the Glacier

- New enemies, blessings and relics improve every run from hole 1. The Glacier only reaches players who beat the Forest.
- Relics (13) don't depend on anything else, so they can move earlier.
- The Glacier reuses code from earlier phases: Deep Freeze's puck (12), the Wedge's lob (14) and the Rake Knight's front guard (10).
- The Glacier's Fire-versus-Winter rules depend on the final blessing list.

## Phase 11b: Seven blessings per element (2026-12-26)

Asked for on 2026-12-26: every element should have the same number of blessings. Winter had 7, so the others were brought up to it with 11 new ones. Each fills a family its element lacked, so an element never has two of one family. The designs and numbers are my choices.

| Blessing | Element, family | Level 1 → 5 | Evolution |
|---|---|---|---|
| **Searing Strike** | Fire, Impact | The ball's hits burn for 6 → 18 a tick for 3 s. | **Flashpoint:** hitting a burning enemy sets off a blast of 60 within 1.8 tiles, which spreads the fire. |
| **Eruption** | Fire, Circle | Every 4 → 2.8 s the ground cracks under the ball, and erupts 0.8 s later for 24 → 56 within 1.5 → 2.1 tiles. | **Volcano:** three eruptions of 45, each wider, that burn. |
| **Short Circuit** | Lightning, OnKill | A kill sends bolts to the 2 → 4 nearest enemies within 4 tiles: 14 → 34 each. | **Blackout:** 6 bolts of 60 that stun for 0.8 s. |
| **Stained Glass** | Holy, BankShot | A wall hit at 4.5 u/s or more throws 3 → 5 rays of light into the room: 14 → 34. 1 s cooldown. | **Rose Window:** 7 rays of 70, each bouncing off a wall once. |
| **Last Rites** | Holy, OnKill | A slain enemy's soul flies at the nearest other enemy: 25 → 65. | **Ascension:** two souls of 90, and each hit heals 1 HP. |
| **Pilgrim's Path** | Holy, Trail | The ball leaves light that deals 8 → 22 every 1.2 s. | **Promised Land:** it lasts 7 s, and rolling back over it in a fight heals up to 10 HP a shot. |
| **Shrapnel** | Weapon, Impact | A hit sprays 3 → 5 shards out behind the enemy: 10 → 26 each. | **Claymore:** 10 shards of 45 all round, bouncing once. |
| **Javelin** | Weapon, Strike | Every 3.5 → 2.3 s a javelin falls on the nearest enemy: 26 → 70, and an 80% slow for 1 s. | **Phalanx:** a row of five, 140 each. |
| **Dark Moon** | Void, Orbit | One moon, two from level 4, circles 1.8 tiles out: 14 → 30 on touch, dragging enemies along. | **Eclipse:** three moons that burst every 3 s for 80 within 2.5 tiles, and mark. |
| **Echo** | Void, Impact | The ball's hit strikes again 0.8 s later: 16 → 40. | **Reverberation:** two echoes of 40, hitting everything within 1.6 tiles. |
| **Dark Matter** | Void, Volley | Every 2.8 → 1.6 s a slow orb seeks an enemy: 24 → 80, and marks it. | **Devourer:** an orb every 3 s that passes through 6 enemies, from 60 and growing 20% with each. |

- **Bench** (15 s, power 0.65, dps at level 1 / 5 / evolved; Echo and Eruption 45 s): Searing Strike 22 / 82 / 125, Eruption 7 / 61 / 203 (with Volcano at 56; it is 45 now), Short Circuit 2 / 11 / 22, Stained Glass 8 / 36 / 81, Last Rites 2 / 23 / 97, Pilgrim's Path 25 / 78 / 89, Shrapnel 13 / 50 / 95, Javelin 21 / 64 / 125, Dark Moon 22 / 77 / 155, Echo 19 / 58 / 170, Dark Matter 12 / 56 / 159.
- **Test:** `Tools/Dev/NewBlessingTest.cs` (48 checks), also as `NewBlessingShots` for screenshots.
- Open: a hand play-test, tracked in PLAN.md.

## Endless holes (2026-12-26)

The user's call: no more 5 bonus holes; the player goes on for as long as they want, and those holes need no names, only numbers.

- **Stopping:** the "Call It A Round / Play On" choice comes after hole 18 and every third hole from there (`HoleManager.StopEvery`). Stopping shows the results screen. A knockout or the pause menu ends the run as before, and the finished 18-hole round still counts.
- **Bosses:** every third hole, in a cycle of nine: an enemy boss (21), two at once (24, was the hole 23 finale), the hard Golf Cart (27), then again from 30 (`CourseDefinition.BossFor`). Once all enemy bosses have been met, they repeat. A boss that comes round again has more HP, growing as the enemies' does. The two-boss fight now drops a chest too.
- **Holes:** the last band (from hole 19) goes on for ever, and enemy HP keeps growing 7% of the base per hole. On top of that every hole after 18 adds +10% enemy and boss HP and +5% damage taken, compounding (`CourseGenerator.EndlessHealth`, `EndlessDamage`). Against hole 18, that is HP ×3.4 and damage ×1.8 on hole 28, about the pace of Brotato's endless mode at the same distance, and ×14 and ×3.2 on hole 40. Holes 19, 20, 22 and 23 keep their set pieces (23 has the one from 21); after that the course's set pieces go round again from a random start. Signs, banners and the HUD show only the number (a boss hole's sign still says BOSS HOLE).
- **Caddie Shack:** after every sixth hole. Prices still rise 20% a visit.
- **Scorecard:** the third row shows the last nine holes played after 18; its total ("19+") counts them all.
- **Overtime** (the Crown hat) is now "Sink hole 24 in one run".
- **Checks:** `Tools/Dev/EndlessTest.cs` (DevBoot suite "Endless", about 40 s) builds holes 19-60 and drives the real loop from 18 to 30. Holes 1-18 build exactly as before (20 seeds hashed).

## Unlock moments and shop tabs (2026-12-26)

The first two parts of 15f. Courses and their bosses open what makes a run stronger, achievements only open looks.

- **Moments** (`Core/UnlockStages.cs`): the first time hole 9 or 18 is sunk on a course puts pro shop items on sale. Forest 9: Block and Drop. Forest 18: Deep Breath, next to the Glacier and its Winter blessings. Glacier 18: Head Start.
  - Saved the moment the ball drops (`CourseBest.stageHole`), so closing the game can't lose it, and told by a callout after the trophies. Boss test runs reach nothing.
  - Older saves count if they went past the hole or finished a round. Quitting on hole 9 isn't enough.
  - Luck, Sponsor Deal and Lucky Tee are open from the start.
- **Tabs** (`ShopCatalog.Shelves`): Upgrades, Clubs, Abilities, Locker, Looks. `ShopCatalog.LockHint` is the one place that says whether an item is locked, and the shop shows its text.
  - **Abilities** are shop items like the clubs: Bump and Stop free, Block 400, Drop 600, Deep Breath 800.
  - **Locker:** eight Common relics at 600 each, on sale once found in any run (`SaveData.foundRelics`, counted from this version on). The equipped one is gained at the start of every run (`Relics.Locker`), and shows in the clubhouse inventory.
  - **Looks:** balls, hats and trails, two rows of 11 slots at 5 screen px per art px.
- **Save version 6:** abilities earned through Full House, Scratch Golfer and Eagle Eyed become owned for free, and Head Start stays on sale after a refund if Evolution was earned.
- **Test:** `Tools/Dev/UnlockTest.cs` (DevBoot suite "Unlock", started in the clubhouse without a boss test). It writes to `save.json` and puts it back, so back it up first.

## Five new shop items (2026-12-26)

The last part of 15f. All numbers are first guesses.

| Item | Tab | Price | Opens with | Effect |
|---|---|---|---|---|
| Frequent Shopper | Upgrades | 600 / 1200 | Forest hole 9 | Caddie Shack prices -10% per level |
| Scouting Report | Upgrades | 1500 | Forest finished | Chests offer 1 of 2 relics; a boss's still offers 1 of 3 |
| Warm-Up | Upgrades | 1200 | Glacier hole 9 | A favor to pick before the first hole, on the scorecard, with the ball held |
| Hockey Stick | Clubs | 1000 | Forest finished | A rolling ball can be hit at twice the speed and after 0.6 of the wait (0.8 s instead of 2 after a 70% shot); -15% ball damage |
| Slide | Abilities | 800 | Glacier hole 9 | The rolling ball loses no speed for 2 s, even on sand; 10 s cooldown |

- **The Hockey Stick's fitting upgrades** (`ClubUpgrades`): One-Timer (a bounce off a wall readies the ball at once), Slap Shot (shots at a rolling ball launch 20% harder), Hat Trick (+60% damage from the third shot in a row without stopping).
- Scouting Report covers every chest but a boss's, side-room chests too: the pickup is the same for both.
- Slide has its own timer next to the Iron's glide, so Stinger and Follow Up don't act on it. It lasts through another shot, ends when the ball stops or is moved, and does nothing in the air. Pressing it on a still ball costs nothing. Ice chips fly off the ball while it's on.
- `Clubs.Name` is what a club is called on screen ("Hockey Stick"); `ToString` is for art and save ids.
- The upgrade tab is 14 items in two rows of 7. A callout's second line now wraps, because what finishing the Forest opens no longer fits on one.
- **Checks:** ClubTest (45: the club, its upgrades and Slide) and UnlockTest (32: when each opens, then buying all five and using them in a real run).

## Six relics and the chest reroll (2026-12-26)

The third part of 15f. 35 relics now; the first 29 are open from the start, and these wait for a course (`UnlockStages.All`). They can turn up from the moment the stage is reached, also later in the same run.

| Relic | Rarity | Opens with | Effect |
|---|---|---|---|
| Thermos | Common | Forest hole 9 | Once a hole, dropping below 30% HP heals 15 |
| Snowball Effect | Rare | Forest hole 9 | +4% ball damage per tile the shot has rolled, up to +40% (flying doesn't count) |
| Curling Stone | Rare | Forest finished | Ball hits slide enemies 2 tiles; slamming into something deals 40 to both |
| Frozen Rope | Epic | Forest finished | Critical hits freeze for 1 sec (on the Glacier they only slow, as every freeze does) |
| Ice Bucket | Common | Glacier hole 9 | Using the ability slows enemies within 3 tiles by 40% for 2 sec |
| Shotgun Start | Epic | Glacier finished | Kills with the ball deal 40% of the hit to enemies within 2 tiles; those kills don't blast in turn |

- Curling Stone uses `EnemyShove`, so planted enemies and bosses stay put. A full-power hit with Big Dog pushes its own way instead.
- Thermos and Ice Bucket can be bought for the Locker once found.
- **Reroll:** relic chests have a Reroll button next to Skip, for one of the run's reroll charges. It deals relics that weren't showing, and only repeats some when too few are left.
- The inventory fits 36 relics in its two rows (18 smaller slots a row).
- **Checks:** RelicTest (43), with the six relics and the reroll in it; UnlockTest for when they open.
- **Relics no longer look like cards** (2026-12-26, the user's request: everything looked like a blessing). In a chest the relic itself, large, floats on a darkened screen, in slowly turning light of its rarity's colour (cream, blue or pink), with its name, rarity and text under it. A dark bar behind the text was tried and dropped (the user found it ugly). `ChoiceScreen.DrawRelic`, `UI/Rewards/RelicRays-Sheet.png`. Keys, Reroll and Skip work as before.
- **Favors are lines on a scorecard** (2026-12-26, from a mock-up the user approved): a clipboard with the hole, par, strokes and score on a green strip ("A SIDE ROOM'S REWARD" or "FROM THE CADDIE SHACK" for the others), and one line per favor: key, icon, name, what it does, the value before and after, and a tick box per stack. Rare and Epic ones are written in blue and pink. Picking rings the line in pencil, banishing strikes it out; the other lines stay on the paper. Three or four lines fit (`FavorClipboard.LineHeight`).
  - `ChoiceScreen.Choose` still runs it (its `clipboard` argument), so keys, Reroll, Banish and Skip are the same code as for cards. The look is in `FavorClipboard`, the marks in `ChoiceCard.Flat`. Art: Clipboard, ClipboardBoxes and ClipboardMarks in `UI/Rewards`.
  - Checks: `Tools/Dev/FavorTest.cs` (DevSuite "FavorTest"), and EndlessTest compares the strip with the holes played.

## Phase 15: Glacier Links (course 2)

A winter course with its own surfaces, enemies and bosses. It builds on 9a's course asset and 9b's hole cards and obstacle hooks. If the work runs long, drop the Skip boss.

**Course multipliers**, on top of the bands and the per-hole growth:

| | Forest | Glacier |
|---|---|---|
| Enemy HP | ×1 | ×1.3 |
| Enemy damage | ×1 | ×1.2 |
| Elite chance | +0 | +5% |
| Gold | ×1 | ×1.5 |
| XP | ×1 | ×1.15 (so builds keep up) |

### 15a: Tiles, surfaces and obstacles

**Tasks**
- [x] `Glacier.asset`, with the snow tiles and the dressing below.
- [x] Ice as a `SurfaceZone`, for the ball.
- [x] Ice for enemies (2026-12-24, with the Frost Tee): a tee's dash slides on over ice. The Forest's stand-ins still don't slide.
- [x] The ten obstacles below.
- [x] The trees, bushes, bumpers, windmills and slopes the Forest uses come back reskinned: snowy pine, frozen shrub, ice-crystal bumper, a windmill wearing a snowcap, and a downhill slope with ski arrows.
- [x] Band unlocks:
  - Holes 1+: ice, snowdrift, pine, shrub, crystal bumper.
  - 4+: thin ice, snow cannon, ski jump, hot spring.
  - 7+: icicles, ice blocks.
  - 10+: crevasse, snowball lane.
- [x] The hole cards below. The "more likely" enemies on them come with 15b.

**First piece built on 2026-12-22.** `Tools/Dev/GlacierTest.cs` checks 460 generated holes plus the ice, drifts, ice blocks and melting with the real ball (all 12 checks pass), and 460 Forest holes hash the same as before.

**The rest built on 2026-12-23.** The same test now covers every obstacle, the named holes and the frozen loot (about 35 s, all checks pass). The Forest still hashes the same, and RelicTest and ClubTest pass. Not played by hand yet.

**Decided while building (change if wanted):**
- **Stand-ins until 15b-15d:** the Forest's enemies and bosses, without the Robo-Mower (it leaves mown grass). The course multipliers are already on.
- **Snowdrifts are the course's sand** with snow art, so Bunker Buster and everything else about sand works on them.
- **Fire melts:** Fire Explosion, Fireball, Combustion and Ring of Fire melt drifts and shatter ice blocks in their blast (`AbilityUtil.FireBlast`, and `snow` on the course).
- **Ice in fights:** three in four fight rooms have ice, and about one in five of those is ice all over. It runs on under trees and stops short of doorways.
- **Aim line:** it stretches 4 times as far over ice, matching the drag.
- **HUD:** the club and Space item now sit on a dark panel on every course, as their labels washed out on snow.
- **Hazards in fights:** half the fight rooms get one of thin ice, crevasse, icicles or snowball lane, once its band is open.
- **Pits and enemies:** walking enemies go round open water and crevasses by the bridges. Charges and shoves don't, so those are how enemies fall in. Tees do the same since the Frost Tee (15b).
- **Icicles** hang only on a room's top wall, the only one whose face shows.
- **Icicle and snowball damage to enemies** grows with the hole's enemy HP, or it would mean nothing late on. Damage to the ball stays at 12 and 10.
- **Frozen loot:** the Ice Palace always has one chest in a block. Elsewhere one block in five holds 5 gold (×1.5 on this course).
- **Hot spring:** it slows the ball so it's easy to stop in, and no Magpie comes while it heals. Clearing frost and enemies ambushing beside it wait for 15b.
- **Ski jump:** the speed that counts is the speed onto the ramp. The aim line doesn't show the jump.
- **Small rooms:** about 1 named hole in 100 gets its main feature but under half the trimmings.

**Look** (generator section "glacier", DawnBringer-32):
- Fairway stripes are packed snow in white and pale blue.
- The rough is deep, shaded snow.
- The green is frosted turf, desaturated with frost specks.
- Walls are snowbanks with blue ice-cliff faces.
- The out-of-bounds fill is dark pines under snow.
- Dressing: snowy pines, rocks, ice crystals, frozen fences, snowmen as decor, ski poles, lost mittens, and a warming hut at each tee with the hole sign.

**The signature rule: ice.** Ice is a `SurfaceZone` with drag ×0.25, so the ball slides far and keeps sliding off walls. Enemies slide on it too:
- Tees overshoot their dash and can't turn, and they take a short stun if they hit a wall.
- Hitting a sliding tee counts as a bowl-through at 2 u/s less than normal.

The Glacier is about using ice and fearing it at the same time.

| Obstacle | Behaviour | Forest counterpart |
|---|---|---|
| **Ice sheet** | Drag ×0.25 for the ball and enemies. Patches in fairways, and whole rooms on some holes. The aim preview shows the longer slide. | Slope (but everywhere) |
| **Snowdrift** | Heavy drag, and the next shot loses 30% power (like sand), with a snow puff. A Fire blessing's blast melts a drift into plain floor for the rest of the hole. | Sand |
| **Thin ice** | Looks like ice with a faint crack pattern. A fast pass (8 u/s or more) or a tee's dash adds a crack, and 3 cracks open it into water for the rest of the hole. A ball that falls in takes the water penalty; **an enemy that falls in dies** (no XP lost). Luring tees across it is the trick. | Water |
| **Crevasse** | A chasm with an ice bridge or two. Falling in works like water (penalty, respawn). Enemies knocked in die. | Water |
| **Icicles** | Hang on a stretch of wall. A ball that hits that wall at 6 u/s or more shakes them loose: shadows show for 0.6 s, then they fall in a line along the wall (12 damage to the ball and to enemies). They re-form after 15 s. | Bank-shot hazard (new) |
| **Snowball lane** | A big snowball rolls down a lane every 5 s from a chute, growing as it goes. It knocks the ball aside (10 damage), flattens enemies (30 damage) and bursts at the end. | Mower |
| **Ice block** | Solid cover. Two hits at 8 u/s or more, or one Fire blast, shatter it. Some hold a frozen chest or 5 gold. | Rotten log, bush |
| **Snow cannon** | A snow-making machine sweeping a cone of spray. The spray pushes the ball and slowly paints snowdrift patches where it lands (up to 6). | Sprinkler |
| **Ski jump** | A ramp. A ball crossing it the right way at 6 u/s or more jumps 3 tiles, over hazards and enemies, with a shadow. It lands with a small hit on enemies below. This shares the lob code with the Wedge (Phase 14). | Bumper (a trick-shot tool) |
| **Hot spring** | A steaming pool. A ball resting in it heals 3 HP/s (up to 30 per hole) and clears frost (15b). No penalty, but enemies like to ambush beside it. | New (a safe spot) |

**Glacier hole cards:**

| Hole | Name | Set piece | Favoured |
|---|---|---|---|
| 1 | Bunny Slope | Gentle drifts and a few ice patches | Snowdrift, ice |
| 2 | Frozen Pond | A thin-ice pond (early) | Thin ice |
| 4 | Ski Jump | A ramp over a pond into the next room | Ski jumps, slopes |
| 5 | Icicle Gully | Narrow rooms with icicle walls (early) | Icicles |
| 7 | The Rink | A whole room of ice, penguins more likely | Ice |
| 8 | Snow Cannons | Two snow cannons sweeping across a fairway | Snow cannons |
| 10 | Hot Springs | Hot springs ringed by thin ice, ice wisps more likely | Hot springs, thin ice |
| 11 | Ice Palace | A maze of ice blocks, one hiding a chest | Ice blocks |
| 13 | Crevasse | A chasm crossed by ice bridges | Crevasse |
| 14 | Avalanche Ridge | Snowball lanes down a slope | Snowball lanes, slopes |
| 16 | Penguin Colony | Two ice rooms, penguins and sweepers more likely | Ice, thin ice |
| 17 | Whiteout | Blizzard gusts cross every room every 6 s (telegraphed by streaks; uses `Ball.WindPush`) | Ice, snowdrift |
| 19 | Island Green on Ice | The green on a frozen pond, ringed by thin ice | Thin ice |
| 20 | Black Diamond | Steepest slopes and jumps | Ski jumps, slopes |
| 21 | Polar Night | Darker tint, ice wisps more likely | Ice, icicles |
| 22 | Glacier Run | The largest map, mixed | All |

### 15b: Enemies and frost

**Frost** (a new threat aimed at the ball):
- [x] A **frost meter** on the ball, `BallFrost`, from 0 to 100. Winter enemy attacks fill it.
  - It shows as a blue ring that fills round the ball, plus frost creeping over the health bar's ball cap.
  - It drains 20/s after 2 s with no frost hits.
  - **At 100 the ball freezes solid for 1.5 s:** encased in ice, it can't be shot and it slides freely (on ice it keeps going). It takes 30% less damage while frozen, so a freeze doesn't turn into a death.
- [x] **Fire answers frost.** Each Fire blessing owned cuts frost gain by 15% (up to 45%). A hot spring clears the meter.
- [x] **Winter-born enemies** (every Glacier enemy and boss):
  - Winter blessings still chill them, but can't freeze them.
  - Fire blessings deal +25% to them.
  - This shows on the first Glacier hole as a one-time tip: "FIRE MELTS. ICE ONLY SLOWS."
- Builds matter across courses: Fire is strong here, and Winter is weaker but still useful.

**Six enemies** (the same count as the Forest's):

| Enemy | From hole | HP (Tee = 90) | What it does | How to beat it |
|---|---|---|---|---|
| **Frost Tee** | 1 | 90 | The base enemy, replacing the red tee here. Its dash leaves a 4-tile slick streak for 4 s (ice for the ball). Its hits add 15 frost. | Like a tee. Use its streaks for long shots. |
| **Snowman** | 1 (special) | 70 | Planted, like the flags. Lobs 1-3 snowballs at where the ball will stop (`Ball.PredictRestPosition`), with landing rings as a telegraph: 8 damage and 35 frost. Splats leave a small drift. **On death its head rolls off** as a snowball that hits enemies for 30. | Keep moving. Kill it in line with other enemies. |
| **Penguin** | 2 | 100 | Belly-slides in straight lines, bouncing off walls like a ball (3 bounces, with a preview of its path). It hits hard while sliding (12 damage), then stands up dizzy for 1.2 s. | Hit it while it's dizzy, or bowl through it at speed. |
| **Curling Sweeper** | 4 (support, max 1 per wave) | 80 | Keeps its distance, like the Umbrella Caddie. Every 4 s it sweeps a 6-tile ice lane from a tee towards the ball; a tee dashing down a lane goes twice as far. Every 6 s it slides a curling stone at the ball (8 damage). **Stones stay in the room:** a ball that hits a stone at 6 u/s or more launches it, and it hits enemies for 40. | Kill it first, or turn its stones into weapons. |
| **Ice Wisp** | 7 | 50 | Floats over walls, water and hazards. Drifts round the ball, freezing the floor under it into ice patches (8 s each), and gives off a frost aura (20 frost/s within 1.5 tiles). Once every 3 s it blinks 2 tiles away from a ball rushing at it. | Blessings that aim for you (Chain Lightning, Fireball), or a second shot after it blinks. |
| **Yeti** | 10 (heavy, max 1 per wave) | 300 | Big and slow. Ground pound: a ring spreads out with one gap (stand in the gap), 15 damage and 40 frost. Throws ice blocks, which land as cover (and can be shattered). Takes half damage from the front while winding up. | Get round behind it, or hit it during the pound's 1 s recovery. |

- [x] Each enemy gets a prefab, art (Aseprite), an `EnemyKind` flag, band settings and line-of-sight support, and works with the 8b rules: groups, ambushes, aim lead and telegraph multipliers.
  - [x] **Frost Tee** (2026-12-24), in every band. You allowed it in rooms on the Glacier only.
  - [x] **Snowman**, in place of the wind flag.
  - [x] **Penguin** (2026-12-24), from hole 2, and more likely on The Rink and Penguin Colony.
  - [x] **Curling Sweeper** (2026-12-24), in place of the Umbrella Caddie from hole 4, and more likely on Penguin Colony.
  - [x] **Ice Wisp** (2026-12-26), from hole 7, and more likely on Hot Springs and Polar Night.
  - [x] **Yeti** (2026-12-26), from hole 10, at most one per wave.
- [x] **Elites** use the existing traits. One new Glacier-only trait, **Icebound** (2026-12-26):
  - The first 30% of its HP is an ice shell.
  - Only Fire or a hit at 9 u/s or more damages the shell.
  - It shows as a blue crystal shell.
- [x] Bands mirror the Forest's (wave sizes, specials and elites). The Glacier's multipliers from 9a do the rest.
  - They do, but for holes 1-3: the Forest went down to 1 wave a room there on 2026-12-23, and the Glacier keeps up to 2, so it stays harder (your choice, 2026-12-26).

**Decided while building (change if wanted):**
- **The Penguin's path is locked** when its 0.7 s wind-up starts. Red dots show the whole slide, bounces included, and it keeps to them.
- **It hurts the ball once per slide,** and passes through other enemies, so nothing can knock it off its dots.
- **A slide ends** at the wall after its third bounce, or after 24 tiles.
- **It doesn't look out for water or crevasses** when it slides, and it can't swim: luring it across works.
- **Ice doesn't change its slide.**
- **Elites:** any trait except Splitter.
- **Hole 2 has its own band,** as the Penguin starts there.
- **The Frost Tee moves like the red tee,** with the same dash. Its streak starts where the dash does, runs on past it, and stops at walls.
- **The streak is ice for the ball only.** Tees slide only on the course's own ice and on a Curling Sweeper's lanes.
- **Sliding:** a dash that ends on ice carries on for about 3 more tiles. The tee can't turn, a ball 2 u/s slower than usual can bowl through it, and hitting a wall stuns it for 0.8 s.
- **The Sweeper's lane** starts at the tee nearest the ball that has a clear line to it. With no such tee, it starts at the Sweeper's own feet, so there's always one to use. It lasts 4 s and stops at walls and pits.
- **Curling stones:** the one held in front of it shows the direction. A stone goes about 8 tiles, bounces off walls and stops at the ball after one hit. At rest it's solid: walkers go round it, the aim line shows the bounce, and lobs fly over.
- **Launching a stone** sends it straight away from the ball, like pool. It passes through enemies (40 damage each, growing with the hole's enemy HP). A ball at 6 u/s or more can also knock back a stone that's still coming, and isn't hurt.
- **At most 3 stones per Sweeper:** a fourth crumbles the oldest. They stay after the room is cleared, and fall into open water and crevasses.
- **The Sweeper keeps 4.5 to 7 tiles away,** never comes alone, and hurts nothing by touch. Elites: any trait except Splitter and Leech.
- **The Ice Wisp stays in its room,** though it floats over everything in it, so it can always be reached. It hurts nothing by touch: frost is its only threat.
- **It circles the ball** 1 to 2.2 tiles away, so a still ball is in its frost a third to half of the time. A ring on the ground shows the reach. Two wisps' frost doesn't add up.
- **After a blink it's dim ("spent")** until it can blink again, 3 s later. It blinks sideways, to the side with more room.
- **What beats the blink:** a lobbed ball doesn't trigger it, and a stunned wisp can't blink. Winter blessings only slow it, as with everything on this course.
- **Its ice patches** are ice for the ball only. They stay when it dies, and don't form on walls, open water or crevasses.
- **Ice Wisp elites:** any trait except Splitter and Leech.
- **The Yeti's pound** comes when the ball is within 3.2 tiles, and its ring reaches 3.5. A red area on the ground shows it from the start of the 1 s wind-up (shorter on later holes, like every wind-up), with the gap left out.
- **The gap** is 40 to 90 degrees to one side of the ball, where there is open floor, so a still ball has to move.
- **Anything solid shelters the ball** from the ring, the Yeti's own ice blocks too.
- **It throws when the ball is further off** or behind cover, at where the ball will stop. A block that lands on the ball does 10 damage, no frost, and bursts.
- **Its ice blocks** break like the course's own. At most 3 stand per Yeti (a fourth shatters the oldest), only on open ground, so they never cut a room in two. They stay when it dies.
- **It takes half damage from the front** only while winding up, and can't turn then. After a pound it's winded for 1 s, at full damage from any side. Blessings always do full damage.
- **It hurts nothing by touch.** Stunning it cancels a wind-up, and it can be shoved into water and crevasses.
- **Yeti elites:** Swift, Volatile or Leech.
- **Icebound's shell** stops everything but Fire blessings and ball hits at 9 u/s or more: other blessings, slow hits, snowballs and curling stones. A hit that gets through does its full damage, past the shell too.
- **It cracks at half,** then breaks for good at 70% HP. Healing doesn't bring it back. Falling into water or a crevasse still kills.
- **Who can be Icebound:** any elite but the Rake Knight and the Yeti (their guards on top would be too much).
- **At most 2 Frost Tees per wave,** like every other kind.
- **No geese on the Glacier any more:** the Frost Tee fills hole 1.
- **Boss tees are Frost Tees too** on this course, until it has its own bosses: the Golf Cart's caddie calls them, and Tee Rex knocks them loose.

### 15c: The Snowplow (holes 9 and 18)

- [x] Build the boss below (2026-12-26). It's the Glacier's Golf Cart.

A big orange municipal snowplow with a wide steel blade, roof beacons and a scowling grille. A grumpy groundskeeper in earmuffs drives it.

- **Arena, "Rink":** 22x13, all ice, with snowbank boards round the edge and drifts in the corners.
- **Damage:**
  - Full damage from the sides and back.
  - **The blade blocks** ball hits completely, and the ball bounces off.
  - Blessings do full damage from any side.
- **Phase 1, Clearing the Lot:** it drives laps along a rounded rectangle, blade first. A blade hit deals 12 damage and a big shove. Behind it, a strip of **polished ice** (drag ×0.1) lasts 6 s. It pushes snow into a new drift at every corner (up to 4).
- **Phase 2, Gritter:** it adds a salt spray behind it, which melts ice into slush (sand-like drag) for 8 s. A roof blower lobs 3 snowballs at where the ball will stop (30 frost each).
- **Phase 3, Whiteout:** the beacons flash, it raises its blade and charges straight at the ball, with headlights and an aim line as a telegraph. **Crashing into the boards stalls it for 2.5 s** (×1.5 damage window) and shakes icicles loose along that wall. Bait it into walls.
- **Hard version (hole 18):** two polished lanes, 5-snowball volleys, and a stall of 1.8 s.
- HP follows the Golf Cart (1800 / 2600) times the Glacier's ×1.3, through `bossHealthScale`.

"The Snowplow" stands in for an ice resurfacer, so the boss doesn't use a brand name.

**Built on 2026-12-26.** `Boss/Snowplow`. What it shares with the Golf Cart (laps, red lane, contact, views, wreck) moved to `Boss/DrivingBoss`. `MownGrass` became `GroundPatch`, which the polished ice and the slush use too.

**Decided while building (change if wanted):**
- **The blade only blocks while it's down:** on laps and while backing off. From the moment it's raised for a charge until the stall ends, every side is open.
- Only the front hurts the ball. A shot fast enough to bowl through enemies still bounces off, unhurt.
- **Charge:** 1 s of aim, then 18 tiles a second. A hit is 20 damage and a shove. It drives laps for 2.8-4 s between charges, and still salts and lobs in phase 3.
- The ×1.5 of the stall counts for blessings too. The icicles fall up to 4 tiles either side of the crash, with their usual warning, and don't hurt the plow.
- **Snowballs:** a volley every 5 s, 8 damage each. The hard volley of 5 can freeze a ball that lies still.
- **Drifts** are up to 2x2 tiles. A fifth one melts the oldest.
- Slush slows the ball but doesn't weaken shots from it, unlike a drift.
- **Hard:** also 15% faster and 15% less aim time, with the same damage.
- `bossHealthScale` is 2, so its real HP is 4,680 on hole 9 and 6,760 on hole 18. The hard version is on hole 27 too.

**Changed on every Glacier hole:** snow or slush now cancels any ice on the same tile. Before, a drift on ice hardly slowed the ball. So a Frost Tee's streak or a wisp's ice no longer helps the ball across a drift, and melting a drift on ice shows the ice again. The aim line follows the same rule.

**Checks**
- `Tools/Dev/PlowTest.cs` (DevBoot suite "Plow", 68 checks): the arena on both courses, blade and sides, polish, drifts, slush, volleys and frost, the charge, stall and icicles, the hard version, and the clean-up after a win.
- BossSmoke: all six bosses reach phase 3 and can be beaten, the reworked Golf Cart included.
- The Glacier, club, relic and enemy group suites still pass. The Forest builds the same holes as before.
- Open: a hand play-test, tracked in PLAN.md. No test measures how hard the fight is for a player.

### 15d: The Snow Baron and the Emperor (hole 3)

The first two of the Glacier's enemy bosses. The others are still in PLAN.md.

- [x] **The Snow Baron** (2026-12-26; simplest, and it introduces snowball lobs).
- [x] **The Emperor** (2026-12-26).

| Boss | From | Arena | Phase 1 | Phase 2 | Phase 3 | Opening |
|---|---|---|---|---|---|---|
| **The Snow Baron** | Snowman | Standard, drifts in the corners | Three stacked snowballs in a top hat and monocle, leaning on a 1-iron. Stays in the middle and lobs volleys of 3 snowballs at where the ball will stop, leaving drifts. | **Its bottom ball breaks off** and rolls round the arena as a boulder, bouncing off walls. Hit the boulder into the Baron for ×3 damage. | Only the head is left. It bounces round like a ball and spits coal (8 damage each). | "Repacking" for 1.5 s after each volley |
| **The Emperor** | Penguin | Rink (small), two ice blocks | A big penguin with a red sash. Belly-slides in ricochet lines with a path preview. | Calls squads of 3 penguins that slide across in a V. | Slides all the time, leaving a frost trail. The ice cracks: thin-ice patches open into water one by one, so the arena shrinks. | Dizzy for 1.2 s after 3 bounces |

#### The Snow Baron

**Built on 2026-12-26.** `Boss/SnowBaron`, with the boulder inside it. Touching the ball and the red lane moved up into `BossBase`, for every boss to share. `Geometry.Roll` moves and bounces the curling stones, the boulder and the head.

**Decided while building (change if wanted):**
- **Hole 3** deals him or the Emperor (it was always him until the Emperor was built, later the same day).
- **The boulder's ×3** counts from what the shot would do through his guard, so it's 1.5 times a full hit. Critical hits don't count.
- **Boulder:** it rolls at 3 tiles a second and scatters a little off each bounce, so it never gets stuck. A ball at 6 or faster launches it the way the shot was going and is never hurt by it. A slower one takes 12 damage and a shove, at most every 0.8 s. It isn't solid to the ball, so it can't pin it.
- Launched into him, it also staggers him for 0.7 s. In a two-boss fight it doesn't hurt his partner.
- **Snowballs:** 30 frost each, 0.5 s apart, so a full volley leaves a still ball at 90 of 100. Only the ones that miss leave a drift, at most 4 at a time.
- **Head:** 0.6 s of aim, then it launches at 12 tiles a second and slows to a stop over 2.5 s. It spits every 0.6 s, one lump of coal and then a fan of three, but never at a ball closer than 1.5 tiles.
- In phases 1 and 2 the ball rolls through him unhurt, as with the Windsock.
- When he's beaten, his drifts melt.
- **Royal Court** now reads "Beat 4 different enemy bosses", as there are more than four. The goal is the same.

**Checks**
- `Tools/Dev/BaronTest.cs` (DevBoot suite "Baron", 80 checks, about a minute): which holes deal him, volleys, frost, drifts, guard and openings, the boulder (45 s without getting stuck, launch, damage), the head and its coal, the defeat, and two-boss fights with the Lighthouse and the Windsock.
- BossSmoke: all seven bosses reach phase 3 and can be beaten.
- Open: a hand play-test, tracked in PLAN.md. No test measures how hard the fight is for a player.

#### The Emperor

**Built on 2026-12-26.** `Boss/Emperor`, with the squad inside it. `Enemies/SlidePath` traces the bounces and draws the dots for him, his squad and the ordinary Penguin.

**Decided while building (change if wanted):**
- **Pools:** Tee Rex and the Gopher Queen left the Glacier, so every run there meets the Baron, the Emperor, the Windsock and the Lighthouse once each over holes 3, 6, 12 and 15.
- **Arena "SmallRink":** 20x12, all ice, with two ice blocks for cover that break after two hard hits.
- **Slide:** 0.7 s of dots, then 9 tiles a second for 14 damage, whatever the ball's speed. Walking into him is 8, and a fast ball bowls through that. The bounces end a slide, not its length, so a shallow one can last about 7 s.
- **Squad:** hazards, not enemies: 8 damage each, and a ball at 6 or faster bowls one over. The leader goes through the ball, the others 1.5 tiles either side. Ice blocks stop them. He never winds up before they're past the ball.
- **Last phase:** 0.55 s of dots, 12 tiles a second and 5 bounces. The arena is ice already, so his trail frosts the ball instead: 20 for touching it, at most every 0.5 s, for 3 s.
- **Breaking ice:** a 2x2 patch every 5 s, 2 s from the first crack to open water, at most 6. They keep off the ball, the cup, the door and each other, so the cup can always be reached. The water stays for the rest of the hole, and cracks that haven't opened mend when he's beaten.
- He picks where he stops, so that he's hardly ever dizzy over water. Beaten over water, he sinks.
- The boss chest never lands in water, and the Baron's snow never lands on broken ice.

**Checks**
- `Tools/Dev/EmperorTest.cs` (DevBoot suite "Emperor", 95 checks, about a minute and a half): the arena, 500 seeds of boss dealing, his path against the dots, hits, squad, frost, where the ice may break, splashes, the defeat, and two-boss fights with the Lighthouse and the Snow Baron. The pair with the Windsock has no test of its own.
- Open: a hand play-test, tracked in PLAN.md. No test measures how hard the fight is for a player.

### 15f: Unlocks, shop tabs and relics

Agreed on 2026-12-26, after comparing the plan with Hades, Dead Cells, Ball x Pit, Vampire Survivors, Brotato and Cursed to Golf. **Courses and their bosses unlock power, achievements unlock looks.** Nothing a player already has is taken away. All numbers and prices are first guesses.

**Tasks**, in build order (none of it needs 15c or 15d):
- [x] **Unlock moments** and **shop tabs** (2026-12-26): built, see PLAN-HISTORY.md, "Unlock moments and shop tabs". What each one opens:

  | Moment (first time) | Opens |
  |---|---|
  | Sink the Forest's hole 9 (its boss) | Block, Drop, Frequent Shopper, Thermos, Snowball Effect |
  | Finish the Forest | The Glacier, Winter blessings, Deep Breath, Hockey Stick, Scouting Report, Curling Stone, Frozen Rope |
  | Sink the Glacier's hole 9 (its boss) | Slide, Warm-Up, Ice Bucket |
  | Finish the Glacier | Head Start, Shotgun Start |

  - Shop items and relics only need to be listed in `UnlockStages.All`.
- [x] **Relics** (2026-12-26): the six new ones and the chest reroll are built, see PLAN-HISTORY.md, "Six relics and the chest reroll". Cold Snap and Avalanche became **Frozen Rope** and **Shotgun Start**, as a Winter blessing and its evolution have the old names.
- [x] **Favors on a scorecard** (2026-12-26): one line per favor on a clipboard instead of cards, see PLAN-HISTORY.md.
- [x] **Five new shop items** (2026-12-26): Scouting Report, Warm-Up, Frequent Shopper, the Hockey Stick and Slide are built, see PLAN-HISTORY.md, "Five new shop items".

### Choices made for the Glacier (change if wanted)

- The course name **Glacier Links** (the sign reads GLACIER), the desert moving to course 3, and course 4 left open.
- Hole cards keep each hole's identity fixed across runs. Only the layout is random.
- Obstacles, enemies and their numbers. Most of all:
  - The frost meter and freeze.
  - Winter-born enemies not freezing and taking +25% from Fire.
  - Enemies dying in thin ice and crevasses.
- The Glacier's difficulty multipliers (HP ×1.3, damage ×1.2, gold ×1.5).

## Phase 15g: Enemy groups

Agreed on 2026-12-26, after Enter the Gungeon: some waves bring enemies that were picked to work well together. It only uses enemies that are already built, and doesn't need 15c, 15d or 15e.

Before this, every wave was a random mix, dealt out so that partners usually arrived 1.5 s apart in random spots. Only the geese came as a team.

In the code a group is a **team** (`EnemyTeam`), as "group" already means the bunches a wave arrives in.

**Built on 2026-12-26**
- [x] **A list per course** (`teams` on the course asset): the enemies, the first hole, and whether it's for route rooms only.
- [x] **Picking:** half of all waves open with one (`teamChance`), and random enemies fill the rest (`CourseGenerator.AddTeam`). Teams have their own random generator, so a hole's layout, enemy count and par are the same with or without them.
- [x] **Arrival:** the whole group arrives first, together. Fillers follow 1.5 s apart, as before.
- [x] **Places** (`RoomController.FormUp`): flags, machines and Snowmen stand at the back, but never further from the ball than they can reach (5 tiles for the Wind Flag). Two of them stand side by side, and the Rake Knight stands 2 tiles in front. None of these ambush: another member does, or nobody.
- [x] **The Umbrella Caddie guards the first kind its group lists,** a tile behind it as seen from the ball. It walks at 1.6 while it does (1.1 otherwise), to keep up with the knight. Once they're gone, it goes back to the middle of the others.
- [x] **All 14 groups.**

**Checks**
- `Tools/Dev/TeamTest.cs` (DevBoot suite "Teams", about 50 s, 66 checks): the lists, the share of waves (49%), same layout and par, and how each group arrives. The umbrella covered the knight 93% of the time, and the machines and the Marshal 100%.
- `Tools/Dev/RoomBench.cs`, mix "team" (every wave has a group) against "new" (none), 7 rooms each on Forest holes 1, 4, 10 and 17:

  | | Random | Group |
  |---|---|---|
  | Seconds per room | 31.3 | 31.4 |
  | Shots | 20.3 | 19.7 |
  | HP lost | 93 | 91 |

  So par stays as it is. The bot doesn't dodge or plan, so a player may still find groups harder. HP lost went up on holes 1 and 4 (14 to 21, and 46 to 72) and not later on; 7 rooms a hole is too few to be sure. The Glacier wasn't benched.
- Open: a hand play-test, tracked in PLAN.md.

**Forest**

| Group | From hole | Enemies | Why they work together | How to beat it |
|---|---|---|---|---|
| **Headwind** | 1 | Wind Flag, pair of geese | The gust shoves the ball around while the geese charge. | Stay behind a tree, which stops the gust, and hit the geese as they waddle. |
| **Whack-a-Gopher** | 1 | Wind Flag, 2 Gophers | Gophers can only be hit for 1.7 s, and the gust spoils that shot. | Kill the flag first. The gophers come to you. |
| **Royal Guard** | 4 | Rake Knight (key), Umbrella Caddie, Ball Machine | The knight blocks the ball, the umbrella weakens blessings, and the machine shoots. | Go round the knight. Any ball hit kills the caddie. |
| **Driving Range** | 4 | 2 Ball Machines (key), Umbrella Caddie | Two fans of balls cross, and the umbrella covers both machines. | Get in close and hit the caddie. |
| **Lost Ball** | 4 | Magpie, Rake Knight | The Magpie likes to drop the ball beside another enemy, so often in reach of the rake. | Shoot again within 1 s, or hit the Magpie for double damage after the drop. |
| **No Standing** | 4 | Laser Flag, 2 Gophers | The laser and the bites both punish a still ball. | Take quick, short shots, or hide from the beam behind cover. |
| **Grounds Crew** | 10 | Robo-Mower, Rake Knight | You want bank shots into the knight's back, but the mower patrols along the walls. | Time the shot behind the mower, and use its short grass to roll further. |
| **Slow Play** | 10, route rooms only | Marshal (key), Umbrella Caddie, Rake Knight | Blessings are the easy way to reach the Marshal, and the umbrella weakens them while the clock runs. | Caddie first, then the Marshal. Leave the knight for last. |

**Glacier**

| Group | From hole | Enemies | Why they work together | How to beat it |
|---|---|---|---|---|
| **Snowball Fight** | 1 | Snowman, 2 Frost Tees | Snowballs push the ball off its spot and into the dashes. | Kill the Snowman so its head rolls through the tees. |
| **Figure Skaters** | 2 | 2 Penguins, Snowman | Two slide paths cross, and snowballs land in the gaps. | Wait for the slides to end, then hit the dizzy penguins. |
| **Curling Team** | 4 | Curling Sweeper, 2 Frost Tees | Its ice lanes make the tees dash twice as far. | Knock its stones back into the tees. |
| **Brain Freeze** | 7 | Ice Wisp, Snowman, Penguin | The first two freeze the ball, then the Penguin slides in. | Hit the wisp just after it blinks. |
| **Snowed In** | 10 | Yeti, Snowman | Ice blocks shelter the ball from the Yeti's pound, but snowballs fly over them. | Use a block for the pound, then move before the snowballs land. |
| **Time Wasters** | 10, route rooms only | Marshal, Ice Wisp, Snowman | The wisp dodges and the frost slows the ball down while the clock runs. | Go straight for the Marshal. |

**Never in one group:** the Wind Flag and the Magpie. The gust keeps moving the ball, and the Magpie only grabs a still one.
