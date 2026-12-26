# Golf Roguelike: Implementation Plan

This is the roadmap for turning the idea in [README.md](README.md) into a full run: 18 generated holes, rooms that lock, golf obstacles, favors, blessings, gold and bosses.

It has two parts: what's **[to do](#to-do)**, phase by phase in build order, and **[where things live](#where-things-live)** in the code. Finished phases are in **[PLAN-HISTORY.md](PLAN-HISTORY.md)**: how they work now, and their full build logs. Any phase number below 15 (7c, 9a, 14b...) is there. A phase moves over once all of it is built.

**Next up:** the hand play-tests under [Still to check](#still-to-check-from-finished-phases), and a first look at the Glacier (bay 2: is ice fun, and are the ten obstacles fair?). 15b is under way: frost, all six enemies and the Icebound elite trait are in. 15c, the Snowplow, is next there. [15f](#15f-unlocks-shop-tabs-and-relics): everything is built and waits for your hand play-test.

## All phases

| Phase | What | State |
|---|---|---|
| 0-14b | Everything before the Glacier, in [PLAN-HISTORY.md](PLAN-HISTORY.md) | Built; 10-14b still have [checks open](#still-to-check-from-finished-phases) |
| **15** | **Glacier Links (course 2)** | **Started: 15a built (needs a hand play-test), 15b under way** |
| 16 | Handicap and ball types | To do |
| 17 | Courses 3 and 4 | To do (outline only) |
| 18 | Final touch-ups | To do (last) |
| Art 0-9 | Redraw every sprite in Aseprite, in [ART-PLAN.md](ART-PLAN.md) | Drawn; **needs your look in the game** |

## Decisions already made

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
- **Art** is drawn in Aseprite (`Tools/ArtGen/Source`) and packed into sheets by `Tools/ArtGen/generate_art.py`:
  - DawnBringer-32 palette, 16 px per unit, point filtering.
  - Re-running the script keeps every prefab reference intact.
- **Camera:** Cinemachine 2.10.7 replaces the old follow script.
- **Damage feedback:** sprites never disappear when hit.
  - The ball pops white, then flashes soft red.
  - Enemies pop white, then flash red.
  - Flashes keep the dark outline, so sprites stay readable.
- **Aiming stays calm.** Enemies don't speed up while the ball sits still for aiming.
- **Stars over an enemy mean it's stunned.** Never show them while it's attacking.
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
- **Courses open power, achievements open looks** (2026-12-26): abilities, upgrades and blessings never wait for an achievement.
- **Blessings unlock by course, never by achievement** (2026-12-26). Opening a course opens every blessing of the elements it lists (`elements` on the course asset).
  - The Glacier opens Winter, and with it anything that needs a Winter blessing owned (Ice Pick, Absolute Zero).
  - Fire, Lightning, Holy, Weapon and Void are open from the start until a later course claims them.
- **Every element has 7 blessings, one per family** (2026-12-26), 42 in all. An element that gains one means every element gains one.
- **Removed, don't bring back:** the Blood element (2026-12-22), the caddie bag and its five Q items, the Backspin blessing, The Range Master boss, the Quick Reset favor, and evolutions that merge two blessings.

---

# To do

Phases are in build order. Build one piece at a time, with the game playable after each.

**Why the Glacier came after Phases 10-14:**
- The Glacier reuses code from earlier phases: Deep Freeze's puck (12), the Wedge's lob (14) and the Rake Knight's front guard (10).
- The Glacier's Fire-versus-Winter rules depend on the final blessing list.

## Still to check from finished phases

- [ ] **One full Forest run by hand** (14b): gold earned (about 1,890 expected for a full clear, plus roughly 200-250 since holes pay more from 2026-12-26), relics found, legendaries, club fitting, the new abilities, and whether the build felt different.
- [ ] **Par 3 holes** (2026-12-25): holes 5 and 16 by hand. Can you spot the ace line without help, is an aim window of 1.5-3 degrees fair, and is 100 gold right?
- [ ] **Ball combat** (2026-12-25): holes 1-4 by hand. Are the early rooms too easy now that kills ready the ball, and are the hole 3 boss and its par (extra 16) fair?
- [ ] **Blessings** (11): all ten new ones, Wormhole above all.
- [ ] **The eleven blessings of 2026-12-26** (11b in [PLAN-HISTORY.md](PLAN-HISTORY.md)): are they fun, and do their icons and effects read? Judge Short Circuit, Last Rites, Stained Glass and Shrapnel by feel, as the bench reads them low.
- [ ] **Evolutions** (12): all 18 remakes. Judge Molten Walls, Afterimage, Deep Freeze, Crystal Bulwark and Mirror Halo by feel, as the bench reads them low.
- [ ] **Relics** (13): Homing Dimples and Solid Core, which change how shots feel.
- [ ] **Relic bench** (13): the 7c bench and one enemy boss, with a bank-shot set and a crit set. The bench bot doesn't bank shots, so the first will read low.
- [ ] **Clubs** (14): the Wedge again, now that its lob is shorter, and a full run each with the Iron and the Wedge.
- [ ] **Balance** (10): par after the evolution remakes, and blessing pace now that chests give relics.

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

- [ ] Build the boss below. It's the Glacier's Golf Cart.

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

### 15d: Enemy bosses

**Tasks**, in build order:
- [ ] **The Snow Baron** (simplest, and it introduces snowball lobs).
- [ ] **The Emperor.**
- [ ] **The Abominable Caddie.**
- [ ] **The Aurora.**
- [ ] **The Skip** (it needs the stone physics from the Curling Sweeper). This is the one to drop: four bosses are enough for holes 3-15.
- [ ] The two-boss fight on hole 24.

The same schedule as the Forest:
- Holes 3, 6, 12 and 15: enemy bosses from the pool, not repeated until all have been met.
- Holes 9 and 18: the Snowplow.
- After hole 18, for ever: an enemy boss on 21, two at once on 24 (the survivor enrages), the hard Snowplow on 27, then the same three again from 30.

Every boss has the half-damage guard outside its openings, as the Forest bosses do.

| Boss | From | Arena | Phase 1 | Phase 2 | Phase 3 | Opening |
|---|---|---|---|---|---|---|
| **The Snow Baron** | Snowman | Standard, drifts in the corners | Three stacked snowballs in a top hat and monocle, leaning on a 1-iron. Stays in the middle and lobs volleys of 3 snowballs at where the ball will stop, leaving drifts. | **Its bottom ball breaks off** and rolls round the arena as a boulder, bouncing off walls. Hit the boulder into the Baron for ×3 damage. | Only the head is left. It bounces round like a ball and spits coal (8 damage each). | "Repacking" for 1.5 s after each volley |
| **The Emperor** | Penguin | Rink (small), two ice blocks | A big penguin with a red sash. Belly-slides in ricochet lines with a path preview. | Calls squads of 3 penguins that slide across in a V. | Slides all the time, leaving a frost trail. The ice cracks: thin-ice patches open into water one by one, so the arena shrinks. | Dizzy for 1.2 s after 3 bounces |
| **The Abominable Caddie** | Yeti | Snowfield: standard, with icicle walls | A giant yeti in a caddie bib, with a golf bag full of icicles. Lumbers after the ball, swipes in a cone, and throws fans of 3 icicle javelins. | **Avalanche roar:** icicles fall along every wall (stay off the walls), and snowballs roll in from the top wall. | Enraged charges in straight lines. A charge into a wall **buries it in the snowbank** for 2 s. | Winded for 1 s after a missed swipe; buried in phase 3 |
| **The Aurora** | Ice Wisp | Ice Pillars: four 2x2 pillars | A floating curtain of green and violet light with two pale eyes. Drifts over everything, freezing the floor under its path, and fires slow homing frost orbs. | **Aurora curtains:** wide ribbons of light sweep across the arena (20 damage, 50 frost). Pillars block them, so hide behind one. | Splits into 3 wisps. Only the bright one takes damage, and it swaps every 4 s. | It dims and sinks to the ground after each volley |
| **The Skip** | Curling Sweeper | Sheet: 26x10, with a house target painted at each end | A curling captain with a broom. Slides giant stones at a target ring painted under the ball (the telegraph). Its sweeping curves the stones. Stones stay as pucks: **hit a stone into the Skip for ×3 damage** (the main damage path). | Two sweeper helpers lay ice lanes, and the stones curve harder. | It rides a stone itself, sliding at the ball. | Stones; it is stunned for 1.5 s when its own stone hits it |

- **Hole 3 pool:** the Snow Baron, the Emperor or the Abominable Caddie, built from enemies you've already met or are about to meet. The Aurora and the Skip join the pool from hole 6.
- **New arenas** in `BossArenas`: `Rink` (`i` for ice cells), `Snowfield` (`d` drift, `I` icicle wall), `IcePillars` (reuses `P`, reskinned), and `Sheet` (`h` house rings).
- `BossKind` gains Snowplow, SnowBaron, Emperor, AbominableCaddie, Aurora and Skip. Each `CourseDefinition` lists its own boss pool.

### 15e: Unlocks, achievements and balance

Finishing hole 18 on the Forest already unlocks the Glacier in the save (9a).

- [ ] Show the course in Card Signed's unlocks (it unlocks nothing else since 2026-12-26).
- [ ] **New achievements** (cut to two cosmetics on 2026-12-26: the shop has plenty; course 3 opens by finishing the Glacier):

  | Achievement | How | Unlocks |
  |---|---|---|
  | Snowplowed | Beat the Snowplow | Nothing |
  | Thin Ice | 25 enemies drowned through thin ice | Snowflake (trail) |
  | Curling Club | 10 kills with launched curling stones | Nothing |
  | Glacier Card | Finish hole 18 on the Glacier | Bobble Hat (hat) |
  | Polar Court | Beat all five Glacier enemy bosses | Nothing |

- [ ] **Benchmarks:**
  - The 8b room benchmark on Glacier holes 1, 5, 10 and 16 (aim for about 10-20% slower than the Forest at the same hole).
  - The no-dodge bot on every Glacier boss.
  - 2,500 generated holes per course for reach, doorway and set-piece checks.
- [ ] Hand play-test: playing on after hole 18. Does it get hard at the right pace (each hole adds +10% HP and +5% damage, compounding), is ×2 gold for ever too much, and is a chance to stop every third hole often enough?
- [ ] Hand play-test: hole cards (do the names land, do the set pieces read?), whether ice is fun or frustrating, and whether frost freezes too often.

**My choices (change if wanted):**
- The course name **Glacier Links** (the sign reads GLACIER), the desert moving to course 3, and course 4 left open.
- Hole cards keep each hole's identity fixed across runs. Only the layout is random.
- All new obstacles, enemies, bosses and numbers above. Most of all:
  - The frost meter and freeze.
  - Winter-born enemies not freezing and taking +25% from Fire.
  - Enemies dying in thin ice and crevasses.
  - The Snowplow's blade blocking ball hits.
- "The Snowplow" stands in for an ice resurfacer, so the boss doesn't use a brand name.
- The Glacier's difficulty multipliers (HP ×1.3, damage ×1.2, gold ×1.5).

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
- [ ] **Your look at the shop:** the 22 looks fit in two rows of smaller slots; are they readable? Is 600 right for a Locker relic?
- [x] **Relics** (2026-12-26): the six new ones and the chest reroll are built, see PLAN-HISTORY.md, "Six relics and the chest reroll". Cold Snap and Avalanche became **Frozen Rope** and **Shotgun Start**, as a Winter blessing and its evolution have the old names.
- [x] **Favors on a scorecard** (2026-12-26): one line per favor on a clipboard instead of cards, see PLAN-HISTORY.md.
- [ ] **Hand play-test of the six relics:** are the numbers right (Curling Stone's 40 damage and 2 tiles, Shotgun Start's 40%)?
- [x] **Five new shop items** (2026-12-26): Scouting Report, Warm-Up, Frequent Shopper, the Hockey Stick and Slide are built, see PLAN-HISTORY.md, "Five new shop items".
- [ ] **Hand play-test of the five shop items:** is the Hockey Stick too good (a rolling ball is ready in 0.8 s instead of 2, for 15% less damage), are its three upgrades fun, and is a 10 s cooldown right for Slide?

## Phase 16: Handicap and ball types

**Tasks**
- [ ] The handicap board, its modifiers and its rewards.
- [ ] Best handicap per course, on the bay signs and in achievement conditions.
- [ ] Ball types, with best scores per type.
- [ ] The course milestones that unlock the ball types (15f's rule: not achievements).
- [ ] A one-time reward for each club at each handicap level, so there's a reason to try every club.

### Handicap

Hades' Pact of Punishment, named for golf. It unlocks after your first finished run. A handicap board in the clubhouse (roll onto it) lists modifiers with ranks:

| Modifier | Per rank | Ranks |
|---|---|---|
| Tough Crowd | Enemy HP +20% | 3 |
| Sharp Tees | Enemy damage +15% | 3 |
| Crowded Course | +1 enemy per wave | 2 |
| Tight Par | Par −1 per hole | 2 |
| Dry Spell | Healing −50% | 2 |
| Elite Tour | Elite chance ×2 | 1 |
| Short Bag | Only 2 blessing slots | 1 |
| No Mulligan | The Mulligan upgrade is off | 1 |

- Each rank adds handicap points: +10% banked gold per point, plus rewards (cosmetics, upgrade-board entries) at 5, 10, 15 and 20 points.
- The best handicap cleared is saved per course and shown on the bay's sign.

### Ball types

Like the characters in Vampire Survivors and Isaac.

- A separate choice from skins, so cosmetics stay purely cosmetic.
- Each type changes stats and starts with one blessing. They're unlocked by course milestones, and best scores are tracked per type.

| Ball | Stats | Starts with |
|---|---|---|
| Standard | – | Nothing |
| Heavy | +35% damage and knockback, −20% roll, −15% damage taken | Fire Explosion |
| Rubber | Wall bounce 0.9, −20% damage | Shuriken |
| Glass | +50% damage, −40% max HP | Chain Lightning |
| Lucky | +Luck, +1 reroll | To decide (was Bloodthirst, removed with Blood) |

## Phase 17: Courses 3 and 4

- [ ] Choose which blessing elements each course opens (Fire for the desert?), and list them on its course asset.
- [ ] Choose what else each course opens (15f). Course 3 could open a sixth blessing slot.
- [ ] Design both courses in full. This is only an outline so far:

| Course | Feel | New hazard | New enemy | Boss |
|---|---|---|---|---|
| 3 Desert Links | Big bunkers | Cacti (contact damage), quicksand | To design (e.g. a sand worm) | To design |
| 4 Seaside or Night Course | Water, or darkness | Tides and crosswinds, or lit areas around lamps | To design | To design |

## Phase 18: Final touch-ups

Last, once everything else is in. Small pieces can still be done earlier as a break from bigger work.

- [ ] **Hole transition:** an iris wipe shaped like the hole, closing on the cup and opening on the next tee. It replaces the plain fade.
- [ ] **Room entry:** a short camera ease-in and a beat before the first wave.
- [ ] **Coin pickup effects.**
- [ ] **Animation:**
  - A steady ~12 fps.
  - Anticipation and recovery frames on attacks (the tee wind-up is done).
  - Animated water tiles.
- [ ] **Art pass:**
  - Every sprite is redrawn: [ART-PLAN.md](ART-PLAN.md) has the rules for new ones.
  - The README art notes (tee spikes, ball upgrades, burn effect) go here.
- [ ] **Small fixes:**
  - The health bar's ball cap still shows the classic ball when another skin is worn.
  - The Golf Cart's ram lane is drawn over the walls where it meets them at an angle.

---

# Where things live

| Area | Files |
|---|---|
| Ball, aiming, abilities and clubs | `Assets/Scripts/Player/` (Ball, BallVisuals, AimPreview, BallAbilities, SpaceItems, SpaceBlock, Clubs, ClubUpgrades); widget in `UI/SpaceItemHud` |
| Blessings | `Assets/Scripts/Abilities/` (AbilityDefinition, EnemyStatus, EnemyShove, one folder per element); assets in `Assets/Resources/Blessings/` and `Assets/Resources/Legendaries/` |
| Hole generation | `Assets/Scripts/Generation/` (BspGenerator, CourseGenerator, CourseDefinition + Courses, LevelLayout, LevelSettings, HoleCards, ObstaclePlanner) |
| Hole loop and scoring | `Assets/Scripts/Hole/` (HoleManager, Cup, FlagPin, TrickShots); results screen in `UI/RunSummary`; choice screens (with Reroll / Banish / Skip) in `UI/ChoiceScreen` |
| Locked rooms | `Assets/Scripts/Rooms/` (RoomController, RakeGate) |
| Tee enemy | `Assets/Scripts/Tee/` (TeeMovement / TeeEnemy, TeeVisuals) |
| Bosses | `Assets/Scripts/Boss/` (BossBase, BossKind + BossCatalog, BossRoom (one or more bosses), GolfCart, CartMine, Caddie, TeeRex, GopherQueen, Windsock, Lighthouse, ArenaPillar, BossArt); arenas (and the finale's per-pair map) in `Generation/BossArenas`; boss bar in `UI/BossBar`; boss holes in `Assets/Resources/Courses/Forest.asset` (`bossHoles`); sprites in `Assets/Resources/BossArt.asset` |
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
