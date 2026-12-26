# Golf Roguelike: Implementation Plan

What is still to be built, in build order. The idea is in [README.md](README.md). Everything finished, how it works, and [where things live](PLAN-HISTORY.md#where-things-live) in the code are in **[PLAN-HISTORY.md](PLAN-HISTORY.md)**. Any phase not listed here (7c, 9a, 14b, 15a, 15b, 15f, 15g...) is there. A part moves over once all of it is built.

**Next up:** [15d, the Glacier's enemy bosses](#15d-enemy-bosses), starting with the Abominable Caddie, and the [hand play-tests](#hand-play-tests).

| Phase | What | State |
|---|---|---|
| **15** | **Glacier Links (course 2)** | **Under way: 15d and 15e left** |
| 16 | Handicap and ball types | To do |
| 17 | Courses 3 and 4 | To do (outline only) |
| 18 | Final touch-ups | To do (last) |
| Art 0-9 | Redraw every sprite in Aseprite, in [ART-PLAN.md](ART-PLAN.md) | Drawn; **needs your look in the game** |

## Rules for new work

The other decisions, already in the game, are in [PLAN-HISTORY.md](PLAN-HISTORY.md#decisions-already-made).

- Build one piece at a time, with the game playable after each.
- **Art** is drawn in Aseprite (`Tools/ArtGen/Source`) and packed into sheets by `Tools/ArtGen/generate_art.py`:
  - DawnBringer-32 palette, 16 px per unit, point filtering.
  - Re-running the script keeps every prefab reference intact.
- **Aiming stays calm.** Enemies don't speed up while the ball sits still for aiming.
- **Stars over an enemy mean it's stunned.** Never show them while it's attacking.
- **Courses open power, achievements open looks** (2026-12-26): abilities, upgrades and blessings never wait for an achievement.
- **Blessings unlock by course, never by achievement** (2026-12-26). Opening a course opens every blessing of the elements it lists (`elements` on the course asset).
  - The Glacier opens Winter, and with it anything that needs a Winter blessing owned (Ice Pick, Absolute Zero).
  - Fire, Lightning, Holy, Weapon and Void are open from the start until a later course claims them.
- **Every element has 7 blessings, one per family** (2026-12-26), 42 in all. An element that gains one means every element gains one.
- **Removed, don't bring back:** the Blood element (2026-12-22), the caddie bag and its five Q items, the Backspin blessing, The Range Master boss, the Quick Reset favor, and evolutions that merge two blessings.

---

# To do

## Hand play-tests

These parts are built, and wait for you to play them.

- [ ] **First look at the Glacier** (15a, 15b), bay 2: are the ten obstacles and the six enemies fair?
- [ ] **Playing on after hole 18.** Does it get hard at the right pace (each hole adds +10% HP and +5% damage, compounding), is ×2 gold for ever too much, and is a chance to stop every third hole often enough?
- [ ] **Glacier hole cards and frost:** do the names land, do the set pieces read, is ice fun or frustrating, and does frost freeze too often?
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
- [ ] **Your look at the shop:** the 22 looks fit in two rows of smaller slots; are they readable? Is 600 right for a Locker relic?
- [ ] **The six relics of 2026-12-26** (15f): are the numbers right (Curling Stone's 40 damage and 2 tiles, Shotgun Start's 40%)?
- [ ] **The five shop items of 2026-12-26** (15f): is the Hockey Stick too good (a rolling ball is ready in 0.8 s instead of 2, for 15% less damage), are its three upgrades fun, and is a 10 s cooldown right for Slide?
- [ ] **Enemy groups** (15g): do Brain Freeze and Snowed In freeze the ball too often, is Slow Play unfair, and is half of all waves right (`teamChance` on `CourseGenerator.prefab`)?
- [ ] **The Snowplow** (15c), holes 9 and 18 (`Golf > Test Boss`): is the charge fair with 1 s of warning, is the blade fun to play around, and do the snowballs freeze the ball too often? On normal holes, snow on ice now really slows the ball: does that feel right?
- [ ] **The Snow Baron** (15d), Glacier hole 3 (`Golf > Test Boss`): is hitting the boulder into him fun and worth it, is the boulder slow enough to avoid, and is the head's 0.6 s of warning fair on the third hole?
- [ ] **The Emperor** (15d), Glacier hole 3 (`Golf > Test Boss`): are his slides easy to read from the dots, is there always room to dodge his penguins, and is the last phase too much at once (faster slides, frost and breaking ice)? Is a slide that runs on for 7 s too long a wait?

## Phase 15: Glacier Links (course 2)

The tiles, obstacles, hole cards, frost, enemies, unlocks, the Snowplow, the Snow Baron and the Emperor (15a, 15b, 15c, 15f, the start of 15d) are built: see [PLAN-HISTORY.md](PLAN-HISTORY.md#phase-15-glacier-links-course-2). Until 15d is in, the Windsock and the Lighthouse stand in on holes 6, 12, 15, 21 and 24. If the work runs long, drop the Skip boss.

- [ ] **Left over from 15a:** enemies ambushing beside hot springs. Planned, but never built.

### 15d: Enemy bosses

**Tasks**, in build order:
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
| **The Abominable Caddie** | Yeti | Snowfield: standard, with icicle walls | A giant yeti in a caddie bib, with a golf bag full of icicles. Lumbers after the ball, swipes in a cone, and throws fans of 3 icicle javelins. | **Avalanche roar:** icicles fall along every wall (stay off the walls), and snowballs roll in from the top wall. | Enraged charges in straight lines. A charge into a wall **buries it in the snowbank** for 2 s. | Winded for 1 s after a missed swipe; buried in phase 3 |
| **The Aurora** | Ice Wisp | Ice Pillars: four 2x2 pillars | A floating curtain of green and violet light with two pale eyes. Drifts over everything, freezing the floor under its path, and fires slow homing frost orbs. | **Aurora curtains:** wide ribbons of light sweep across the arena (20 damage, 50 frost). Pillars block them, so hide behind one. | Splits into 3 wisps. Only the bright one takes damage, and it swaps every 4 s. | It dims and sinks to the ground after each volley |
| **The Skip** | Curling Sweeper | Sheet: 26x10, with a house target painted at each end | A curling captain with a broom. Slides giant stones at a target ring painted under the ball (the telegraph). Its sweeping curves the stones. Stones stay as pucks: **hit a stone into the Skip for ×3 damage** (the main damage path). | Two sweeper helpers lay ice lanes, and the stones curve harder. | It rides a stone itself, sliding at the ball. | Stones; it is stunned for 1.5 s when its own stone hits it |

- **Pools:** hole 3 deals the Snow Baron or the Emperor, and the Abominable Caddie joins them. Holes 6, 12, 15, 21 and 24 also have the Windsock and the Lighthouse, so every run meets all four. The Aurora and the Skip join from hole 6. Take the two Forest bosses out as these come in.
- **New arenas** in `BossArenas` (`Rink`, `SmallRink`, `i` ice cells and `B` ice blocks are there already): `Snowfield` (`d` drift, `I` icicle wall), `IcePillars` (reuses `P`, reskinned), and `Sheet` (`h` house rings).
- `BossKind` gains AbominableCaddie, Aurora and Skip. Each `CourseDefinition` lists its own boss pool.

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

**My choices (change if wanted):**
- All bosses and numbers above.

## Phase 16: Handicap and ball types

**Tasks**
- [ ] The handicap board, its modifiers and its rewards.
- [ ] Best handicap per course, on the bay signs and in achievement conditions.
- [ ] Ball types, with best scores per type.
- [ ] The course milestones that unlock the ball types (not achievements: see [the rules](#rules-for-new-work)).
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
- [ ] Choose what else each course opens (`UnlockStages.All`, 15f in [PLAN-HISTORY.md](PLAN-HISTORY.md)). Course 3 could open a sixth blessing slot.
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

