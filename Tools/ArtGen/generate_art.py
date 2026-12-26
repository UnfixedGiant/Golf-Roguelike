"""
Golf Roguelike - pixel art generator.

Packs every sprite sheet in the project's palette (DawnBringer 32 plus the
existing MiniGolf grass greens), then writes Unity .meta files next to each PNG with:
  * 16 pixels per unit, point filtering, no compression (matches the existing art)
  * sprite mode Multiple, sliced into frames, with stable GUIDs and sprite fileIDs
    (derived from the file path / sprite name) so prefabs can reference them and
    regenerating never breaks those references.

Usage (from the repository root):
    python Tools/ArtGen/generate_art.py            # write PNG + meta into Assets/Art
    python Tools/ArtGen/generate_art.py --preview  # also write a scaled contact sheet

Every sheet is drawn in Aseprite and listed here with its (count, width, height): one sprite per frame,
in the sheet's order, in the file at the same path under Tools/ArtGen/Source. For a new sheet, add its
write_sheet line and make an empty source with:
    python Tools/ArtGen/generate_art.py --starter "Enemies/NewEnemy-Sheet.png"
Re-run after changing either.
"""
import hashlib
import math
import os
import subprocess
import sys
import tempfile

from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Art")

# ---------------------------------------------------------------- helpers
def hexc(h, a=255):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)

CLEAR = (0, 0, 0, 0)


def canvas(w=16, h=16):
    return Image.new("RGBA", (w, h), CLEAR)


# ---------------------------------------------------------------- clubhouse (main menu level)
SHOP_W, SHOP_H = 64, 72      # 4 tiles wide; 3.5 tiles of stall over the wall + 1 tile of doormat
SHOP_BASE = 56               # first row of the doormat = the wall/floor boundary (the sprite's pivot)


# ---------------------------------------------------------------- flag enemies
# Flags are drawn on a 32x32 canvas (pole at x=15-16, foot at y=29.5, cloth flying right), then
# placed on a 48 px wide frame so the toppling death frames fit. The game flips the sprite to
# face the ball. Gusts and beams come from (21, 9), in drawing pixels.
FLAG_W, FLAG_H = 48, 32
FLAG_PAD = 8
FLAG_POLE_X = 15


FLAG_NAMES = ["Idle0", "Idle1", "Idle2", "Idle3", "Windup0", "Windup1", "Attack0", "Attack1",
              "Death0", "Death1", "Death2"]


# ---------------------------------------------------------------- gopher
GOPHER_NAMES = ["Mound0", "Mound1", "Rise0", "Rise1", "Up0", "Up1", "Bite", "Dive", "Death0", "Death1"]


# ---------------------------------------------------------------- ball machine (driving range dispenser)
# 24x24 frames, the foot of the machine on the pivot (12, 21.5). Three chute positions: "side"
# (pointing right; flipped in game for left), "up" (a tube rising behind the cabinet, away from
# the camera) and "down" (a port on the cabinet's front, towards the camera). Muzzles in pixels:
# side (20.5, 17), up (18.5, 7), down (12, 20).
MACHINE_W = 24


MACHINE_NAMES = ["Idle0", "Idle1", "Windup0", "Windup1", "Attack0", "Attack1", "Death0", "Death1", "Death2"]
MACHINE_AIM_NAMES = ["Idle0", "Idle1", "Windup0", "Windup1", "Attack0", "Attack1"]


# ---------------------------------------------------------------- golf cart boss
# 40x36 frames in the ball machine's 3/4 view, pivot on the middle of the wheel footprint
# (CART_PIVOT). Three views: "Side" (driving right; flipped in game for left), "Up" (driving away
# from the camera: the back, with the golf bag) and "Down" (driving at the camera: the angry face).
CART_W, CART_H = 40, 36
CART_FOOT = (20, 29.5)
CART_PIVOT = (CART_FOOT[0] / CART_W, (CART_H - CART_FOOT[1]) / CART_H)
CART_NAMES = [f"Cart_{view}{pose}{i}" for view in ("Side", "Up", "Down") for pose in ("Drive", "Rev", "Stun")
              for i in range(2)] + ["Cart_Wreck0"]


# ---------------------------------------------------------------- snowplow boss (Glacier)
# 48x40 frames, the Golf Cart's views and pose order; pivot on the ground middle, so the 35x21 px
# solid box ends at the bottom of the canvas. The wreck is the side view, blade torn off.
PLOW_W, PLOW_H = 48, 40
PLOW_FOOT = (24, 30)
PLOW_PIVOT = (PLOW_FOOT[0] / PLOW_W, (PLOW_H - PLOW_FOOT[1]) / PLOW_H)
PLOW_NAMES = [n.replace("Cart_", "Plow_") for n in CART_NAMES]


# ---------------------------------------------------------------- The Snow Baron (Phase 15d enemy boss, Glacier)
# 40x48 frames facing right (flipped in game), pivot on the ground middle. Three stacked balls (Full*), two
# once the bottom one rolls off (Top*, BaronBoulder*), then only the head (Head*).
BARON_PIVOT = (0.5, 2.5 / 48)
BARON_POSES = ["Idle0", "Idle1", "Throw0", "Throw1", "Pack0", "Pack1", "Hurt"]
BARON_NAMES = (["Baron_Full" + p for p in BARON_POSES] + ["Baron_Top" + p for p in BARON_POSES]
               + ["Baron_Head" + p for p in ("Idle0", "Idle1", "Roll0", "Roll1", "Roll2", "Roll3", "Spit0", "Spit1",
                                             "Pack0", "Pack1", "Hurt")]
               + ["Baron_Death0", "Baron_Death1", "Baron_Corpse0"])


# ---------------------------------------------------------------- The Emperor (Phase 15d enemy boss, Glacier)
# The Penguin's boss: 48x48, pivot in the middle like the Penguin's. Standing frames face right (flipped in game),
# their outline ending 19 px under the middle; the slides are seen from above, heading right, and turned in game.
EMPEROR_NAMES = (["Emperor_" + p for p in ("Waddle0", "Waddle1", "Waddle2", "Waddle3", "Windup0", "Windup1", "Slide0",
                                           "Slide1", "Dizzy0", "Dizzy1", "Call0", "Call1", "Hurt")]
                 + ["EmperorRage_" + p for p in ("Windup0", "Windup1", "Slide0", "Slide1", "Dizzy0", "Dizzy1", "Hurt")]
                 + ["Emperor_Death0", "Emperor_Death1", "Emperor_Corpse0"])


# The caddie: a walking golf bag in a visor cap, 16x20, pivot between its feet.
CADDIE_W, CADDIE_H = 16, 20
CADDIE_PIVOT = (8 / CADDIE_W, 1.5 / CADDIE_H)
CADDIE_NAMES = ["Idle0", "Idle1", "Whistle0", "Whistle1", "Run0", "Run1", "Hop0", "Death0", "Death1"]


# The Umbrella Caddie: the caddie under a red and white golf umbrella, 20x28, pivot between its feet.
UMBRELLA_W, UMBRELLA_H = 20, 28
UMBRELLA_PIVOT = (10 / UMBRELLA_W, 1.5 / UMBRELLA_H)
UMBRELLA_NAMES = ["Idle0", "Idle1", "Walk0", "Walk1", "Open0", "Open1", "Open2", "Death0", "Death1"]


# The Angry Goose: a Canada goose seen from the side, facing right, 26x24, pivot at the middle of its body.
GOOSE_W, GOOSE_H = 26, 24
GOOSE_PIVOT = (12 / GOOSE_W, 8 / GOOSE_H)
GOOSE_NAMES = ["Waddle0", "Waddle1", "Honk0", "Honk1", "Charge0", "Charge1", "Flap0", "Flap1", "Death0", "Death1", "Anger"]


# The Marshal: a course marshal in a white cap and hi-vis vest, whistle in hand, 28x22 (room to topple), pivot between his feet.
MARSHAL_W, MARSHAL_H = 28, 22
MARSHAL_PIVOT = (14 / MARSHAL_W, 1.5 / MARSHAL_H)
MARSHAL_NAMES = ["Idle0", "Idle1", "Walk0", "Walk1", "Whistle0", "Whistle1", "Death0", "Death1"]


# The Rake Knight: a groundskeeper in dungarees with a bucket for a helmet, 28x22 (room to topple), pivot at the middle of his body.
KNIGHT_W, KNIGHT_H = 28, 22
KNIGHT_PIVOT = (14 / KNIGHT_W, 9 / KNIGHT_H)
KNIGHT_NAMES = ["Idle0", "Idle1", "Walk0", "Walk1", "Death0", "Death1"]


MAGPIE_NAMES = ["Fly0", "Fly1", "Swoop0", "Swoop1", "Carry0", "Carry1", "Death0", "Death1"]


# The Robo-Mower: a little green robot from above, facing right, blades out in front, 22x16.
ROBO_MOWER_NAMES = ["Drive0", "Drive1", "Death0", "Death1"]


# ---------------------------------------------------------------- Tee Rex (Phase 8c enemy boss)
# A 2x2-tile tee in royal purple with a tiny crown; phase 3 swaps in the tees' own red (TeeRexRage_*).
# 40x40 frames, the 32x32 body drawn at (4, 6) so stretched and toppling frames aren't cut off.
# The pivot is on the body's middle (TREX_PIVOT), so dashes can tilt it round its centre.
TREX_POSES = ["Idle0", "Idle1", "Windup0", "Windup1", "Dash0", "Dash1", "Dizzy0", "Dizzy1", "Crouch0", "Air0", "Land0"]
TREX_PIVOT = (0.5, 18 / 40)
TREX_NAMES = (["TeeRex_" + p for p in TREX_POSES] + ["TeeRexRage_" + p for p in TREX_POSES]
              + ["TeeRex_Death0", "TeeRex_Death1", "TeeRex_Death2", "TeeRex_Corpse0"])


# ---------------------------------------------------------------- Gopher Queen (Phase 8c enemy boss)
# A 2x2-tile gopher in a red, ermine-trimmed cape with a gold tiara. 40x40 frames, the pivot on the
# middle of her burrow (QUEEN_HOLE), which every frame draws so she lines up with the burrow prop.
QUEEN_W = 40
QUEEN_HOLE = (19.5, 33.5)
QUEEN_PIVOT = (0.5, (QUEEN_W - QUEEN_HOLE[1]) / QUEEN_W)
QUEEN_POSES = ["Up0", "Up1", "Spit0", "Spit1", "Bite", "Hurt", "Roar"]
QUEEN_NAMES = (["GopherQueen_" + p for p in QUEEN_POSES] + ["GopherQueenRage_" + p for p in QUEEN_POSES]
               + ["GopherQueen_" + p for p in ("Mound0", "Mound1", "Rise0", "Rise1", "Dive", "Dizzy0", "Dizzy1",
                                               "Death0", "Death1", "Death2", "Burrow")])


# ---------------------------------------------------------------- The Windsock (Phase 8c enemy boss)
# A giant windsock in the middle of the arena: a pole on a round concrete base (the body, which the
# ball hits) and an orange and white striped sock that swivels round the pole's collar. The sock is
# drawn flying right with its pivot on the hoop (SOCK_PIVOT); the game rotates it to the wind and
# mirrors it when it points left, so the face never hangs upside down.
POLE_W, POLE_H = 24, 36
POLE_FOOT = (11.5, 31.5)          # the middle of the base: the boss's position
POLE_PIVOT = (POLE_FOOT[0] / POLE_W + 0.5 / POLE_W, (POLE_H - POLE_FOOT[1]) / POLE_H)
SOCK_W, SOCK_H = 48, 24
SOCK_HOOP = (3, 11.5)
SOCK_PIVOT = (SOCK_HOOP[0] / SOCK_W, (SOCK_H - SOCK_HOOP[1]) / SOCK_H)
WINDSOCK_POSES = ["Blow0", "Blow1", "Blow2", "Blow3", "Breath0", "Breath1", "Hurt"]
WINDSOCK_NAMES = (["Windsock_" + p for p in WINDSOCK_POSES] + ["WindsockRage_" + p for p in WINDSOCK_POSES]
                  + ["Windsock_Limp0", "Windsock_Limp1", "Windsock_Torn"])


# ---------------------------------------------------------------- The Lighthouse (Phase 8c enemy boss)
# A red and white lighthouse on a rock in the middle of the arena. Its lamp is a great eye (the laser
# flag's, grown up): lit while it watches, bright while it charges, white hot while it fires, and
# shut and steaming while it cools down (its opening). The roof's brim dips in the middle like a
# frown. 32x48 frames, the pivot on the middle of the rock (LIGHT_FOOT); the eye is at (15.5, 10).
# Phase 3 (LighthouseRage_*) turns the white stripes black and the eye red.
LIGHT_W, LIGHT_H = 32, 48
LIGHT_FOOT = (15.5, 42.5)
LIGHT_PIVOT = ((LIGHT_FOOT[0] + 0.5) / LIGHT_W, (LIGHT_H - LIGHT_FOOT[1] - 0.5) / LIGHT_H)
LIGHTHOUSE_POSES = ["Idle0", "Idle1", "Charge0", "Charge1", "Fire0", "Fire1", "Dark0", "Dark1", "Hurt"]
LIGHTHOUSE_NAMES = (["Lighthouse_" + p for p in LIGHTHOUSE_POSES] + ["LighthouseRage_" + p for p in LIGHTHOUSE_POSES]
                    + ["Lighthouse_Crack0", "Lighthouse_Crack1", "Lighthouse_Stump"])


# The arena's stone pillars: each is a 2x2 block of 'P' cells (big enough that a ball can hide in the
# shadow it casts from The Lighthouse's beams). 32x32, the pivot on the middle of the plinth
# (PILLAR_FOOT), which sits on the block's centre. Pillar0 whole, 1 cracked, 2 badly cracked, 3 rubble.
PILLAR_W, PILLAR_H = 32, 32
PILLAR_FOOT = (15.5, 24.5)
PILLAR_PIVOT = ((PILLAR_FOOT[0] + 0.5) / PILLAR_W, (PILLAR_H - PILLAR_FOOT[1] - 0.5) / PILLAR_H)


# ---------------------------------------------------------------- minimap (Phase 8)
# The frame is 9x9 and 9-sliced with a 3 px border (MAP_FRAME_BORDER): a dark outline with rounded
# corners, a light rim (brightest along the top) and a dark inner line. Its middle is clear: the map
# shows through it.
MAP_FRAME_BORDER = 3


# ---------------------------------------------------------------- run summary UI (Phase 7a)
# Small 9-sliced buttons under the choice cards (Reroll / Banish / Skip), in the card style: the
# outline and dark body (Btn_Base, drawn as is) and a bevelled rim in greys (Btn_Rim) that the UI
# tints with the action's colour. 12x12 with a 4 px border.
BTN_BORDER = 4


# The clubhouse scoreboard: a board on two posts standing on the top wall, like the pro shop, with
# a mat one tile down on the fairway (rolling onto it opens the full scoreboard). The dark board is
# left blank for world-space text (the course bests and the last run).
BOARD_W, BOARD_H = 80, 64
BOARD_BASE = 48              # first row of the mat = the wall/floor boundary (the sprite's pivot)


# ---------------------------------------------------------------- choice cards (favors + blessings)
# Drawn in Tools/ArtGen/Source/UI/Cards. A card is four stacked layers drawn at the same size (34x54: a 32x52 card plus a 1px glow margin):
#   CardBase   - outline, dark body, icon socket (drawn as is)
#   CardAccent - rim, socket ring, rivets, dividers in greys; tinted with the card's accent colour
#   CardHeader - the header band in greys; tinted with a darkened accent (darker for bright accents)
#   CardGlow   - a 1px halo outside the outline; tinted and faded in on hover
# The UI places text and pips by these art coordinates (ChoiceScreen.CardArt), so keep them in step.


# ---------------------------------------------------------------- card rarity (Phase 7c)
# Rare and Epic cards lay a pre-coloured rim over the tinted accent rim (so the element colour
# still shows in the header and socket), a corner badge with the rarity word, and Epic cards a
# shine that sweeps across the card now and then.
CARD_SHINE_FRAMES = 12


# ---------------------------------------------------------------- icon names
# The icons are drawn in Tools/ArtGen/Source/UI, in this order. Code finds each one by name.
CARD_ICON_NAMES = ["Icon_" + n for n in (
    "PowerDrive", "ToughShell", "RubberCore", "OnTheMove", "WaterBreak", "FireExplosion", "InfernalSpinner",
    "IceNova", "FrostTrail", "ChainLightning", "ThunderStrike", "SecondWind", "Finish", "Bonus",
    "ThickSkin", "SmoothRoll", "SponsorDeal", "QuickStudy", "HaloWard", "Sanctuary", "Boomerang",
    "FlyingSword", "Shuriken", "Fireball", "IceShards", "BallLightning", "FireTrail", "StaticTrail",
    "FrostOrbit", "WhirlingBlades", "Smite", "Blizzard", "Combustion", "LuckyTee", "Fore", "EagleEye",
    "SweetSpot", "ColdSnap", "Frostbite", "TeslaCoil", "Overcharge", "GuardianAngel", "Caltrops",
    "GravityWell", "Hex", "Wormhole", "BlackHole", "SearingStrike", "Eruption", "ShortCircuit", "StainedGlass",
    "LastRites", "PilgrimsPath", "Shrapnel", "Javelin", "DarkMoon", "Echo", "DarkMatter")]
RELIC_NAMES = ["Icon_" + n for n in (
    "SolidCore", "SpringLoadedCore", "BankStatement", "FollowThrough", "DoubleEagle", "DownTheMiddle",
    "ProvisionalBall", "LuckyBallMarker", "TrickShotManual", "CrackedDriver", "HomingDimples",
    "RangeBucket", "ClosingPutt", "QuickDraw", "BunkerBuster", "Headcover", "CoinOpBall", "SecondCaddie",
    "IcePick", "Matchbook", "JumperCables", "PrayerBeads", "Whetstone", "LooseGravity", "PracticeSwing",
    "MatchingSet", "Thermos", "IceBucket", "SnowballEffect", "CurlingStone", "FrozenRope", "ShotgunStart")]
LEGENDARY_NAMES = ["Icon_" + n for n in (
    "EternalFlame", "AbsoluteZero", "Thunderhead", "Grace", "FullBag", "BlackHoleInOne")]
UPGRADE_NAMES = ["Upgrade_" + n for n in (
    "Blade", "ShortGame", "LongPutter", "BigDog", "LightShaft", "TeeItHigh", "Forged", "Stinger",
    "FollowUp", "FlopShot", "SkipShot", "SandWedge", "OneTimer", "SlapShot", "HatTrick")]
CLUB_NAMES = ["Club_" + n for n in (
    "Putter", "Driver", "Iron", "Wedge", "HockeyStick")]
SPACE_NAMES = ["Space_" + n for n in (
    "Bump", "Stop", "Block", "DeepBreath", "Drop", "Slide")]


# ---------------------------------------------------------------- blessing evolutions (Phase 7c)
# A maxed blessing evolves into a stronger version of itself. Its card gets a prismatic rim (drawn
# untinted over the accent layer, like the rarity rims), an EVO corner badge and the Epic shine;
# every blessing gets an evolved icon, Icon_<Name>Evo.
EVO_BLESSINGS = ["InfernalSpinner", "FireExplosion", "Fireball", "FireTrail", "Combustion",
                 "IceNova", "IceShards", "FrostTrail", "FrostOrbit", "Blizzard", "ColdSnap", "Frostbite",
                 "ChainLightning", "ThunderStrike", "BallLightning", "StaticTrail", "TeslaCoil", "Overcharge",
                 "HaloWard", "Sanctuary", "Smite", "GuardianAngel",
                 "Boomerang", "FlyingSword", "Shuriken", "WhirlingBlades", "Caltrops",
                 "GravityWell", "Hex", "Wormhole", "BlackHole",
                 "Fore", "EagleEye", "SweetSpot",
                 "SearingStrike", "Eruption", "ShortCircuit", "StainedGlass", "LastRites", "PilgrimsPath",
                 "Shrapnel", "Javelin", "DarkMoon", "Echo", "DarkMatter"]


# ---------------------------------------------------------------- gavel (Phase 12)
GAVEL_W, GAVEL_H, GAVEL_X, GAVEL_Y = 88, 112, 43.5, 66.0     # the blow lands at (GAVEL_X, GAVEL_Y)


# ---------------------------------------------------------------- pro shop stock
# Hats are 16x20: the bottom 16 rows line up with the ball's 16x16 frame (pivot 0.5, 0.4), so a
# hat is a child of the ball's sprite and rides its squash and stretch. The ball's top row is y 8.
HAT_W, HAT_H = 16, 20
HAT_PIVOT = (0.5, 8 / HAT_H)


# ---------------------------------------------------------------- run rewards (Phase 7b)
SIGN_W, SIGN_H = 16, 20


PREVIEW_ONLY = False


# ---------------------------------------------------------------- Aseprite sources
SOURCE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Source")
ASEPRITE = os.environ.get("ASEPRITE_PATH", "C:/Program Files (x86)/Steam/steamapps/common/Aseprite/Aseprite.exe")
USED_SOURCES = set()
STARTER = None       # --starter: the sheet to make a source for


def source_path(rel):
    return os.path.normpath(os.path.join(SOURCE, os.path.splitext(rel)[0] + ".aseprite"))


def drawn_frames(rel, frames):
    """The sheet's frames from its Aseprite source, or `frames` if it has none. Art that only exists
    in Aseprite passes (count, width, height) instead: what the source must hold."""
    drawn_here = not isinstance(frames, tuple)
    if not drawn_here:
        count, *size = frames
        frames = [canvas(*size)] * count
    if rel == STARTER:
        make_starter(rel, frames)
    path = source_path(rel)
    if not os.path.exists(path):
        if not drawn_here:
            raise SystemExit(f"{rel}: its art is in Aseprite, but there is no source at {path}")
        return frames
    USED_SOURCES.add(path)
    with tempfile.TemporaryDirectory() as tmp:
        subprocess.run([ASEPRITE, "-b", path, "--save-as", os.path.join(tmp, "f_{frame}.png")], check=True)
        drawn = []
        for i in range(len(os.listdir(tmp))):
            with Image.open(os.path.join(tmp, f"f_{i}.png")) as im:
                drawn.append(im.convert("RGBA"))
    if len(drawn) != len(frames):
        raise SystemExit(f"{path}: {len(drawn)} frames, but {rel} needs {len(frames)}")
    if drawn[0].size != frames[0].size:
        raise SystemExit(f"{path}: canvas {drawn[0].size}, but {rel} needs {frames[0].size}")
    if not any(im.getbbox() for im in drawn):
        if not drawn_here:
            raise SystemExit(f"{path}: nothing is drawn in it")
        print(f"{rel}: nothing drawn in its source yet, keeping the old art")
        return frames
    return drawn


def make_starter(rel, frames):
    path = source_path(rel)
    if os.path.exists(path):
        raise SystemExit(f"{path} already exists")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        sheet = os.path.join(tmp, "strip.png")
        strip(frames).save(sheet)
        args = {"strip": sheet, "w": frames[0].width, "h": frames[0].height, "out": path,
                "palette": os.path.join(SOURCE, "palette.gpl")}
        subprocess.run([ASEPRITE, "-b"] + [a for k, v in args.items() for a in ("--script-param", f"{k}={v}")]
                       + ["--script", os.path.join(os.path.dirname(SOURCE), "starter.lua")], check=True)
    if not os.path.exists(path):
        raise SystemExit(f"Aseprite did not write {path}")
    print("source:", path, f"({len(frames)} frames)")
    sys.exit()


def overwrite_png(rel, image, allow_resize=False):
    """Redraw one of the user's original PNGs in place, keeping its .meta (and so every reference).
    image: the drawn image, or (1, width, height) if the art only exists as an Aseprite source
    allow_resize: only for Single-mode sprites, whose rect follows the texture size."""
    image = drawn_frames(rel, image if isinstance(image, tuple) else [image])[0]
    path = os.path.join(ART, rel)
    if PREVIEW_ONLY:
        os.makedirs(os.path.dirname(path), exist_ok=True)
        image.save(path)
        REGISTRY.append(("Assets/Art/" + rel, "(preview)", image))
        return
    if not os.path.exists(path + ".meta"):
        raise SystemExit(f"{rel}: expected an existing .meta - refusing to create a new asset here")
    old = Image.open(path)
    if old.size != image.size and not allow_resize:
        raise SystemExit(f"{rel}: size {image.size} != existing {old.size}")
    old.close()
    image.save(path)
    REGISTRY.append(("Assets/Art/" + rel, "(kept)", image))


def strip(frames):
    w, h = frames[0].size
    out = canvas(w * len(frames), h)
    for i, f in enumerate(frames):
        out.paste(f, (i * w, 0))
    return out


# ---------------------------------------------------------------- Unity meta writer
META_HEAD = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 2
  spriteExtrude: 1
  spriteMeshType: {mesh}
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 16
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
"""
PLATFORM = """  - serializedVersion: 3
    buildTarget: {target}
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
"""
SPRITE = """    - serializedVersion: 2
      name: {name}
      rect:
        serializedVersion: 2
        x: {x}
        y: {y}
        width: {w}
        height: {h}
      alignment: {align}
      pivot: {{x: {px}, y: {py}}}
      border: {{x: {bl}, y: {bb}, z: {br}, w: {bt}}}
      outline: []
      physicsShape: []
      tessellationDetail: 0
      bones: []
      spriteID: {sid}
      internalID: {iid}
      vertices: []
      indices:
      edges: []
      weights: []
"""
META_TAIL = """    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable:
{table}  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""
FOLDER_META = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def stable_guid(key):
    return hashlib.md5(("golf-roguelike:" + key).encode()).hexdigest()


def stable_id(key):
    # Positive 62-bit id; Unity stores sprite fileIDs as int64.
    return int(hashlib.sha1(key.encode()).hexdigest()[:15], 16)


def ensure_folder(path):
    """Create a folder under Assets with a stable .meta (written before the folder)."""
    path = os.path.normpath(path)
    parent = os.path.dirname(path)
    if not os.path.isdir(parent):
        ensure_folder(parent)
    meta = path + ".meta"
    if not os.path.exists(meta):
        rel = os.path.relpath(path, ROOT).replace("\\", "/")
        with open(meta, "w", newline="\n") as f:
            f.write(FOLDER_META.format(guid=stable_guid(rel)))
    os.makedirs(path, exist_ok=True)


def extrude(frame, pad):
    """Copy the frame's outer rows/columns outwards by `pad` pixels (a bleed gutter)."""
    if pad <= 0:
        return frame
    w, h = frame.size
    out = canvas(w + 2 * pad, h + 2 * pad)
    out.paste(frame, (pad, pad))
    for i in range(pad):
        out.paste(frame.crop((0, 0, w, 1)), (pad, i))                      # top
        out.paste(frame.crop((0, h - 1, w, h)), (pad, h + pad + i))        # bottom
    for i in range(pad):
        out.paste(out.crop((pad, 0, pad + 1, h + 2 * pad)), (i, 0))        # left (incl. corners)
        out.paste(out.crop((w + pad - 1, 0, w + pad, h + 2 * pad)), (w + pad + i, 0))  # right
    return out


def write_sheet(rel, frames, columns=None, pivot=None, names=None, tiles=False, borders=None):
    """Pack frames (all the same size) into a sheet and write PNG + .meta.

    rel     : path under Assets/Art, e.g. "Player/BallRollX-Sheet.png"
    frames  : the drawn frames, or (count, width, height) if the art only exists as an Aseprite source
    columns : frames per row (default: all in one row)
    pivot   : (x, y) normalised custom pivot, default centre
    names   : optional sprite names (default <file>_<index>)
    tiles   : use FullRect meshes (tilemaps), and give every frame a 1px extruded border
              so neighbouring frames can't bleed into tile seams when the camera isn't
              at an exact pixel-perfect scale (odd window sizes)
    borders : optional {sprite name: (left, bottom, right, top)} 9-slice borders in pixels
    """
    frames = drawn_frames(rel, frames)
    fw, fh = frames[0].size
    columns = columns or len(frames)
    rows = math.ceil(len(frames) / columns)
    pad = 1 if tiles else 0
    cw, ch = fw + 2 * pad, fh + 2 * pad
    sheet = canvas(cw * columns, ch * rows)
    for i, fr in enumerate(frames):
        sheet.paste(extrude(fr, pad), ((i % columns) * cw, (i // columns) * ch))
    path = os.path.join(ART, rel)
    ensure_folder(os.path.dirname(path))
    base = os.path.splitext(os.path.basename(rel))[0]
    rel_key = "Assets/Art/" + rel.replace("\\", "/")
    sprites, table = [], []
    for i in range(len(frames)):
        name = names[i] if names else f"{base}_{i}"
        col, row = i % columns, i // columns
        iid = stable_id(rel_key + ":" + name)
        bl, bb, br, bt = (borders or {}).get(name, (0, 0, 0, 0))
        sprites.append(SPRITE.format(
            bl=bl, bb=bb, br=br, bt=bt,
            name=name, x=col * cw + pad, y=(rows - 1 - row) * ch + pad, w=fw, h=fh,
            align=9 if pivot else 0, px=pivot[0] if pivot else 0, py=pivot[1] if pivot else 0,
            sid=stable_guid(rel_key + ":sprite:" + name), iid=iid))
        table.append(f"      {name}: {iid}\n")
        SPRITE_IDS[name] = (stable_guid(rel_key), iid)
    meta = META_HEAD.format(guid=stable_guid(rel_key), mesh=0 if tiles else 1)
    for target in ("DefaultTexturePlatform", "Standalone", "WebGL"):
        meta += PLATFORM.format(target=target)
    meta += "  spriteSheet:\n    serializedVersion: 2\n    sprites:\n" + "".join(sprites)
    meta += META_TAIL.format(table="".join(table))
    with open(path + ".meta", "w", newline="\n") as f:   # meta first: the editor may be open
        f.write(meta)
    sheet.save(path)
    REGISTRY.append((rel_key, stable_guid(rel_key), sheet))
    return sheet


REGISTRY = []
SPRITE_IDS = {}   # sprite name -> (texture guid, sprite fileID), filled by write_sheet

# MonoScript GUID of Assets/Scripts/Shop/ShopArt.cs (its .meta uses the same value).
SHOP_ART_SCRIPT_GUID = stable_guid("Assets/Scripts/Shop/ShopArt.cs")
# ...and of Assets/Scripts/Boss/BossArt.cs.
BOSS_ART_SCRIPT_GUID = stable_guid("Assets/Scripts/Boss/BossArt.cs")
# ...and of Assets/Scripts/UI/HudArt.cs.
HUD_ART_SCRIPT_GUID = stable_guid("Assets/Scripts/UI/HudArt.cs")
# ...and of Assets/Scripts/Obstacles/CourseArt.cs.
COURSE_ART_SCRIPT_GUID = stable_guid("Assets/Scripts/Obstacles/CourseArt.cs")


def write_sprite_bank(rel_asset, script_guid, names, extra=None):
    """Write a ScriptableObject asset (under Assets/) whose `sprites` array lists the named sprites,
    so code can look art up by sprite name at runtime (ShopArt)."""
    if PREVIEW_ONLY:
        return
    lines = [
        "%YAML 1.1", "%TAG !u! tag:unity3d.com,2011:", "--- !u!114 &11400000", "MonoBehaviour:",
        "  m_ObjectHideFlags: 0", "  m_CorrespondingSourceObject: {fileID: 0}", "  m_PrefabInstance: {fileID: 0}",
        "  m_PrefabAsset: {fileID: 0}", "  m_GameObject: {fileID: 0}", "  m_Enabled: 1", "  m_EditorHideFlags: 0",
        f"  m_Script: {{fileID: 11500000, guid: {script_guid}, type: 3}}",
        f"  m_Name: {os.path.splitext(os.path.basename(rel_asset))[0]}", "  m_EditorClassIdentifier: ", "  sprites:",
    ]
    for name in names:
        guid, iid = SPRITE_IDS[name]
        lines.append(f"  - {{fileID: {iid}, guid: {guid}, type: 3}}")
    lines += extra or []
    path = os.path.join(ROOT, "Assets", rel_asset)
    meta = path + ".meta"
    if not os.path.exists(meta):                      # meta first: the editor may be open
        with open(meta, "w", newline="\n") as f:
            f.write(NATIVE_META.format(guid=stable_guid("Assets/" + rel_asset)))
    with open(path, "w", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    print(f"{'Assets/' + rel_asset:55s} {len(names)} sprites")


NATIVE_META = """fileFormatVersion: 2
guid: {guid}
NativeFormatImporter:
  externalObjects: {{}}
  mainObjectFileID: 11400000
  userData:
  assetBundleName:
  assetBundleVariant:
"""


# ---------------------------------------------------------------- course dressing and Forest obstacles (Phase 9b)


HOLE_SIGN_W, HOLE_SIGN_H = 32, 28


def course_art():
    """Every sprite in Resources/CourseArt, as (sheet path, frames, names, extra write_sheet args)."""
    return [
        ("Obstacles/Mushroom-Sheet.png", (3, 16, 16), [f"Mushroom{i}" for i in range(3)], {}),
        ("FX/Spores-Sheet.png", (4, 16, 16), [f"Spores{i}" for i in range(4)], {}),
        ("Obstacles/RottenLog-Sheet.png", (3, 48, 16), [f"RottenLog{i}" for i in range(3)], {}),
        ("FX/Splinters-Sheet.png", (3, 16, 16), [f"Splinters{i}" for i in range(3)], {}),
        ("Obstacles/HollowLog.png", (1, 64, 16), ["HollowLog"], {}),
        ("Tilemaps/Creek-Sheet.png", (7, 16, 16),
         ["CreekBed", "Plank", "Grate"] + [f"CreekFlow{i}" for i in range(4)], {"tiles": True}),
        ("Obstacles/BeehiveTree.png", (2, 32, 32), ["BeehiveTree", "BeehiveTreeEmpty"],
         {"pivot": (0.5, 0.3)}),
        ("FX/Bees-Sheet.png", (4, 16, 16), [f"Bees{i}" for i in range(4)], {}),
        ("Obstacles/Burrow.png", (1, 16, 16), ["Burrow"], {}),
        ("Obstacles/Furniture-Sheet.png", (4, 16, 16),
         ["Bench", "BallWasher", "YardagePost", "Bin"], {}),
        ("Obstacles/HoleSign.png", (1, 32, 28), ["HoleSign"], {"pivot": (0.5, 1.5 / HOLE_SIGN_H)}),
        ("Tilemaps/Banks-Sheet.png", (16, 16, 16), [f"Bank{i}" for i in range(16)], {"tiles": True, "columns": 8}),
        ("Tilemaps/SandLips-Sheet.png", (16, 16, 16), [f"SandLip{i}" for i in range(16)],
         {"tiles": True, "columns": 8}),
        ("Tilemaps/WallShadow.png", (1, 16, 16), ["WallShadow"], {"tiles": True}),
        # (No lost-ball decal: in play it read as the real ball.)
        ("Tilemaps/Decals-Sheet.png", (11, 16, 16),
         [f"Decal{i}" for i in range(10)] + ["DecalTee"], {"tiles": True, "columns": 6}),
    ]


# ---------------------------------------------------------------- Glacier Links (Phase 15a)
# The Snowman, 24x28 facing right, its foot on the pivot. It throws from (19.5, 11.5).
SNOWMAN_W, SNOWMAN_H = 24, 28
SNOWMAN_NAMES = ["Idle0", "Idle1", "Windup0", "Windup1", "Attack0", "Attack1", "Death0", "Death1", "Death2"]


# The Penguin, 22x22, pivot in the middle: facing right on its feet, and seen from above (heading right) on its
# belly, so the slide can be turned any way.
PENGUIN_NAMES = ["Waddle0", "Waddle1", "Windup0", "Windup1", "Slide0", "Slide1", "Dizzy0", "Dizzy1", "Death0", "Death1", "Death2"]


# The Curling Sweeper, 26x26, pivot under its body (the broom is on the right).
SWEEPER_PIVOT = (10.5 / 26, 1.5 / 26)
SWEEPER_NAMES = ["Idle0", "Idle1", "Walk0", "Walk1", "Sweep0", "Sweep1", "Push0", "Push1", "Death0", "Death1"]


def glacier_art():
    """Every sprite in Resources/GlacierArt: the names CourseGenerator looks up, as course_art()."""
    return [
        ("Tilemaps/GlacierIce-Sheet.png", (2, 16, 16), ["Ice0", "Ice1"], {"tiles": True}),
        ("Tilemaps/GlacierIceLips-Sheet.png", (16, 16, 16), [f"IceLip{i}" for i in range(16)],
         {"tiles": True, "columns": 8}),
        ("Tilemaps/GlacierDriftLips-Sheet.png", (16, 16, 16), [f"SandLip{i}" for i in range(16)],
         {"tiles": True, "columns": 8}),
        ("Tilemaps/GlacierBanks-Sheet.png", (16, 16, 16),
         [f"Bank{i}" for i in range(16)], {"tiles": True, "columns": 8}),
        ("Tilemaps/GlacierWallShadow.png", (1, 16, 16), ["WallShadow"], {"tiles": True}),
        ("Tilemaps/GlacierDecals-Sheet.png", (14, 16, 16),
         [f"Decal{i}" for i in range(13)] + ["DecalTee"], {"tiles": True, "columns": 7}),
        ("Obstacles/GlacierIceBlock-Sheet.png", (3, 16, 16), [f"IceBlock{i}" for i in range(3)], {}),
        ("Obstacles/GlacierIceBlockGold-Sheet.png", (3, 16, 16), [f"IceBlockGold{i}" for i in range(3)], {}),
        ("Obstacles/GlacierIceBlockChest-Sheet.png", (3, 16, 16),
         [f"IceBlockChest{i}" for i in range(3)], {}),
        ("Tilemaps/GlacierThinIce-Sheet.png", (4, 16, 16), [f"ThinIce{i}" for i in range(4)], {"tiles": True}),
        ("Tilemaps/GlacierChasm-Sheet.png", (2, 16, 16), ["Chasm", "IceBridge"], {"tiles": True}),
        ("Tilemaps/GlacierChasmEdges-Sheet.png", (16, 16, 16), [f"ChasmEdge{i}" for i in range(16)],
         {"tiles": True, "columns": 8}),
        ("Obstacles/GlacierIcicles-Sheet.png", (2, 16, 22), ["IcicleRow0", "IcicleRow1"], {"pivot": (0.5, 14 / 22)}),
        ("Obstacles/GlacierIcicleShadow.png", (1, 16, 16), ["IcicleShadow"], {}),
        ("Obstacles/GlacierSkiRamp.png", (1, 32, 32), ["SkiRamp"], {}),
        ("Obstacles/GlacierHotSpring.png", (1, 32, 32), ["HotSpring"], {}),
        ("FX/Steam-Sheet.png", (4, 32, 32), [f"Steam{i}" for i in range(4)], {}),
        ("Obstacles/GlacierSnowChute.png", (1, 16, 16),
         ["SnowChute"], {}),
        ("Obstacles/GlacierSnowball-Sheet.png", (4, 16, 16), [f"Snowball{i}" for i in range(4)], {}),
        ("Obstacles/GlacierSnowCannon-Sheet.png", (4, 16, 16), [f"SnowCannon{i}" for i in range(4)], {}),
        ("FX/SnowSpray-Sheet.png", (4, 16, 16), [f"SnowSpray{i}" for i in range(4)], {}),
        ("FX/GustStreak-Sheet.png", (3, 12, 8), [f"GustStreak{i}" for i in range(3)], {}),
        ("FX/GoldPop-Sheet.png", (4, 16, 16), [f"GoldPop{i}" for i in range(4)], {}),
        ("Obstacles/GlacierFence.png", (1, 16, 16), ["FrozenFence"], {}),
        ("Obstacles/GlacierHut.png", (1, 32, 32), ["WarmingHut"], {}),
        ("FX/IceChips-Sheet.png", (3, 16, 16), [f"IceChips{i}" for i in range(3)], {}),
        ("Obstacles/GlacierFurniture-Sheet.png", (4, 16, 16),
         ["Bench", "BallWasher", "YardagePost", "Bin"], {}),
        ("Obstacles/GlacierHoleSign.png", (1, 32, 28), ["HoleSign"], {"pivot": (0.5, 1.5 / HOLE_SIGN_H)}),
    ]


def write_glacier():
    """The Glacier's tiles, reskins, enemies and art bank. Call after CourseArt is written: they share sprite names."""
    write_sheet("Enemies/Snowman-Sheet.png", (9, 24, 28),
                pivot=(0.5, 2.5 / SNOWMAN_H), names=["Snowman_" + n for n in SNOWMAN_NAMES])
    write_sheet("Enemies/Penguin-Sheet.png", (11, 22, 22), columns=6, names=["Penguin_" + n for n in PENGUIN_NAMES])
    write_sheet("Enemies/FrostTee-Sheet.png", (9, 16, 16),
                names=["FrostTee_" + n for n in ("Idle0", "Idle1", "Windup0", "Windup1", "Dash", "Hurt", "Death0", "Death1", "Blink")])
    write_sheet("Enemies/CurlingSweeper-Sheet.png", (10, 26, 26), columns=5, pivot=SWEEPER_PIVOT,
                names=["CurlingSweeper_" + n for n in SWEEPER_NAMES])
    write_sheet("Enemies/CurlingStone-Sheet.png", (4, 12, 12), names=[f"CurlingStone{i}" for i in range(4)])
    # a floating flame of ice: it flickers, sits dim and hollow while spent, bursts into frost when it blinks
    write_sheet("Enemies/IceWisp-Sheet.png", (12, 18, 20), columns=6, names=["IceWisp_" + n for n in (
        "Idle0", "Idle1", "Idle2", "Idle3", "Spent0", "Spent1", "Blink0", "Blink1", "Blink2", "Death0", "Death1", "Death2")])
    write_sheet("FX/IceWispAura.png", (1, 48, 48), names=["IceWispAura"])  # the rim is the real reach: 1.5 tiles
    write_sheet("FX/IcePatch.png", (1, 20, 20), names=["IcePatch"])
    # heavy and horned: its ring and the warning under it keep the same 70 degree gap on the right
    write_sheet("Enemies/Yeti-Sheet.png", (17, 34, 32), columns=6, pivot=(17 / 34, 12 / 32), names=["Yeti_" + n for n in (
        "Idle0", "Idle1", "Walk0", "Walk1", "Walk2", "Walk3", "PoundWindup0", "PoundWindup1", "Pound0", "Recover0", "Recover1",
        "ThrowWindup0", "ThrowWindup1", "Throw0", "Death0", "Death1", "Death2")])
    write_sheet("FX/YetiRing-Sheet.png", (6, 112, 112), columns=3, names=[f"YetiRing{i}" for i in range(6)])
    write_sheet("FX/YetiRingWarn.png", (1, 112, 112), names=["YetiRingWarn"])
    write_sheet("FX/FrostStreak-Sheet.png", (2, 16, 12), names=["FrostStreakCap", "FrostStreakMid"])
    write_sheet("FX/FrostRing-Sheet.png", (24, 20, 20), columns=8,
                names=[f"FrostRing{i}" for i in range(24)])
    write_sheet("FX/FrostShell.png", (1, 14, 14), names=["FrostShell"])
    write_sheet("FX/IceShell-Sheet.png", (2, 24, 24), names=["IceShell0", "IceShell1"])  # an Icebound elite's: whole, cracked
    write_sheet("Tilemaps/GlacierTerrain-Sheet.png", (6, 16, 16), columns=3, tiles=True,
                names=["Snow_Light", "Snow_Dark", "Snow_Rough", "Snow_Green", "Snowdrift", "Snow_TeeBox"])
    write_sheet("Tilemaps/GlacierWater-Sheet.png", (4, 16, 16), tiles=True)
    write_sheet("Tilemaps/GlacierWalls-Sheet.png", (16, 16, 16), columns=8, tiles=True)
    write_sheet("Tilemaps/GlacierWallCorners-Sheet.png", (16, 16, 16), columns=8, tiles=True)
    write_sheet("Obstacles/GlacierSkiArrows-Sheet.png", (4, 16, 16), tiles=True)
    write_sheet("Obstacles/GlacierPine.png", (1, 32, 32), pivot=(0.5, 0.3))
    write_sheet("Obstacles/GlacierShrub.png", (1, 16, 16))
    write_sheet("Obstacles/GlacierBumper-Sheet.png", (3, 20, 20))
    write_sheet("Obstacles/GlacierWindmill.png", (2, 32, 32), names=["GlacierWindmill_Base", "GlacierWindmill_Blades"])
    names = []
    for rel, frames, sprite_names, kw in glacier_art():
        write_sheet(rel, frames, names=sprite_names, **kw)
        names += sprite_names
    write_sprite_bank("Resources/GlacierArt.asset", COURSE_ART_SCRIPT_GUID, names + [f"Dust-Sheet_{i}" for i in range(5)])


def build():
    write_sheet("Player/BallRollX-Sheet.png", (4, 16, 16))
    write_sheet("Player/BallRollY-Sheet.png", (4, 16, 16))
    write_sheet("Player/BallSink-Sheet.png", (4, 16, 16))
    write_sheet("FX/AimDot.png", (1, 16, 16))
    write_sheet("FX/Dust-Sheet.png", (5, 16, 16))
    write_sheet("FX/SandPuff-Sheet.png", (5, 16, 16))
    write_sheet("FX/HitSpark-Sheet.png", (4, 16, 16))
    write_sheet("FX/Splash-Sheet.png", (6, 16, 16))
    write_sheet("Hole/Cup.png", (1, 16, 16))
    write_sheet("Hole/Flag-Sheet.png", (4, 32, 32), pivot=(0.5, 2.5 / 32))
    write_sheet("Tilemaps/Terrain-Sheet.png", (6, 16, 16), columns=3, tiles=True,
                names=["Fairway_Light", "Fairway_Dark", "Rough", "PuttingGreen", "Sand", "TeeBox"])
    write_sheet("Tilemaps/Water-Sheet.png", (4, 16, 16), tiles=True)
    write_sheet("Obstacles/Windmill.png", (2, 32, 32), names=["Windmill_Base", "Windmill_Blades"])
    write_sheet("Obstacles/Bumper-Sheet.png", (3, 20, 20))
    write_sheet("Obstacles/Sprinkler-Sheet.png", (4, 16, 16))
    write_sheet("Obstacles/Spray-Sheet.png", (4, 16, 16))
    write_sheet("Obstacles/Mower-Sheet.png", (2, 16, 16))
    write_sheet("Obstacles/RakeGate-Sheet.png", (3, 16, 16), tiles=True)
    write_sheet("Obstacles/Tree.png", (1, 32, 32), pivot=(0.5, 0.3))
    write_sheet("Obstacles/Bush.png", (1, 16, 16))
    write_sheet("Obstacles/SlopeArrows-Sheet.png", (4, 16, 16), tiles=True)
    # Phase 9b: the Forest's newer obstacles, wall furniture, the tee sign, decals and bank edges.
    # CourseArt (Resources) lists them so CourseGenerator finds them by name.
    course_names = []
    for rel, frames, names, kw in course_art():
        write_sheet(rel, frames, names=names, **kw)
        course_names += names
    write_sprite_bank("Resources/CourseArt.asset", COURSE_ART_SCRIPT_GUID,
                      course_names + [f"Dust-Sheet_{i}" for i in range(5)])
    write_glacier()
    write_sheet("Clubhouse/ProShop.png", (1, 64, 72), pivot=(0.5, (SHOP_H - SHOP_BASE) / SHOP_H))
    write_sheet("Clubhouse/CourseSign.png", (1, 64, 32), pivot=(0.5, 2 / 32))
    write_sheet("Clubhouse/Scoreboard.png", (1, 80, 64), pivot=(0.5, (BOARD_H - BOARD_BASE) / BOARD_H),
                names=["Scoreboard"])
    write_sheet("Clubhouse/TrophyCase.png", (1, 80, 64), pivot=(0.5, (BOARD_H - BOARD_BASE) / BOARD_H),
                names=["TrophyCase"])
    write_sheet("Tee/Tee-Sheet.png", (9, 16, 16),
                names=["Tee_Idle0", "Tee_Idle1", "Tee_Windup0", "Tee_Windup1", "Tee_Dash",
                       "Tee_Hurt", "Tee_Death0", "Tee_Death1", "Tee_Blink"])
    flag_pivot = ((FLAG_PAD + FLAG_POLE_X + 1) / FLAG_W, 2.5 / FLAG_H)
    write_sheet("Enemies/WindFlag-Sheet.png", (11, 48, 32), columns=4, pivot=flag_pivot,
                names=["WindFlag_" + n for n in FLAG_NAMES])
    write_sheet("Enemies/LaserFlag-Sheet.png", (11, 48, 32), columns=4, pivot=flag_pivot,
                names=["LaserFlag_" + n for n in FLAG_NAMES])
    write_sheet("FX/WindStreak-Sheet.png", (3, 12, 8))
    write_sheet("FX/LaserBeam-Sheet.png", (4, 1, 7), pivot=(0.0, 0.5),
                names=["LaserBeam_0", "LaserBeam_1", "LaserBeam_2", "LaserAim"])
    write_sheet("FX/LaserHit-Sheet.png", (3, 8, 8))
    write_sheet("Enemies/Gopher-Sheet.png", (10, 16, 16), columns=5, pivot=(0.5, 3.5 / 16),
                names=["Gopher_" + n for n in GOPHER_NAMES])
    write_sheet("Enemies/BallMachine-Sheet.png",
                (21, 24, 24), columns=7,
                pivot=(0.5, 2.5 / MACHINE_W),
                names=["BallMachine_" + n for n in MACHINE_NAMES]
                + ["BallMachine_Up" + n for n in MACHINE_AIM_NAMES]
                + ["BallMachine_Down" + n for n in MACHINE_AIM_NAMES])
    write_sheet("Enemies/RangeBall-Sheet.png", (2, 8, 8))
    write_sheet("Enemies/GolfCart-Sheet.png", (19, 40, 36), columns=6, pivot=CART_PIVOT, names=CART_NAMES)
    caddie_names = ["Caddie_" + n for n in CADDIE_NAMES]
    write_sheet("Enemies/Caddie-Sheet.png", (9, 16, 20), pivot=CADDIE_PIVOT, names=caddie_names)
    write_sheet("Enemies/UmbrellaCaddie-Sheet.png", (9, 20, 28), pivot=UMBRELLA_PIVOT,
                names=["UmbrellaCaddie_" + n for n in UMBRELLA_NAMES])
    write_sheet("Enemies/Goose-Sheet.png", (11, 26, 24), columns=6, pivot=GOOSE_PIVOT, names=["Goose_" + n for n in GOOSE_NAMES])
    write_sheet("Enemies/Marshal-Sheet.png", (8, 28, 22),
                pivot=MARSHAL_PIVOT, names=["Marshal_" + n for n in MARSHAL_NAMES])
    write_sheet("Enemies/RakeKnight-Sheet.png", (6, 28, 22),
                pivot=KNIGHT_PIVOT, names=["RakeKnight_" + n for n in KNIGHT_NAMES])
    write_sheet("Enemies/RakeKnightRake.png", (1, 18, 16), pivot=(4 / 18, 0.5), names=["RakeKnightRake"])
    write_sheet("FX/RakeKnightCone.png", (1, 48, 48), names=["RakeKnightCone"])
    write_sheet("Enemies/Magpie-Sheet.png", (8, 26, 20),
                names=["Magpie_" + n for n in MAGPIE_NAMES])
    write_sheet("Enemies/RoboMower-Sheet.png", (4, 22, 16),
                pivot=(8 / 22, 0.5), names=["RoboMower_" + n for n in ROBO_MOWER_NAMES])
    write_sheet("FX/MownGrass.png", (1, 16, 16), names=["MownGrass"])
    write_sheet("FX/MagpieShadow.png", (1, 16, 10), names=["MagpieShadow"])
    write_sheet("FX/MarshalRing-Sheet.png", (24, 40, 40), columns=8, names=[f"MarshalRing{i}" for i in range(24)])
    write_sheet("FX/UmbrellaDome-Sheet.png", (2, 66, 66), names=["UmbrellaDome0", "UmbrellaDome1"])
    write_sheet("Enemies/CartMine-Sheet.png", (3, 10, 10), pivot=(0.5, 4.5 / 10), names=["Mine0", "Mine1", "Mine2"])
    write_sheet("FX/DizzyStars-Sheet.png", (4, 16, 10), names=[f"Stars{i}" for i in range(4)])
    write_sheet("FX/CartLane.png", (1, 1, 16), pivot=(0.0, 0.5), names=["CartLane"])
    write_sheet("Enemies/TeeRex-Sheet.png", (26, 40, 40), columns=11, pivot=TREX_PIVOT, names=TREX_NAMES)
    write_sheet("Enemies/TeeRexCrown.png", (1, 12, 8), names=["TeeRex_Crown0"])
    write_sheet("FX/LandingShadow-Sheet.png", (2, 40, 20), names=["Landing0", "Landing1"])
    write_sheet("FX/Shockwave-Sheet.png", (6, 96, 96), names=[f"Shockwave{i}" for i in range(6)])
    write_sheet("FX/Divot-Sheet.png", (2, 16, 16), names=["Divot0", "Divot1"])
    trex_bank = (TREX_NAMES + ["TeeRex_Crown0", "Landing0", "Landing1"] + [f"Shockwave{i}" for i in range(6)]
                 + ["Divot0", "Divot1"])
    write_sheet("Enemies/GopherQueen-Sheet.png", (25, 40, 40), columns=7, pivot=QUEEN_PIVOT, names=QUEEN_NAMES)
    write_sheet("Enemies/GopherQueenTiara.png", (1, 14, 9), names=["GopherQueen_Tiara0"])
    write_sheet("FX/BigMound-Sheet.png", (2, 32, 24), names=["BigMound0", "BigMound1"])
    write_sheet("FX/DirtBurst-Sheet.png", (5, 40, 40), names=[f"DirtBurst{i}" for i in range(5)])
    write_sheet("FX/DirtTrail-Sheet.png", (4, 16, 16), names=[f"DirtTrail{i}" for i in range(4)])
    write_sheet("FX/DirtClod-Sheet.png", (2, 12, 12), names=["Clod0", "Clod1"])
    write_sheet("FX/Crumble-Sheet.png", (2, 16, 16), names=["Crumble0", "Crumble1"])
    queen_bank = (QUEEN_NAMES + ["GopherQueen_Tiara0", "BigMound0", "BigMound1"]
                  + [f"DirtBurst{i}" for i in range(5)] + [f"DirtTrail{i}" for i in range(4)]
                  + ["Clod0", "Clod1", "Crumble0", "Crumble1"])
    write_sheet("Enemies/Windsock-Sheet.png", (17, 48, 24), columns=7, pivot=SOCK_PIVOT, names=WINDSOCK_NAMES)
    write_sheet("Enemies/WindsockPole.png", (2, 24, 36), pivot=POLE_PIVOT,
                names=["Windsock_Pole0", "Windsock_PoleBare0"])
    write_sheet("FX/Tornado-Sheet.png", (4, 20, 28), pivot=(0.5, 2 / 28), names=[f"Tornado{i}" for i in range(4)])
    write_sheet("FX/HurricaneDebris.png", (2, 16, 10), names=["Debris_Branch0", "Debris_Tee0"])
    write_sheet("FX/WindArrow.png", (1, 32, 16), names=["WindArrow0"])
    sock_bank = (WINDSOCK_NAMES + ["Windsock_Pole0", "Windsock_PoleBare0"] + [f"Tornado{i}" for i in range(4)]
                 + ["Debris_Branch0", "Debris_Tee0", "WindArrow0"] + [f"WindStreak-Sheet_{i}" for i in range(3)])
    write_sheet("Enemies/Lighthouse-Sheet.png", (21, 32, 48), columns=9, pivot=LIGHT_PIVOT, names=LIGHTHOUSE_NAMES)
    write_sheet("Enemies/LighthouseTop.png", (1, 18, 18), names=["Lighthouse_Top0"])
    write_sheet("Obstacles/Pillar-Sheet.png", (4, 32, 32), pivot=PILLAR_PIVOT,
                names=[f"Pillar{i}" for i in range(4)])
    # The beams reuse the laser flag's cross-sections, impact and hit sparks.
    light_bank = (LIGHTHOUSE_NAMES + ["Lighthouse_Top0"] + [f"Pillar{i}" for i in range(4)]
                  + ["LaserBeam_0", "LaserBeam_1", "LaserBeam_2", "LaserAim"]
                  + [f"LaserHit-Sheet_{i}" for i in range(3)] + [f"HitSpark-Sheet_{i}" for i in range(4)])
    write_sheet("FX/CartBoom-Sheet.png", (5, 16, 16), names=[f"Boom{i}" for i in range(5)])
    write_sheet("Enemies/Snowplow-Sheet.png", (19, PLOW_W, PLOW_H), columns=6, pivot=PLOW_PIVOT, names=PLOW_NAMES)
    write_sheet("FX/PolishedIce.png", (1, 16, 16), names=["PolishedIce0"], tiles=True)
    write_sheet("FX/Slush-Sheet.png", (2, 16, 16), names=["Slush0", "Slush1"], tiles=True)
    write_sheet("FX/Salt-Sheet.png", (2, 8, 8), names=["Salt0", "Salt1"])
    write_sheet("FX/PlowLight.png", (1, 48, 32), pivot=(0.0, 0.5), names=["PlowLight0"])
    plow_bank = PLOW_NAMES + ["PolishedIce0", "Slush0", "Slush1", "Salt0", "Salt1", "PlowLight0"]
    write_sheet("Enemies/SnowBaron-Sheet.png", (28, 40, 48), columns=7, pivot=BARON_PIVOT, names=BARON_NAMES)
    write_sheet("Enemies/BaronBoulder-Sheet.png", (4, 28, 28), names=[f"BaronBoulder{i}" for i in range(4)])
    write_sheet("Enemies/BaronHat.png", (1, 18, 14), names=["BaronHat0"])
    write_sheet("FX/Coal-Sheet.png", (2, 8, 8), names=["Coal0", "Coal1"])
    baron_bank = BARON_NAMES + [f"BaronBoulder{i}" for i in range(4)] + ["BaronHat0", "Coal0", "Coal1"]
    write_sheet("Enemies/Emperor-Sheet.png", (23, 48, 48), columns=6, names=EMPEROR_NAMES)
    write_sheet("FX/FrostTrail-Sheet.png", (2, 16, 16), names=["FrostTrail0", "FrostTrail1"])
    # Its squads are Penguins: their slide and death frames and the path dot are looked up here too.
    emperor_bank = (EMPEROR_NAMES + ["FrostTrail0", "FrostTrail1", "Penguin_Slide0", "Penguin_Slide1"]
                    + [f"Penguin_Death{i}" for i in range(3)] + ["AimDot_0"])
    write_sheet("UI/BossBar.png", (3, 104, 10), names=["BossBar_Back", "BossBar_Fill", "BossBar_Shell"])
    # BossArt (Resources) lists the boss sprites so GolfCart, Caddie and BossBar find them by name.
    write_sprite_bank("Resources/BossArt.asset", BOSS_ART_SCRIPT_GUID,
                      CART_NAMES + caddie_names + ["Mine0", "Mine1", "Mine2"] + [f"Stars{i}" for i in range(4)]
                      + ["CartLane"] + [f"Boom{i}" for i in range(5)]
                      + ["BossBar_Back", "BossBar_Fill", "BossBar_Shell"] + [f"Dust-Sheet_{i}" for i in range(5)]
                      + trex_bank + queen_bank + sock_bank + light_bank + plow_bank + baron_bank + emperor_bank,
                      extra=["  flashMaterial: {fileID: 2100000, guid: 4b8e2d1c9a7f4e3db6c5a4f3e2d1c0b9, type: 2}"])
    # Minimap; HudArt (Resources) lists the sprites so the Minimap finds them by name.
    b = MAP_FRAME_BORDER
    write_sheet("UI/Minimap/MapFrame.png", (1, 9, 9), names=["Map_Frame"], borders={"Map_Frame": (b, b, b, b)})
    map_icon_names = ["Map_Flag", "Map_Skull", "Map_Unknown"]
    write_sheet("UI/Minimap/MapIcons.png", (3, 7, 7), names=map_icon_names)
    # Run summary (Phase 7a): choice-screen buttons, scorecard marks.
    bb = BTN_BORDER
    write_sheet("UI/RunSummary/ChoiceButton.png", (2, 12, 12), names=["Btn_Base", "Btn_Rim"],
                borders={"Btn_Base": (bb, bb, bb, bb), "Btn_Rim": (bb, bb, bb, bb)})
    action_names = ["Act_Reroll", "Act_Banish", "Act_Skip"]
    write_sheet("UI/RunSummary/ChoiceActions.png", (3, 9, 9), names=action_names)
    mark_names = ["Score_Circle", "Score_DoubleCircle", "Score_Square", "Score_DoubleSquare"]
    write_sheet("UI/RunSummary/ScoreMarks.png", (4, 15, 15), names=mark_names)
    # Run rewards (Phase 7b): doorway rewards, chests, elites, the Caddie Shack.
    reward_icon_names = ["Reward_" + n for n in ("Gold", "Heal", "FullHeal", "Blessing", "Favor", "Chest", "Shack")]
    write_sheet("UI/Rewards/RewardIcons.png", (7, 12, 12), columns=8, names=reward_icon_names)
    elite_names = ["Elite_" + n for n in ("Shielded", "Swift", "Splitter", "Volatile", "Leech", "Icebound")]
    write_sheet("UI/Rewards/EliteMarkers.png", (6, 9, 9), names=elite_names)
    write_sheet("Obstacles/Chest-Sheet.png", (3, 16, 16), pivot=(0.5, 3.5 / 16), names=["Chest0", "Chest1", "Chest2"])
    write_sheet("FX/RewardPlate-Sheet.png", (2, 16, 16), pivot=(0.5, 11.5 / 16), names=["RewardPlate0", "RewardPlate1"])
    write_sheet("Obstacles/RewardSign.png", (1, 16, 20), pivot=(0.5, 2 / SIGN_H), names=["RewardSign"])
    write_sheet("FX/WarnRing-Sheet.png", (2, 24, 24), names=["WarnRing0", "WarnRing1"])
    reward_bank = (reward_icon_names + elite_names + ["Chest0", "Chest1", "Chest2", "RewardPlate0", "RewardPlate1",
                   "RewardSign", "WarnRing0", "WarnRing1"])
    map_reward_names = ["Map_Reward_" + n for n in ("Gold", "Heal", "Blessing", "Favor", "Chest", "Shack")]
    write_sheet("UI/Minimap/MapRewardIcons.png", (6, 7, 7), names=map_reward_names)
    reward_bank += map_reward_names
    # Achievements (Phase 7d): the trophy case's cup and padlock.
    trophy_names = ["Trophy_Cup", "Trophy_Lock"]
    write_sheet("UI/Trophies/TrophyIcons.png", (2, 12, 12), names=trophy_names)
    # The Space items (Bump / Stop) and the clubhouse stand where you pick one.
    write_sheet("UI/Icons/SpaceItems.png", (6, 12, 12), names=SPACE_NAMES)
    write_sheet("Clubhouse/SpaceStand.png", (1, 80, 64), pivot=(0.5, (BOARD_H - BOARD_BASE) / BOARD_H),
                names=["SpaceStand"])
    # The clubs (Phase 14), their rack, and the Wedge's lob.
    write_sheet("UI/Icons/Clubs.png", (5, 12, 12), names=CLUB_NAMES)
    write_sheet("Clubhouse/ClubRack.png", (1, 80, 64), pivot=(0.5, (BOARD_H - BOARD_BASE) / BOARD_H), names=["ClubRack"])
    write_sheet("FX/LobShadow.png", (1, 16, 16), names=["LobShadow"])
    write_sheet("FX/LobRing.png", (1, 48, 48), names=["LobRing"])
    write_sheet("FX/LobLand-Sheet.png", (5, 48, 48), names=[f"LobLand{i}" for i in range(5)])
    club_bank = CLUB_NAMES + ["ClubRack", "LobShadow", "LobRing"] + [f"LobLand{i}" for i in range(5)]
    write_sheet("UI/Icons/Coin-Sheet.png", (4, 16, 16))
    write_sheet("UI/Icons/Icons.png", (3, 16, 16), names=["Icon_Stroke", "Icon_Par", "Icon_Heart"])
    write_sheet("Tilemaps/CourseWalls-Sheet.png", (16, 16, 16), columns=8, tiles=True)
    write_sheet("Tilemaps/CourseWallCorners-Sheet.png", (16, 16, 16), columns=8, tiles=True)
    write_sheet("Abilites/Fire/Ember-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Winter/FrostNova-Sheet.png", (5, 48, 48))
    write_sheet("Abilites/Winter/FrostPatch-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Lightning/Zap-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Holy/Halo-Sheet.png", (2, 16, 16))
    write_sheet("Abilites/Holy/HolyCircle-Sheet.png", (2, 48, 48))
    write_sheet("Abilites/Holy/HolyBurst-Sheet.png", (5, 48, 48))
    write_sheet("Abilites/Holy/Spirit-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Holy/LightArrow.png", (1, 16, 16))
    write_sheet("Abilites/Holy/LightHit-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Holy/LightRay-Sheet.png", (4, 64, 8), pivot=(0.0, 0.5))
    write_sheet("Abilites/Holy/LightPatch-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Holy/Soul-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Weapon/Boomerang.png", (1, 16, 16))
    write_sheet("Abilites/Weapon/Sword.png", (1, 16, 16))
    write_sheet("Abilites/Weapon/Shuriken-Sheet.png", (2, 16, 16))
    write_sheet("Abilites/Fire/Fireball-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Winter/IceShard.png", (1, 16, 16))
    write_sheet("Abilites/Winter/IceHit-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Lightning/BallLightning-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Fire/FirePatch-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Lightning/StaticPatch-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Winter/FrostCrystal-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Lightning/TeslaNode-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Lightning/StoredCharge-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Weapon/OrbitBlade.png", (1, 16, 16))
    write_sheet("Abilites/Weapon/Caltrop-Sheet.png", (2, 16, 16))
    write_sheet("Abilites/Weapon/Shrapnel.png", (1, 16, 16))
    write_sheet("Abilites/Weapon/Javelin-Sheet.png", (9, 16, 40), pivot=(0.5, 5.5 / 40))
    write_sheet("Abilites/Holy/SmiteBeam-Sheet.png", (5, 16, 64), pivot=(0.5, 3 / 64))
    write_sheet("Abilites/Winter/Blizzard-Sheet.png", (3, 48, 48))
    write_sheet("Abilites/Winter/Icicle-Sheet.png", (9, 16, 40), pivot=(0.5, 5.5 / 40))
    write_sheet("Abilites/Winter/SnowWave-Sheet.png", (5, 24, 24))
    write_sheet("Abilites/Void/VoidSwirl-Sheet.png", (4, 48, 48))
    write_sheet("Abilites/Void/BlackHole-Sheet.png", (4, 48, 48))
    write_sheet("Abilites/Void/VoidBurst-Sheet.png", (5, 48, 48))
    write_sheet("Abilites/Void/VoidHit-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Void/MarkSigil-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Void/DarkMoon-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Void/EchoRing-Sheet.png", (5, 32, 32))
    write_sheet("Abilites/Void/DarkOrb-Sheet.png", (4, 16, 16))
    write_sheet("Abilites/Fire/PowderPatch-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Fire/HotWall-Sheet.png", (3, 22, 22))
    write_sheet("Abilites/Fire/LavaCrack-Sheet.png", (3, 48, 48))
    write_sheet("Abilites/Fire/LavaBurst-Sheet.png", (5, 48, 48))
    write_sheet("Abilites/Winter/BlackIce-Sheet.png", (3, 16, 16))
    write_sheet("Abilites/Winter/IceBlock.png", (1, 22, 22))
    write_sheet("Abilites/Holy/MirrorHalo-Sheet.png", (4, 60, 60))
    write_sheet("Abilites/Holy/Gavel-Sheet.png", (10, 88, 112), pivot=(0.5, 1 - (GAVEL_Y + 0.5) / GAVEL_H))
    write_sheet("Abilites/Pro/ForeWave-Sheet.png", (5, 64, 64), pivot=(0.0, 0.5))
    write_sheet("Abilites/Pro/ForeShout-Sheet.png", (8, 36, 20))
    write_sheet("Abilites/Pro/SweetStrike-Sheet.png", (6, 32, 32))
    write_sheet("Abilites/Pro/SweetAura-Sheet.png", (4, 20, 20))
    write_sheet("UI/Cards/Card.png", (4, 34, 54), names=["Card_Base", "Card_Accent", "Card_Header", "Card_Glow"])
    write_sheet("UI/Cards/CardPips.png", (2, 4, 4), names=["Pip_Empty", "Pip_Full"])
    write_sheet("UI/Cards/BadgeNew.png", (1, 18, 9), names=["Badge_New"])
    write_sheet("UI/Cards/CardRims.png", (2, 34, 54), names=["Card_RimRare", "Card_RimEpic"])
    write_sheet("UI/Cards/CardShine.png", (12, 34, 54), columns=6,
                names=[f"Card_Shine_{i}" for i in range(CARD_SHINE_FRAMES)])
    write_sheet("UI/Cards/BadgeRarity.png", (2, 19, 9), names=["Badge_Rare", "Badge_Epic"])
    write_sheet("UI/Cards/CardIcons.png", (58, 12, 12), columns=8, names=CARD_ICON_NAMES)
    # Relics (Phase 13): their icons, crits and Range Bucket's ball. Fore!, Eagle Eye and Sweet Spot reuse the Pro art.
    write_sheet("UI/Icons/Relics.png", (32, 12, 12), columns=6, names=RELIC_NAMES)
    # The clipboard favors are picked on (FavorClipboard): the board, its tick boxes, a ring that draws itself and a strike.
    clip_names = ["Clip_Box", "Clip_BoxNext", "Clip_BoxTicked"] + [f"Clip_Ring{i}" for i in range(6)] + [f"Clip_Strike{i}" for i in range(3)]
    write_sheet("UI/Rewards/Clipboard.png", (1, 218, 122), names=["Clip_Board"])
    write_sheet("UI/Rewards/ClipboardBoxes.png", (3, 8, 8), names=clip_names[:3])
    write_sheet("UI/Rewards/ClipboardMarks.png", (9, 206, 23), columns=1, names=clip_names[3:])
    # The turning light behind a relic in the chest pick, greyscale: tinted with its rarity.
    write_sheet("UI/Rewards/RelicRays-Sheet.png", (4, 28, 28), names=[f"RelicRays{i}" for i in range(4)])
    write_sheet("FX/CritSpark-Sheet.png", (5, 32, 32), names=[f"CritSpark{i}" for i in range(5)])
    write_sheet("FX/CritPop-Sheet.png", (8, 36, 20), names=[f"CritPop{i}" for i in range(8)])
    write_sheet("FX/PracticeBall.png", (1, 8, 8), names=["PracticeBall0"])
    # Legendary blessings, club upgrades and the rings of Grace and Block (Phase 14b).
    write_sheet("UI/Cards/CardRimLegendary.png", (1, 34, 54), names=["Card_RimLegendary"])
    write_sheet("UI/Cards/BadgeLegendary.png", (1, 30, 9), names=["Badge_Legendary"])
    write_sheet("UI/Icons/Legendaries.png", (6, 12, 12), names=LEGENDARY_NAMES)
    write_sheet("UI/Icons/ClubUpgrades.png", (15, 12, 12), columns=6, names=UPGRADE_NAMES)
    write_sheet("Abilites/Holy/GraceAura-Sheet.png", (4, 24, 24))
    write_sheet("Abilites/Pro/BlockAura-Sheet.png", (4, 22, 22))
    growth_bank = (["Card_RimLegendary", "Badge_Legendary"] + LEGENDARY_NAMES + UPGRADE_NAMES
                   + ["LightArrow_0"] + [f"LightHit-Sheet_{i}" for i in range(4)]
                   + [f"GraceAura-Sheet_{i}" for i in range(4)] + [f"BlockAura-Sheet_{i}" for i in range(4)])
    relic_bank = (RELIC_NAMES + ["Icon_Fore", "Icon_EagleEye", "Icon_SweetSpot"]
                  + [f"CritSpark{i}" for i in range(5)] + [f"CritPop{i}" for i in range(8)] + ["PracticeBall0"]
                  + [f"ForeWave-Sheet_{i}" for i in range(5)] + [f"ForeShout-Sheet_{i}" for i in range(8)]
                  + [f"SweetStrike-Sheet_{i}" for i in range(6)] + [f"SweetAura-Sheet_{i}" for i in range(4)]
                  + [f"HitSpark-Sheet_{i}" for i in range(4)] + [f"Steam{i}" for i in range(4)]
                  + [f"FrostNova-Sheet_{i}" for i in range(5)] + [f"RelicRays{i}" for i in range(4)] + ["Clip_Board"] + clip_names)
    write_sprite_bank("Resources/HudArt.asset", HUD_ART_SCRIPT_GUID,
                      ["Map_Frame"] + map_icon_names + ["Btn_Base", "Btn_Rim"] + action_names + mark_names
                      + ["Scoreboard", "TrophyCase"] + reward_bank + trophy_names + SPACE_NAMES + ["SpaceStand"]
                      + relic_bank + club_bank + growth_bank + [f"FrostRing{i}" for i in range(24)] + ["FrostShell", "IceShell0", "IceShell1"]
                      + [f"IceChips{i}" for i in range(3)])
    write_sheet("UI/Cards/CardRimEvolved.png", (1, 34, 54), names=["Card_RimEvolved"])
    write_sheet("UI/Cards/BadgeEvolved.png", (1, 19, 9), names=["Badge_Evolved"])
    write_sheet("UI/Cards/EvolvedIcons.png", (45, 12, 12), columns=8, names=[f"Icon_{b}Evo" for b in EVO_BLESSINGS])

    # Pro shop stock; ShopArt (Resources) lists every sprite so the shop code finds them by name.
    # A ball skin has 4 roll-x, 4 roll-y and 4 sink frames; a trail has colour variants of 4 frames each.
    skin_names = [f"Skin_{skin}_{part}{f}" for skin in ("Classic", "Neon", "Bubblegum", "Midnight", "Crystal", "Ember", "Gold", "Stopwatch", "Ace")
                  for part in ("X", "Y", "Sink") for f in range(4)]
    hat_names = ["Hat_" + n for n in ("Cap", "Beanie", "Party", "TopHat", "Crown", "Goose")]
    trail_variants = {"Sparkle": 1, "Bubbles": 1, "Flame": 1, "Confetti": 5, "Rainbow": 6}
    trail_names = [f"Trail_{t}_{v}_{f}" for t, count in trail_variants.items() for v in range(count) for f in range(4)]
    trail_icon_names = ["TrailIcon_" + t for t in trail_variants]
    shop_icon_names = ["Icon_" + n for n in ("Conditioning", "RangePractice", "Caddie", "Mulligan", "ToughLove", "StudyHall", "Luck",
        "StartingGold", "Rerolls", "Banish", "HeadStart", "ScoutingReport", "WarmUp", "FrequentShopper")]
    write_sheet("Shop/BallSkins.png", (108, 16, 16), columns=12, names=skin_names)
    write_sheet("Shop/Hats.png", (6, 16, 20), names=hat_names, pivot=HAT_PIVOT)
    write_sheet("Shop/Trails.png", (56, 8, 8), columns=12, names=trail_names)
    write_sheet("Shop/TrailIcons.png", (5, 24, 16), names=trail_icon_names)
    write_sheet("Shop/ShopSlot.png", (3, 30, 32), names=["Slot_Base", "Slot_Rim", "Slot_Glow"])
    write_sheet("Shop/ShopIcons.png", (14, 12, 12), names=shop_icon_names)
    write_sprite_bank("Resources/ShopArt.asset", SHOP_ART_SCRIPT_GUID,
                      skin_names + hat_names + trail_names + trail_icon_names
                      + ["Slot_Base", "Slot_Rim", "Slot_Glow"] + shop_icon_names + ["Coin-Sheet_0"])

    # Redrawn versions of the original hand-made assets (same size, same .meta).
    overwrite_png("UI/HealthBar/Healthbar background..png", (1, 80, 16), allow_resize=True)
    overwrite_png("UI/HealthBar/InnerHealthbar.png", (1, 80, 16), allow_resize=True)
    overwrite_png("UI/HealthBar/Healthbar Shell.png", (1, 80, 16), allow_resize=True)
    overwrite_png("UI/EXPBar/EXPInner 1.png", (1, 96, 16))
    overwrite_png("UI/EXPBar/EXPShell 1.png", (1, 96, 16))
    overwrite_png("Abilites/Fire/Fire Explosion-Sheet.png", (1, 80, 16))


def preview(out_path, scale=2, width=1800):
    """Every sheet on one page, tallest first, wrapped into rows."""
    pad = 6
    places, x, y, row = [], pad, pad, 0
    for sheet in sorted((sheet for _, _, sheet in REGISTRY), key=lambda s: -s.height):
        big = sheet.resize((sheet.width * scale, sheet.height * scale), Image.NEAREST)
        if x > pad and x + big.width + pad > width:
            x, y, row = pad, y + row + pad, 0
        places.append((big, x, y))
        x, row = x + big.width + pad, max(row, big.height)
    out = Image.new("RGBA", (max(width, *(px + big.width + pad for big, px, _ in places)), y + row + pad), hexc("2b3a22"))
    for big, px, py in places:
        out.alpha_composite(big, (px, py))
    out.save(out_path)
    print("preview:", out_path)


if __name__ == "__main__":
    if "--out" in sys.argv:  # render somewhere else (e.g. to review before touching Assets)
        ART = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])
        ROOT = os.path.dirname(ART)
        PREVIEW_ONLY = True
    if "--starter" in sys.argv:  # nothing reaches Assets: the sheets before it go to a temporary folder
        STARTER = sys.argv[sys.argv.index("--starter") + 1]
        PREVIEW_ONLY = True
        with tempfile.TemporaryDirectory() as ROOT:
            ART = os.path.join(ROOT, "Art")
            build()
        raise SystemExit(f"no sheet called {STARTER}")
    build()
    for folder, _, files in os.walk(SOURCE):
        for name in files:
            if name.endswith(".aseprite") and os.path.join(folder, name) not in USED_SOURCES:
                print("WARNING: no sheet uses", os.path.join(folder, name))
    for rel, guid, sheet in REGISTRY:
        print(f"{rel:55s} {sheet.width}x{sheet.height}  guid {guid}")
    if "--preview" in sys.argv:
        i = sys.argv.index("--preview")
        target = sys.argv[i + 1] if len(sys.argv) > i + 1 else os.path.join(ROOT, "Tools", "ArtGen", "preview.png")
        preview(target)
