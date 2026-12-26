# Golf Roguelike: Aseprite Art Plan

Replace every sprite in the game with one drawn in Aseprite through the Aseprite MCP server. The game keeps running throughout: a sheet that hasn't been redrawn yet still uses its current art.

The phases are called **Art 0-9** so they don't clash with the phase numbers in [PLAN.md](PLAN.md).

## All phases

| Phase | What | Sheets | Sprites | State |
|---|---|---|---|---|
| **Art 0** | Pipeline and clean-up | – | – | Built 2026-12-23; five leftovers wait for your OK, and the work still needs a commit |
| **Art 1** | Style pilot: the ball, tee, flag, grass and tree | 10 | 42 | Drawn 2026-12-23; **needs your look in the game** |
| Art 2 | Forest course | 28 | 147 | Drawn 2026-12-23; **needs your look in the game** |
| Art 3 | Glacier course | 37 | 188 | Drawn 2026-12-23; **needs your look in the game** |
| Art 4 | Enemies | 25 | 182 | Drawn 2026-12-23; **needs your look in the game** |
| **Size pass** | Seven enemies and bumpers made smaller | (8) | (67) | Drawn 2026-12-24; **needs your look in the game** |
| Art 5 | Bosses | 38 | 259 | Drawn and fought in the game 2026-12-24 (the Snowplow's five sheets, the Snow Baron's four and the Emperor's two 2026-12-26); **needs your look in the game** |
| Art 6 | Blessing and shot effects | 63 | 235 | Drawn and seen in the game 2026-12-24 (the ten new sheets of 2026-12-26 not yet); **needs your look in the game** |
| Art 7 | Cards and icons | 19 | 190 | Drawn and seen in the game 2026-12-24 (the 22 new icons of 2026-12-26 not yet); **needs your look in the game** |
| Art 8 | HUD, clubhouse and shop | 28 | 222 | Drawn and seen in the game 2026-12-24; **needs your look in the game** |
| Art 9 | Final pass, and retire the old drawing code | – | – | Done 2026-12-24 by a test bot; **needs your look in the game** |
| | **Total** | **248** | **1,465** | |

- `Assets/Art` holds 253 sheets. The other 5 are leftovers that the game never shows (see [Art 0](#art-0-pipeline-and-clean-up)).
- Art 0 and Art 1 come first. Art 2-8 can be done in any order, or between phases of PLAN.md.
- **Not included:** the two fonts and TextMesh Pro's sample emoji sheet.

## How it works

All 248 sheets exist only in Aseprite: their old Python drawings were deleted on 2026-12-23 and 2026-12-24. `Tools/ArtGen/generate_art.py` packs them into sheets and writes the slicing, pivots and IDs, and the sprite banks that the game looks sprites up in. No prefab, scene or script reference has to change when a drawing does.

1. Each sheet gets one source file at the same path: `Tee/Tee-Sheet.png` is drawn in `Tools/ArtGen/Source/Tee/Tee-Sheet.aseprite`.
2. Each frame in that file is one sprite, in the order the script already uses. The canvas is one sprite in size.
3. After changing a source, run the script to update the game's sheet.

**Don't delete a source file.** There is no other drawing to fall back on, so the script stops if one is missing. Each source keeps the old art on a hidden `Reference` layer.

**Already checked (2026-12-23):**
- The script's output matches every sheet it makes in `Assets/Art` exactly, slicing included, so re-running it is safe.
- Three sheets (81 frames) went into Aseprite and came back identical. Hidden layers stay out of the export, so the old art can sit in the file as a reference.
- Colliders come from grid cells and code, never from a sprite's shape. New art can't change how the ball bounces.

**Why not put the Aseprite files in `Assets`?** Unity's Aseprite importer is installed. It would import them as new assets with new IDs, and every reference would need re-linking.

## Rules for every sprite

**Must keep, or something breaks:**
- **Canvas size, frame count and frame order.** Code finds sprites by name, and the names go by order.
- **The anchor point.** Feet, pole bases and hinge points stay on the same pixel, or the sprite floats or jumps.
- **Outline colour `#1c131a`.** The damage flash finds the outline by how dark it is. Anything darker than about `#505050` barely flashes, so an enemy's main colours must be lighter than that.
- **Greyscale stays greyscale** where code adds the colour: the card accent, header and glow, the shop slot rim and glow, the button rim, the filled card pip, the aim dots, the lob ring and the magpie's shadow.
- **Tiles must repeat** without a visible seam. Draw them at 16x16; the script adds the 1 px border.

**Style:**
- DawnBringer-32 plus the extra greens, snow and ice colours at the top of the script. They're all in `Tools/ArtGen/Source/palette.gpl`, which the starter command loads into every new source. Add a colour there before using it.
- Light comes from the top left. Use 3-4 shades per material and no soft edges.
- The same subjects as now: this is a better drawing of the same game, not a redesign.
- Danger stays readable. Telegraphs keep their colours (red and yellow for threats), and pickups keep theirs.

**Steps for each sheet:**
1. Create the source from the current sheet: `python Tools/ArtGen/generate_art.py --starter "Tee/Tee-Sheet.png"`. The old art is on a hidden `Reference` layer; draw on `Art`.
2. Silhouette, then flat colours, then shading, then outline. Look at it with `view_sprite` after each step.
3. Animate pose by pose. Check loops with `check_loop_continuity`, and walks with `check_foot_sliding`.
4. Run `lint_sprite` and `get_color_stats` for stray pixels and colours.
5. Run the script, then check the sprite in the game at normal zoom.

**A sheet is done when** it's redrawn (not just the old art imported), passes the checks above, and looks right in the game. Tick its box then.

---

## Art 0: Pipeline and clean-up

No new art yet. The game should look exactly the same afterwards.

- [ ] **Commit the current work first.** The Glacier's frost and Snowman are still uncommitted, and the script rewrites many of the same files.
- [x] **Use Aseprite sources** in `write_sheet` and `overwrite_png`, the two functions that every sheet goes through. A wrong canvas size or frame count stops the script with a clear message, before that sheet is written. A source with nothing drawn yet keeps the old art.
- [x] **New art needs no Python drawing.** A sheet with a source only needs its names and pivot in the script: pass `(count, width, height)` as its frames to `write_sheet`. The script stops if the source is missing, empty or a different size.
- [x] **Starter command:** creates a source from any current sheet, with the frames laid out and the hidden `Reference` layer.
- [x] **Test it:** import one sheet unchanged, run the script, and confirm that git shows no change in `Assets`. Then try a wrong frame count and confirm that it stops.
- [ ] **Delete the leftovers** (needs your OK). `AimRing` and `Healthbar Thicc Shell`, which the script drew, are gone already.

  | File | Why it isn't needed |
  |---|---|
  | `Player/Golfball.png`, `Tee/Golf Tee-export 1.png`, `UI/Level Cards/Ability Card.png` | Nothing uses them |
  | `UI/Level Cards/Ability Card 1.png` | Only on three switched-off objects in SampleScene |
  | `Sprites/MiniGolf.png`, its tiles and `Main.prefab` | Only in SampleScene's old hand-built level, which the game switches off at start |

  The last two also need their objects removed from SampleScene, in the editor.

**From here on, new art goes straight into Aseprite.** That covers the rest of Phase 15: the Penguin, Curling Sweeper, Ice Wisp, Yeti, Snowplow and the Glacier bosses.

## Art 1: Style pilot

One small set that fills a normal screen, to settle the look before the other 217 sheets.

Drawn and installed. The boxes get ticked once they've been checked in the game (Unity wasn't open).

- [x] Shared palette file
- [ ] **Ball:** BallRollX, BallRollY, BallSink (16x16, 4 frames each)
- [ ] **Hole:** Cup (16x16), Flag (32x32, 4 frames)
- [ ] **Ground:** Terrain (16x16, 6 tiles: light and dark fairway, rough, green, sand, tee box)
- [ ] **Tree** (32x32)
- [ ] **Tee enemy** (16x16, 9 frames: idle, wind-up, dash, hurt, death, blink)
- [ ] **Effects:** Dust (5 frames), HitSpark (4 frames), both 16x16
- [ ] **Your review:** before and after screenshots of the same Forest room. Change the style rules above if needed, then carry on.

**Watch for:** the ball is on screen all the time, so its roll must loop smoothly. It has to stand out on grass, sand and snow. The bought ball skins, and the ball on the health bar, keep the old look until Art 8.

## Art 2: Forest course

Drawn and installed. The boxes get ticked once they've been checked in the game. CourseWallCorners came out the same as before, because its pixels have to match the wall caps.

- [ ] **Walls:** CourseWalls, CourseWallCorners (16 tiles each), WallShadow
- [ ] **Edges:** Banks, SandLips (16 tiles each)
- [ ] **Water:** Water (4 frames), Creek (7: bed, plank, grate, 4 flow frames), Splash (6)
- [ ] **Decals** (11)
- [ ] **Plants:** Bush, BeehiveTree (32x32, with and without the hive), Mushroom (3)
- [ ] **Logs:** HollowLog (64x16), RottenLog (48x16, 3)
- [ ] **Machines:** Windmill (32x32, base and blades), Bumper (20x20, 3), Sprinkler (4), Spray (4), Mower (2)
- [ ] **Course furniture:** Furniture (4: bench, ball washer, yardage post, bin), HoleSign (32x28), RakeGate (3), SlopeArrows (4), Burrow
- [ ] **Effects:** Bees (4), Spores (4), Splinters (3), SandPuff (5)

Everything is 16x16 unless a size is given.

**Watch for:**
- The 16 wall and edge tiles are every combination of open sides. Draw one full set of sides and corners, then build the 16 from it.
- The windmill's blades spin around the middle of their canvas, so keep the hub exactly there.
- HoleSign's board must stay blank, because the game writes on it.

**Check:** play a few Forest holes and look for seams and wrong corners.

## Art 3: Glacier course

Drawn and installed. All 23 holes ran in the game on 20 seeds with no missing sprites, and screenshots of the 16 named holes look right (2026-12-23). The boxes get ticked once you've had a look too. GlacierWallCorners came out the same as before, because its pixels have to match the wall caps.

- [ ] **Ground:** GlacierTerrain (6), GlacierIce (2), GlacierThinIce (4 stages of cracking), GlacierWater (4)
- [ ] **Walls:** GlacierWalls, GlacierWallCorners (16 each), GlacierWallShadow
- [ ] **Edges:** GlacierBanks, GlacierDriftLips, GlacierIceLips, GlacierChasmEdges (16 each), GlacierChasm (2)
- [ ] **Decals:** GlacierDecals (14)
- [ ] **Plants and buildings:** GlacierPine, GlacierHut, GlacierHotSpring (32x32), GlacierShrub, GlacierFence
- [ ] **Ice blocks:** GlacierIceBlock, plus its chest and gold versions (3 each)
- [ ] **Hazards:** GlacierIcicles (16x22, 2), GlacierIcicleShadow, GlacierSnowball (4), GlacierSnowCannon (4), GlacierSnowChute, GlacierSkiRamp (32x32), GlacierSkiArrows (4)
- [ ] **Snowy versions of Forest art:** GlacierWindmill (32x32, 2), GlacierBumper (20x20, 3), GlacierFurniture (4), GlacierHoleSign (32x28)
- [ ] **Effects:** SnowSpray (4), IceChips (3), GoldPop (4), GustStreak (12x8, 3), Steam (32x32, 4)

**Watch for:**
- Do Art 2 first, or the last Glacier group has nothing to start from.
- Snow stays a step darker than white, or the ball disappears on it.
- Ice, thin ice and water are all blue, and mixing them up costs the player a stroke. Give each its own brightness. As drawn (0 is black, 1 is white): snow 0.64, ice 0.55, thin ice 0.32, water 0.14.

**Check:** play a few Glacier holes. Can you tell ice from thin ice at a glance?

## Art 4: Enemies

Drawn and installed. Every enemy ran in the game (2026-12-23): wind-ups, attacks, hits, deaths and the five elite badges. The boxes get ticked once you've had a look too. Not seen moving: the ball machine firing up or down, and the magpie swooping and carrying.

- [ ] **Wind Flag and Laser Flag** (48x32, 11 each): they share a pole, so do them together. Effects: WindStreak (12x8, 3), LaserBeam (1x7, 4), LaserHit (8x8, 3)
- [ ] **Gopher** (16x16, 10)
- [ ] **Ball Machine** (24x24, 21, in three directions), with RangeBall (8x8, 2)
- [ ] **Umbrella Caddie** (20x28, 9), with UmbrellaDome (66x66, 2)
- [ ] **Angry Goose** (26x24, 11)
- [ ] **Marshal** (28x22, 8), with MarshalRing (40x40, 24)
- [ ] **Rake Knight** (28x22, 6), with RakeKnightRake (18x16) and RakeKnightCone (48x48)
- [ ] **Magpie** (26x20, 8), with MagpieShadow (16x10)
- [ ] **Robo Mower** (22x16, 4), with MownGrass (16x16)
- [ ] **Snowman** (24x28, 9), with FrostRing (20x20, 24) and FrostShell (14x14)
- [ ] **Penguin** (22x22, 11), new on 2026-12-24. Its slide is seen from above, as it turns to face any way. Its dots are the AimDot, tinted red
- [ ] **Frost Tee** (9 frames, the red tee's poses in ice colours with snow on the rim), with FrostStreak (2: cap and middle), new on 2026-12-24
- [ ] **Curling Sweeper** (26x26, 10), with CurlingStone (12x12, 4), new on 2026-12-24. Its body is the Umbrella Caddie's golf bag, in a bobble hat and scarf
- [ ] **Ice Wisp** (18x20, 12), with IceWispAura (48x48, its rim is the 1.5-tile reach) and IcePatch (20x20), new on 2026-12-26
- [ ] **Yeti** (34x32, 17), with YetiRing (112x112, 6; 56 px reach, 70 degree gap on the right) and YetiRingWarn (112x112), new on 2026-12-26
- [ ] **Elites:** EliteMarkers (9x9, 6: Icebound new on 2026-12-26), IceShell (24x24, 2: whole and cracked, new on 2026-12-26), WarnRing (24x24, 2)

**Watch for:**
- An attack's wind-up frames are how the player knows to dodge. Make them clearer, never subtler.
- Some poses matter to the game: the caddie walks with its umbrella open, and the mower is seen from above because it turns as it drives.
- LaserBeam is 1 px wide because the game stretches it along the beam.
- The two 24-frame rings are timers. Draw the full ring once and fill it frame by frame with a script inside Aseprite.
- Cones, domes and rings show the real danger area, so their edges can't move.

**Check:** fight each enemy once. Every wind-up must read, and every hit must flash.

## Size pass: enemies and bumpers

Some sprites were too big next to the ball, which is only about 5 px wide in the game. These were redrawn smaller on 2026-12-24, on the same canvases and with the same hitboxes. The full-size art is still in each source, on a hidden `Full size` layer.

- [x] **Umbrella Caddie:** 20x28 to 16x22
- [x] **Snowman:** 24x25 to 18x19, and its throwing point moved to match
- [x] **Ball Machine:** 21x24 to 17x18, and its firing points moved to match
- [x] **Magpie:** 23x16 to 18x12
- [x] **Marshal:** 22x20 to 17x16
- [x] **Rake Knight:** 15x22 to 13x18
- [x] **Bumper and GlacierBumper:** 19x19 to 14x15
- [x] **Marshal's timer ring:** lowered from 0.55 to 0.45 in `Marshal.cs`, so it's centred on him again
- [x] **Test in the game** (2026-12-24): all six enemies and the Forest bumper in one room, with no errors
- [ ] **Your look in the game**

**Left at full size:** trees, huts, ramps, springs, ice blocks and logs (they fill the squares they block), hole signs (the text needs the room), and the flag enemies (as tall as the hole's flag). Boss sizes get settled in Art 5.

## Art 5: Bosses

One boss at a time, tested with `Golf > Test Boss`.

- [x] **Golf Cart** (drawn and fought in the game 2026-12-24) (40x36, 19: three directions and the wreck), with Caddie (16x20, 9), CartMine (10x10, 3), CartLane (1x16), CartBoom (16x16, 5)
- [x] **Tee Rex** (drawn and fought in the game 2026-12-24) (40x40, 26), with its crown (12x8), LandingShadow (40x20, 2), Shockwave (96x96, 6), Divot (16x16, 2)
- [x] **Gopher Queen** (drawn and fought in the game 2026-12-24) (40x40, 25), with her tiara (14x9), BigMound (32x24, 2), DirtBurst (40x40, 5), DirtTrail (16x16, 4), DirtClod (12x12, 2), Crumble (16x16, 2)
- [x] **Windsock** (drawn and fought in the game 2026-12-24) (48x24, 17), with its pole (24x36, 2), Tornado (20x28, 4), HurricaneDebris (16x10, 2), WindArrow (32x16)
- [x] **Lighthouse** (drawn and fought in the game 2026-12-24) (32x48, 21), with its top (18x18) and Pillar (32x32, 4)
- [ ] **Snowplow** (Glacier; drawn and fought in the game 2026-12-26, **needs your look in the game**) (48x40, 19: three directions and the wreck), with PolishedIce (16x16), Slush (16x16, 2), Salt (8x8, 2), PlowLight (48x32)
- [ ] **Snow Baron** (Glacier; drawn and fought in the game 2026-12-26, **needs your look in the game**) (40x48, 28: three balls, two balls, the head, and the defeat), with BaronBoulder (28x28, 4), BaronHat (18x14), Coal (8x8, 2)
- [ ] **Emperor** (Glacier; drawn and fought in the game 2026-12-26, **needs your look in the game**) (48x48, 23: the calm and angry penguin, his slide seen from above, and the defeat), with FrostTrail (16x16, 2). His squads use the Penguin's slide and death frames
- [x] **Shared** (drawn and seen in the game 2026-12-24): DizzyStars (16x10, 4), BossBar (104x10, 3 layers)

**Watch for:**
- Tee Rex, the Windsock and the Lighthouse have angry versions of the same poses. Finish the calm set, then recolour it and redraw the face.
- The crown, tiara and lighthouse top are also separate falling pieces, and must match the ones on the body.
- Shockwave's ring shows where it hurts, so keep its size on each frame.
- CartLane is 1 px wide because the game stretches it, like LaserBeam.
- Use the Umbrella Caddie from Art 4 as the base for the Caddie.

**Check:** beat each boss once from the test menu, including its angry phase.

## Art 6: Blessing and shot effects

Drawn, installed and ticked off. All 194 sprites were seen in the game on 2026-12-24, with no errors. AimDot and LobShadow came out the same as before, because there is only one way to draw a 2x2 dot and a plain shadow.

- [x] **Fire:** Ember (4), Fire Explosion (5), Fireball (3), FirePatch (3), HotWall (22x22, 3), PowderPatch (3)
- [x] **Winter:** BlackIce (3), Blizzard (48x48, 3), FrostCrystal (4), FrostNova (48x48, 5), FrostPatch (3), IceBlock (22x22), IceHit (4), IceShard, Icicle (16x40, 9), SnowWave (24x24, 5)
- [x] **Lightning:** BallLightning (4), StaticPatch (3), StoredCharge (3), TeslaNode (4), Zap (4)
- [x] **Holy:** Gavel (88x112, 10), GraceAura (24x24, 4), Halo (2), HolyBurst (48x48, 5), HolyCircle (48x48, 2), LightArrow, LightHit (4), MirrorHalo (60x60, 4), SmiteBeam (16x64, 5), Spirit (4)
- [x] **Void:** BlackHole (48x48, 4), VoidSwirl (48x48, 4), VoidBurst (48x48, 5), VoidHit (4), MarkSigil (3)
- [x] **Weapons:** Boomerang, Caltrop (2), OrbitBlade, Shuriken (2), Sword
- [x] **Golf:** ForeShout (36x20, 8), ForeWave (64x64, 5), SweetStrike (32x32, 6), SweetAura (20x20, 4), BlockAura (22x22, 4)
- [x] **Shots:** AimDot, CritPop (36x20, 8), CritSpark (32x32, 5), PracticeBall (8x8), LobShadow, LobRing (48x48), LobLand (48x48, 5)
- [ ] **New blessings** (drawn 2026-12-26, not yet seen in the game): LavaCrack (48x48, 3), LavaBurst (48x48, 5), LightRay (64x8, 4; even along its length, because the game stretches it), LightPatch (3), Soul (3), Shrapnel, Javelin (16x40, 9; the Icicle's frame plan), DarkMoon (4), EchoRing (32x32, 5), DarkOrb (4)

Everything is 16x16 unless a size is given.

**Watch for:**
- Many of these are on screen at once. Keep them thin and short-lived so the ball and enemies stay visible.
- Fire Explosion is the same drawing as CartBoom (Art 5). Draw it once and copy it. The script writes it as one 80x16 image, so its source is a single wide canvas.
- The game scales rings to the blessing's real reach using the canvas width. Keep each ring the same distance from the canvas edge.
- Projectiles point the way they do now, because the game turns them to face their target.
- Keep each element's colours, as players know them by colour.

- [ ] **Your look in the game:** a run with one blessing from each element, then a crowded late room.

## Art 7: Cards and icons

Drawn, installed and ticked off on 2026-12-24. The cards (common, rare, epic, evolved and legendary), the relic row, the HUD icons and the inventory were checked in the game with no errors. The other icons were checked only as drawings.

- [x] **Card frame:** Card (34x54, 4 layers), CardRims (2), CardRimEvolved, CardRimLegendary, CardShine (12), all 34x54
- [x] **Badges:** BadgeNew (18x9), BadgeRarity (19x9, 2), BadgeEvolved (19x9), BadgeLegendary (30x9), CardPips (4x4, 2)
- [x] **Blessing icons:** CardIcons (58), then EvolvedIcons (45); 11 of each new on 2026-12-26
- [x] **Other icons:** Relics (32; 6 new on 2026-12-26), Legendaries (6), Clubs (5), ClubUpgrades (15), SpaceItems (6)
- [x] **HUD icons:** Coin (16x16, 4), Icons (16x16, 3: stroke, par, heart)

Icons are 12x12 unless a size is given.

**Watch for:**
- At 12x12 there's room for one object, not a scene. Draw every icon by hand, pixel by pixel.
- Match each icon to its effect from Art 6, so do Art 6 first.
- Every evolved icon has the same pink ring and sparkle. Most sit on their base blessing's icon, so finish CardIcons first. The evolutions with a new name (like Powder Trail) have their own drawing.
- The 12x12 icons fill a fixed well on the card, so keep them centred.
- The card's text runs from row 23 to row 44. Keep the rim decorations on the outer rim there, or they touch long lines.

- [ ] **Your look in the game:** open the level-up screen and the inventory. Can you name each blessing from its icon?

## Art 8: HUD, clubhouse and shop

Drawn, installed and ticked off on 2026-12-24. The clubhouse, all five shop tabs, the trophy screen, the chests and reward signs, every skin, hat and trail, the minimap and the scorecard were seen in the game with no errors. Checked only as drawings: the reroll, banish and skip buttons, the XP bar with something in it, and the minimap's reward marks and skull. The health bar's background came out the same as before.

SpaceStand and ClubRack are redrawn too, but nothing in the game shows them now that the inventory does their job.

- [x] **Bars:** the health bar's background, fill and shell (80x16 each), the XP bar's fill and shell (96x16 each)
- [x] **Minimap:** MapFrame (9x9), MapIcons (7x7, 3), MapRewardIcons (7x7, 6)
- [x] **Buttons and marks:** ChoiceButton (12x12, 2), ChoiceActions (9x9, 3), ScoreMarks (15x15, 4)
- [x] **Rewards:** RewardIcons (12x12, 7), Chest (16x16, 3), RewardSign (16x20), RewardPlate (16x16, 2), TrophyIcons (12x12, 2), RelicRays (28x28, 4, greyscale; 2026-12-26), Clipboard (218x122), ClipboardBoxes (8x8, 3), ClipboardMarks (206x23, 9; all 2026-12-26)
- [x] **Clubhouse:** ProShop (64x72), CourseSign (64x32), Scoreboard, TrophyCase, SpaceStand, ClubRack (80x64 each)
- [x] **Shop:** ShopSlot (30x32, 3 layers), ShopIcons (12x12, 14), TrailIcons (24x16, 5)
- [x] **Cosmetics:** BallSkins (16x16, 9 skins of 12 frames), Hats (16x20, 6), Trails (8x8, 56)

**Watch for:**
- The bars' fill area is measured in code. Keep the ball cap and track on the same pixels. Health bar: track x 12-76, y 5-10, and a 12x12 ball at (1, 2). XP bar: fill x 9-86, y 6-9.
- Buttons and the minimap frame stretch from their middle. Keep detail inside the corners: 4 px for buttons, 3 px for the frame.
- Signs and boards have blank areas that the game writes on.
- Seven of the ball skins are recolours of the Art 1 ball. Stopwatch and Ace have their own drawings.
- Hats sit on the ball's top row, so check each one while the ball rolls.

- [ ] **Your look in the game:** a walk round the clubhouse, a purchase, and a look at the HUD at 1920x1080 and in a small window.

## Art 9: Final pass

- [x] Play one full run on each course and note anything that looks out of place next to its neighbours. A test bot went through all 23 holes of both courses on 2026-12-24, fights and bosses included, and photographed them.
- [x] Fix those sprites:
  - **Black Ice** covered the grass like tar, because its patches overlap. It's see-through blue now.
  - **Blizzard**'s solid white swirls turned into thick bars once the blessing was upgraded. They're fainter now.
  - **The lost golf tee and the Glacier's mitten** had black outlines, so they looked like things to pick up. No ground decal has one now.
  - **The text on signs and boards** came out pale, because the game draws world text lighter than its colour. That was one line in `WorldLabel.cs`.
- [x] Delete the Python drawing functions, and keep the parts that slice, name and pack the sheets (done with Art 8, 2026-12-24)
- [x] Run the script once more and confirm that it changes nothing in `Assets`.
- [x] Update the Art lines in PLAN.md, and replace `Tools/ArtGen/preview.png`. It shows all 227 sheets on one page now.
- [ ] **Your look in the game:** one run on each course.

Two things that aren't sprites were fixed too: the banners and boss names have a dark outline, so they read on snow, and the results panel after the bonus holes no longer covers its heading.

---

## My choices (change if wanted)

- **Same subjects, sizes and frame counts**, apart from the size pass. Bigger sprites or more frames would need code changes, so they'd be separate tasks.
- **Same palette**, so new and old art can sit side by side while this is under way.
- **Course before enemies, icons last.** The ground and walls cover most of the screen, so they change the look most.
- **Simple rings, timers and auras** are redrawn too, but with scripts inside Aseprite instead of by hand.
