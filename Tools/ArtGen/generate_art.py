"""
Golf Roguelike - pixel art generator.

Draws every generated sprite sheet in the project's palette (DawnBringer 32 plus the
existing MiniGolf grass greens), then writes Unity .meta files next to each PNG with:
  * 16 pixels per unit, point filtering, no compression (matches the existing art)
  * sprite mode Multiple, sliced into frames, with stable GUIDs and sprite fileIDs
    (derived from the file path / sprite name) so prefabs can reference them and
    regenerating never breaks those references.

Usage (from the repository root):
    python Tools/ArtGen/generate_art.py            # write PNG + meta into Assets/Art
    python Tools/ArtGen/generate_art.py --preview  # also write a scaled contact sheet

Edit a drawing function below and re-run to iterate on any sprite.
"""
import hashlib
import math
import os
import random
import sys

from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Art")

# ---------------------------------------------------------------- palette
def hexc(h, a=255):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)

K = hexc("1c131a")          # outline used by the existing ball / cards
BLACK = hexc("000000")
NAVY = hexc("222034")
PLUM = hexc("45283c")
BROWN_D = hexc("663931")
BROWN = hexc("8f563b")
ORANGE = hexc("df7126")
TAN = hexc("d9a066")
SKIN = hexc("eec39a")
YELLOW = hexc("fbf236")
LIME = hexc("99e550")
GREEN = hexc("6abe30")
TEAL = hexc("37946e")
OLIVE = hexc("4b692f")
OLIVE_D = hexc("524b24")
SLATE = hexc("323c39")
INDIGO = hexc("3f3f74")
BLUE_D = hexc("306082")
BLUE = hexc("5b6ee1")
SKY = hexc("639bff")
CYAN = hexc("5fcde4")
ICE = hexc("cbdbfc")
WHITE = hexc("ffffff")
GREY_L = hexc("9badb7")
GREY = hexc("847e87")
GREY_D = hexc("696a6a")
GREY_DD = hexc("595652")
VIOLET = hexc("76428a")
RED = hexc("ac3232")
RED_D = hexc("922a2a")      # from the fire explosion sheet
PINK = hexc("d95763")
MUSTARD = hexc("8a6f30")
# Existing MiniGolf tileset greens (not in DB32, kept for continuity)
GRASS_D = hexc("508f24")
GRASS_M = hexc("73ac3c")
# Existing ball shades
BALL_C = hexc("b7b8ba")
BALL_D = hexc("c1c2c6")
CLEAR = (0, 0, 0, 0)


def shadow(a=80):
    return (28, 19, 26, a)


# ---------------------------------------------------------------- drawing helpers
def canvas(w=16, h=16):
    return Image.new("RGBA", (w, h), CLEAR)


def px(im, x, y, c):
    if 0 <= x < im.width and 0 <= y < im.height:
        im.putpixel((int(x), int(y)), c)


def get(im, x, y):
    if 0 <= x < im.width and 0 <= y < im.height:
        return im.getpixel((x, y))
    return CLEAR


def disc(im, cx, cy, r, c):
    for y in range(im.height):
        for x in range(im.width):
            if (x - cx) ** 2 + (y - cy) ** 2 <= r * r:
                px(im, x, y, c)


def ellipse(im, cx, cy, rx, ry, c):
    for y in range(im.height):
        for x in range(im.width):
            if rx > 0 and ry > 0 and ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0:
                px(im, x, y, c)


def rect(im, x0, y0, x1, y1, c):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            px(im, x, y, c)


def line(im, x0, y0, x1, y1, c):
    steps = int(math.ceil(max(abs(x1 - x0), abs(y1 - y0), 1)))
    for i in range(steps + 1):
        t = i / steps
        px(im, round(x0 + (x1 - x0) * t), round(y0 + (y1 - y0) * t), c)


def outline(im, c=K, diagonal=False):
    """Draw a 1px outline around every opaque region (on transparent neighbours)."""
    src = im.copy()
    n = [(1, 0), (-1, 0), (0, 1), (0, -1)]
    if diagonal:
        n += [(1, 1), (-1, 1), (1, -1), (-1, -1)]
    for y in range(im.height):
        for x in range(im.width):
            if src.getpixel((x, y))[3] != 0:
                continue
            if any(get(src, x + dx, y + dy)[3] == 255 for dx, dy in n):
                px(im, x, y, c)
    return im


def ascii_img(rows, mapping, w=16, h=16, ox=0, oy=0):
    im = canvas(w, h)
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch in mapping:
                px(im, ox + x, oy + y, mapping[ch])
    return im


def shift(im, dx, dy):
    out = canvas(im.width, im.height)
    out.paste(im, (dx, dy), im)
    return out


def recolor(im, mapping):
    out = im.copy()
    for y in range(im.height):
        for x in range(im.width):
            c = im.getpixel((x, y))
            if c in mapping:
                out.putpixel((x, y), mapping[c])
    return out


def silhouette(im, c):
    out = canvas(im.width, im.height)
    for y in range(im.height):
        for x in range(im.width):
            if im.getpixel((x, y))[3] > 0:
                out.putpixel((x, y), c)
    return out


def rng(name):
    return random.Random(int(hashlib.md5(name.encode()).hexdigest()[:8], 16))


# ---------------------------------------------------------------- ball
BALL_BASE = [
    "..KKKK..",
    ".KHHBBK.",
    "KHHBBBBK",
    "KHBBBBSK",
    "KBBBBBSK",
    "KBBBBSSK",
    ".KBSSSK.",
    "..KKKK..",
]
BALL_MAP = {"K": K, "H": WHITE, "B": ICE, "S": BALL_C}
DIMPLE = {WHITE: ICE, ICE: BALL_D, BALL_D: BALL_C, BALL_C: GREY_L}
DIMPLES = [(1, 2), (5, 2), (3, 4), (7, 4), (1, 6), (5, 6), (3, 0), (7, 0)]


def ball_frame(dx=0, dy=0):
    im = ascii_img(BALL_BASE, BALL_MAP, ox=4, oy=4)
    for (x, y) in DIMPLES:
        bx, by = (x + dx) % 8, (y + dy) % 8
        c = get(im, 4 + bx, 4 + by)
        if c in DIMPLE:
            px(im, 4 + bx, 4 + by, DIMPLE[c])
    return im


def ball_roll_x():
    return [ball_frame(dx=2 * f) for f in range(4)]


def ball_roll_y():
    return [ball_frame(dy=-2 * f) for f in range(4)]


def ball_sink():
    frames = [ball_frame()]
    for r, body, rim in [(2.6, BALL_C, GREY), (1.7, GREY, GREY_DD), (0.8, GREY_DD, SLATE)]:
        im = canvas()
        disc(im, 7.5, 7.5, r, body)
        disc(im, 7.0, 7.0, r * 0.5, rim if r < 1 else ICE)
        outline(im)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- aim + fx
def aim_dot():
    im = canvas()
    rect(im, 7, 7, 8, 8, WHITE)
    return [outline(im, K)]


def aim_ring():
    im = canvas()
    for y in range(16):
        for x in range(16):
            d = math.hypot(x - 7.5, y - 7.5)
            if 2.6 <= d <= 3.6:
                px(im, x, y, WHITE)
    return [outline(im, K)]


def puff(light, mid, dark, name):
    r = rng(name)
    frames = []
    spec = [  # (spread, radius, colour index)
        (0.0, 1.6, 0), (2.0, 2.2, 0), (3.4, 2.4, 1), (4.6, 1.8, 1), (5.6, 1.0, 2)]
    start = r.uniform(0, math.tau)
    angles = [start + k * math.tau / 3 for k in range(3)]
    for i, (spread, rad, ci) in enumerate(spec):
        im = canvas()
        for a in angles:
            cx = 7.5 + math.cos(a) * spread
            cy = 7.5 + math.sin(a) * spread * 0.8
            disc(im, cx, cy, rad, [light, mid, dark][ci])
        for a in angles:  # bottom shading pass, then highlights, so blobs stay readable
            cx = 7.5 + math.cos(a) * spread
            cy = 7.5 + math.sin(a) * spread * 0.8
            if ci < 2 and rad > 1.5:
                disc(im, cx - 0.7, cy - 0.8, rad * 0.5, light if ci else WHITE)
        if ci < 2:
            for y in range(15, 0, -1):
                for x in range(16):
                    if get(im, x, y)[3] and not get(im, x, y + 1)[3]:
                        px(im, x, y, [mid, dark, dark][ci + 1 if ci < 2 else 2])
        if i >= 3:  # break the puff up as it fades
            for y in range(16):
                for x in range(16):
                    if (x + y + i) % 2 == 0:
                        px(im, x, y, CLEAR)
        frames.append(im)
    return frames


def dust():
    return puff(WHITE, ICE, GREY_L, "dust")


def sand_puff():
    return puff(SKIN, TAN, BROWN, "sand")


def hit_spark():
    frames = []
    im = canvas()
    for d in range(-2, 3):
        px(im, 7 + d, 7, YELLOW); px(im, 7, 7 + d, YELLOW)
    px(im, 7, 7, WHITE)
    frames.append(im)
    im = canvas()
    for a in range(8):
        ang = a * math.pi / 4
        for t in range(1, 5):
            px(im, round(7.5 + math.cos(ang) * t), round(7.5 + math.sin(ang) * t), YELLOW if t < 3 else ORANGE)
    disc(im, 7.5, 7.5, 1.2, WHITE)
    frames.append(im)
    im = canvas()
    for a in range(8):
        ang = a * math.pi / 4 + 0.2
        px(im, round(7.5 + math.cos(ang) * 5), round(7.5 + math.sin(ang) * 5), YELLOW)
        px(im, round(7.5 + math.cos(ang) * 6), round(7.5 + math.sin(ang) * 6), ORANGE)
    frames.append(im)
    im = canvas()
    for a in range(0, 8, 2):
        ang = a * math.pi / 4 + 0.4
        px(im, round(7.5 + math.cos(ang) * 7), round(7.5 + math.sin(ang) * 7), ORANGE)
    frames.append(im)
    return frames


def splash():
    frames = []
    for f in range(6):
        im = canvas()
        ring = 1.5 + f * 1.1
        for y in range(16):
            for x in range(16):
                d = math.hypot((x - 7.5), (y - 7.5) * 1.35)
                if abs(d - ring) < 0.6 and f < 5:
                    px(im, x, y, CYAN if f < 3 else SKY)
        if f < 4:  # droplets thrown upward
            h = [0, 3, 4, 3][f]
            for dx in (-3, 0, 3):
                px(im, 7 + dx + (1 if dx > 0 else 0), 7 - h - (1 if dx == 0 else 0), WHITE)
                px(im, 7 + dx + (1 if dx > 0 else 0), 8 - h - (1 if dx == 0 else 0), ICE)
        if f >= 4:
            for (x, y) in [(3, 7), (12, 8), (7, 4), (8, 11)]:
                px(im, x, y, SKY)
        if f == 0:
            disc(im, 7.5, 7.5, 1.4, WHITE)
        frames.append(im)
    return frames


def coin():
    frames = []
    for w in [3.5, 2.5, 0.8, 2.5]:
        im = canvas()
        ellipse(im, 7.5, 7.5, w + 0.2, 3.7, MUSTARD)
        if w > 1:
            ellipse(im, 7.5, 7.5, w - 0.8, 2.9, YELLOW)
            px(im, 6 if w > 3 else 7, 6, WHITE)
            if w > 3:
                line(im, 8, 6, 8, 9, ORANGE)
        outline(im)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- hole
def cup():
    im = canvas()
    for y in range(16):
        for x in range(16):
            d = math.hypot(x - 7.5, (y - 7.5) * 1.1)
            if d <= 4.6:
                px(im, x, y, ICE if d > 3.7 else K)
    # lit far wall inside the cup (top), dark near wall (bottom)
    for x in range(5, 11):
        px(im, x, 5, GREY_DD)
    for x in range(6, 10):
        px(im, x, 6, SLATE)
    for x in range(5, 11):
        px(im, x, 12, GREY_L)
    return [im]


def flag_frames(cloth, cloth_hi, amp=1.0, face=None, gust=False, eye=None):
    frames = []
    for f in range(4):
        im = canvas(16, 32)
        # pole: 2px, base at y=29
        for y in range(5, 30):
            px(im, 7, y, WHITE)
            px(im, 8, y, GREY_L)
        px(im, 7, 4, YELLOW); px(im, 8, 4, ORANGE)
        ellipse(im, 7.5, 29.5, 3.2, 1.2, shadow())
        cl = canvas(16, 32)
        for i in range(7):
            off = round(math.sin(f * math.pi / 2 + i * 0.9) * amp * (i / 6))
            top = 6 + off + (i // 3)
            bot = 12 + off - (i // 3)
            for y in range(top, bot + 1):
                px(cl, 9 + i, y, cloth_hi if y == top else cloth)
        outline(cl)
        im.alpha_composite(cl)
        if face:
            fx = 11
            fy = 8 + round(math.sin(f * math.pi / 2 + 2 * 0.9) * amp * (2 / 6))
            px(im, fx, fy, K); px(im, fx + 2, fy, K)
            px(im, fx, fy - 1, face); px(im, fx + 2, fy - 1, face)
        if eye:
            glow = [eye[0], eye[0], eye[1], WHITE][f]
            fy = 9 + round(math.sin(f * math.pi / 2 + 2 * 0.9) * amp * (2 / 6))
            px(im, 12, fy, glow)
            if f >= 2:
                px(im, 11, fy, eye[0]); px(im, 13, fy, eye[0])
        if gust:
            for g, (gy, glen) in enumerate([(5, 3), (14, 4), (17, 2)]):
                gx = (f * 3 + g * 5) % 12
                for t in range(glen):
                    px(im, gx + t + 2, gy, ICE)
        frames.append(im)
    return frames


def goal_flag():
    return flag_frames(RED, PINK, amp=1.0)


# ---------------------------------------------------------------- terrain tiles
def speckle(base, specks, name):
    im = Image.new("RGBA", (16, 16), base)
    r = rng(name)
    for colour, count, tall in specks:
        for _ in range(count):
            x, y = r.randrange(16), r.randrange(16)
            px(im, x, y, colour)
            if tall:
                px(im, x, (y + 1) % 16, colour)
    return im


def tuft_tile(base, tuft, tip, name, count=7):
    im = Image.new("RGBA", (16, 16), base)
    r = rng(name)
    for _ in range(count):
        x, y = r.randrange(16), r.randrange(16)
        px(im, x, y, tuft); px(im, (x + 2) % 16, y, tuft); px(im, (x + 1) % 16, (y + 1) % 16, tuft)
        px(im, x, (y - 1) % 16, tip); px(im, (x + 2) % 16, (y - 1) % 16, tip)
    return im


def terrain():
    tiles = [
        speckle(GREEN, [(LIME, 10, True), (GRASS_M, 6, False)], "fairway_light"),
        speckle(GRASS_M, [(GREEN, 8, True), (GRASS_D, 6, False)], "fairway_dark"),
        tuft_tile(GRASS_D, OLIVE, GREEN, "rough"),
        speckle(LIME, [(GREEN, 6, False), (hexc("a8ea62"), 4, False)], "green"),
        speckle(TAN, [(SKIN, 22, False), (BROWN, 5, False), (MUSTARD, 3, False)], "sand"),
        speckle(GRASS_D, [(OLIVE, 10, False), (GRASS_M, 4, False)], "tee_box"),
    ]
    return tiles


def water():
    frames = []
    waves = [(1, 3), (9, 6), (4, 10), (12, 13)]
    for f in range(4):
        im = Image.new("RGBA", (16, 16), SKY)
        for (x, y) in waves:
            x = (x + f * 4) % 16
            for t in range(4):
                px(im, (x + t) % 16, (y + 1) % 16, BLUE)
            px(im, x % 16, y, CYAN); px(im, (x + 1) % 16, (y - 1) % 16, CYAN); px(im, (x + 2) % 16, y, CYAN)
            if (f + x) % 3 == 0:
                px(im, (x + 1) % 16, (y - 1) % 16, ICE)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- obstacles
def windmill():
    base = canvas(32, 32)
    ellipse(base, 18.5, 19.5, 11, 10, shadow())
    disc(base, 15.5, 15.5, 9.5, RED)
    for a in range(8):  # roof shingle ridges
        ang = a * math.pi / 4
        line(base, 15.5, 15.5, round(15.5 + math.cos(ang) * 9), round(15.5 + math.sin(ang) * 9), RED_D)
    disc(base, 13.5, 12.5, 4.5, PINK)
    for a in range(8):
        ang = a * math.pi / 4
        line(base, 15.5, 15.5, round(15.5 + math.cos(ang) * 5), round(15.5 + math.sin(ang) * 5), RED)
    disc(base, 15.5, 15.5, 2.2, BROWN)
    outline(base)
    blades = canvas(32, 32)
    for a in range(4):
        b = canvas(32, 32)
        rect(b, 15, 3, 16, 15, BROWN)            # arm
        rect(b, 17, 3, 20, 12, TAN)              # sail
        for y in range(4, 12, 2):
            line(b, 17, y, 20, y, BROWN)         # lattice
        line(b, 18, 3, 18, 12, SKIN)
        outline(b)
        for _ in range(a):  # exact 90-degree turns about the sprite centre (no resampling)
            b = b.transpose(Image.Transpose.ROTATE_270)
        blades.alpha_composite(b)
    disc(blades, 15.5, 15.5, 2.0, GREY_DD)
    px(blades, 15, 15, GREY_L)
    return [base, blades]


def bumper():
    frames = []
    for (r_out, inner, hi) in [(5.0, PINK, WHITE), (6.0, YELLOW, WHITE), (5.4, WHITE, WHITE)]:
        im = canvas()
        disc(im, 7.5, 7.5, r_out, RED)
        disc(im, 7.5, 7.5, r_out - 1.8, inner)
        disc(im, 6.5, 6.0, 1.2, hi)
        outline(im)
        frames.append(im)
    return frames


def sprinkler():
    frames = []
    dirs = [(1, 0), (0, 1), (-1, 0), (0, -1)]
    for dx, dy in dirs:
        im = canvas()
        disc(im, 7.5, 7.5, 3.2, GREY_DD)
        disc(im, 7.5, 7.5, 2.0, GREY_L)
        px(im, 7, 7, WHITE)
        for t in range(2, 5):
            px(im, round(7.5 + dx * t), round(7.5 + dy * t), GREY_D)
        outline(im)
        frames.append(im)
    return frames


def spray():
    frames = []
    for f in range(4):
        im = canvas()
        for k in range(4):
            x = 1 + ((k * 4 + f) % 15)
            spread = x * 0.35
            for s in (-1, 0, 1):
                y = round(7.5 + s * spread)
                px(im, x, y, ICE if k % 2 else CYAN)
        frames.append(im)
    return frames


def mower():
    frames = []
    for f in range(2):
        im = canvas()
        rect(im, 4, 4, 12, 11, GREY_DD)          # deck
        rect(im, 5, 5, 10, 10, RED)              # body
        rect(im, 6, 6, 8, 9, PINK)               # engine cover
        px(im, 7, 7, YELLOW)                     # fuel cap
        rect(im, 11, 5, 12, 10, GREY_L)          # blade guard
        for wx, wy in [(4, 3), (11, 3), (4, 12), (11, 12)]:
            rect(im, wx, wy, wx + 1, wy, K)
        line(im, 1, 5, 3, 6, GREY); line(im, 1, 10, 3, 9, GREY)   # handle
        line(im, 1, 5, 1, 10, BROWN_D)
        outline(im)
        if f == 1:  # clippings flicking out the back
            for (x, y) in [(0, 2), (2, 13), (0, 12)]:
                px(im, x, y, LIME)
        else:
            for (x, y) in [(1, 1), (0, 13)]:
                px(im, x, y, GREEN)
        frames.append(im)
    return frames


def rake_gate():
    frames = []
    # closed: wooden beam across the whole tile (tiles seamlessly left-right)
    im = canvas()
    rect(im, 0, 5, 15, 5, K)
    rect(im, 0, 6, 15, 7, BROWN)
    rect(im, 0, 6, 15, 6, TAN)
    rect(im, 0, 8, 15, 8, K)
    for x in range(1, 16, 3):
        rect(im, x, 9, x, 11, GREY_L)
        px(im, x, 12, K)
    frames.append(im)
    # half: beam sinking into the slot
    im = canvas()
    rect(im, 0, 8, 15, 8, K)
    rect(im, 0, 9, 15, 9, BROWN)
    rect(im, 0, 10, 15, 10, K)
    for x in range(1, 16, 3):
        px(im, x, 11, GREY_L)
    frames.append(im)
    # open: just the slot in the turf
    im = canvas()
    rect(im, 0, 10, 15, 10, OLIVE)
    rect(im, 0, 11, 15, 11, K)
    frames.append(im)
    return frames


def tree():
    im = canvas(32, 32)
    ellipse(im, 18.5, 22.5, 12, 7, shadow())
    blob = canvas(32, 32)
    disc(blob, 15.5, 15.0, 11.5, OLIVE)
    for (x, y, r) in [(11, 11, 6.5), (19, 10, 6), (15, 17, 6.5), (21, 17, 5)]:
        disc(blob, x, y, r, TEAL)
    for (x, y, r) in [(10, 9, 3), (18, 8, 2.8), (13, 15, 2.5)]:
        disc(blob, x, y, r, GREEN)
    for (x, y) in [(9, 8), (17, 7), (12, 14), (21, 15)]:
        px(blob, x, y, LIME)
    outline(blob)
    im.alpha_composite(blob)
    return [im]


def bush():
    im = canvas()
    ellipse(im, 8.5, 10.5, 6, 3.5, shadow())
    blob = canvas()
    disc(blob, 7.5, 7.5, 5.5, OLIVE)
    disc(blob, 6.5, 6.5, 4, TEAL)
    disc(blob, 5.5, 5.5, 1.8, GREEN)
    px(blob, 5, 5, LIME)
    outline(blob)
    im.alpha_composite(blob)
    return [im]


def slope_arrows():
    frames = []
    for f in range(4):
        im = canvas()
        for k in range(2):
            y0 = (k * 8 - f * 2) % 16
            for t in range(4):
                c = (255, 255, 255, 110)
                px(im, 7 - t, (y0 + t) % 16, c); px(im, 8 + t, (y0 + t) % 16, c)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- enemies
TEE_MAP = {"K": K, "R": hexc("ca0000"), "D": hexc("920606"), "P": PINK, "W": WHITE,
           "Y": YELLOW, "I": ICE, "O": ORANGE}

# 9x12 golf tee: cup (with an angry face) on top, tapering shaft, tip pointing down.
# The enemy moves along -transform.up, so the tip always leads toward the player.
_TEE_CUP = [
    "..KKKKK..",
    ".KPPPRRK.",
    "KPWRRRWRK",
    "KRWKRKWRK",
    "KDRRRRRDK",
    ".KDDDDDK.",
]
_TEE_SHAFT = [
    "..KRRDK..",
    "..KPRDK..",
    "...KRK...",
    "...KRK...",
    "...KDK...",
    "....K....",
]


def tee():
    idle0 = _TEE_CUP + _TEE_SHAFT
    # breathe: cup sinks one pixel into the shaft
    idle1 = ["........."] + _TEE_CUP + _TEE_SHAFT[1:]
    blink = list(idle0)
    blink[2] = "KPRRRRRRK"
    blink[3] = "KRDDRDDRK"
    # wind-up: squashed, glowing yellow eyes
    wind0 = [
        ".KKKKKKK.",
        "KPPPRRRRK",
        "KPYRRRYRK",
        "KRYKRKYRK",
        "KDRRRRRDK",
        ".KDDDDDK.",
        "..KPRDK..",
        "...KRK...",
        "...KDK...",
        "....K....",
    ]
    # dash: stretched thin, speed lines trailing behind the cup
    dash = [
        "...I.I...",
        ".I.I.I.I.",
        "...KKK...",
        "..KPPRK..",
        ".KYRRRYK.",
        ".KYKRKYK.",
        ".KDRRRDK.",
        "..KDDDK..",
        "...KRK...",
        "...KPK...",
        "...KRK...",
        "...KRK...",
        "...KDK...",
        "....K....",
    ]
    death0 = [
        "..KKKKK..",
        ".KPPPRRK.",
        "KRRRRRRRK",
        "KRKRRRKRK",
        ".KDKRKDK.",
        "..KK.KK..",
        ".........",
        "..KRRDK..",
        "..KPRDK..",
        "...KRK...",
        "...KDK...",
        "....K....",
    ]
    death1 = [
        ".KK...KK.",
        "KPK...KRK",
        ".K.....K.",
        ".........",
        "....O....",
        "...O.O...",
        "....O....",
        ".........",
        "..KR.....",
        "...K..KDK",
        "......KK.",
        ".........",
    ]
    frames = [
        ascii_img(idle0, TEE_MAP, ox=3, oy=2),
        ascii_img(idle1, TEE_MAP, ox=3, oy=2),
        ascii_img(wind0, TEE_MAP, ox=3, oy=4),
        ascii_img(wind0, TEE_MAP, ox=4, oy=4),
        ascii_img(dash, TEE_MAP, ox=3, oy=0),
    ]
    frames.append(silhouette(frames[0], WHITE))
    frames.append(ascii_img(death0, TEE_MAP, ox=3, oy=1))
    frames.append(ascii_img(death1, TEE_MAP, ox=3, oy=2))
    frames.append(ascii_img(blink, TEE_MAP, ox=3, oy=2))
    return frames


def wind_flag():
    return flag_frames(BLUE, SKY, amp=2.0, face=ICE, gust=True)


def laser_flag():
    return flag_frames(RED_D, RED, amp=0.6, eye=(ORANGE, YELLOW))


def golf_cart():
    frames = []
    for f in range(2):
        im = canvas(32, 32)
        ellipse(im, 17.5, 18.5, 14, 10, shadow())
        body = canvas(32, 32)
        for wx in (9, 21):  # wheels poke out top and bottom
            rect(body, wx, 6, wx + 4, 7, K)
            rect(body, wx, 24, wx + 4, 25, K)
            px(body, wx + (1 if f else 3), 6, GREY_DD)
            px(body, wx + (1 if f else 3), 25, GREY_DD)
        rect(body, 6, 8, 27, 23, GREY_L)        # chassis
        rect(body, 9, 9, 23, 22, WHITE)          # roof
        rect(body, 9, 21, 23, 22, ICE)
        rect(body, 9, 15, 23, 16, RED)           # racing stripe
        rect(body, 24, 10, 26, 21, CYAN)         # windshield
        px(body, 25, 13, K); px(body, 25, 18, K)  # angry eyes
        px(body, 24, 12, K); px(body, 24, 19, K)
        rect(body, 27, 10, 28, 21, GREY_L)       # bumper
        px(body, 28, 11, YELLOW); px(body, 28, 20, YELLOW)
        rect(body, 2, 11, 6, 20, BROWN)          # golf bag on the back
        rect(body, 3, 12, 5, 19, BROWN_D)
        for y in (12, 15, 18):
            rect(body, 1, y, 2, y + 1, GREY)     # club heads
        outline(body)
        im.alpha_composite(body)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- UI icons
def icons():
    putter = canvas()
    line(putter, 11, 1, 6, 11, GREY_L)
    line(putter, 12, 1, 7, 11, GREY)
    rect(putter, 11, 1, 12, 3, BROWN_D)      # grip
    rect(putter, 3, 11, 8, 12, GREY_L)       # head
    rect(putter, 3, 13, 8, 13, GREY_DD)
    outline(putter)
    flag = canvas()
    line(flag, 5, 2, 5, 13, WHITE)
    rect(flag, 6, 2, 11, 6, RED)
    rect(flag, 6, 2, 11, 2, PINK)
    ellipse(flag, 5.5, 13.5, 3, 1.2, GREY_L)
    outline(flag)
    heart = ascii_img([".KK.KK.", "KPRKRRK", "KPRRRRK", ".KRRRK.", "..KRK..", "...K..."],
                      {"K": K, "R": RED, "P": PINK}, ox=4, oy=5)
    return [putter, flag, heart]


# ---------------------------------------------------------------- course walls (Phase 2)
RAIL = [WHITE, WHITE, ICE, GREY_L, K]   # from the fairway side inwards


def out_of_bounds_base(name):
    im = Image.new("RGBA", (16, 16), OLIVE)
    r = rng(name)
    for _ in range(9):
        x, y = r.randrange(16), r.randrange(16)
        px(im, x, y, OLIVE_D); px(im, (x + 1) % 16, (y + 1) % 16, OLIVE_D)
    for _ in range(5):
        px(im, r.randrange(16), r.randrange(16), GRASS_D)
    return im


def course_wall_edges():
    """16 tiles indexed by which sides touch fairway: N=1, E=2, S=4, W=8."""
    frames = []
    for mask in range(16):
        im = out_of_bounds_base("oob")
        for depth in range(len(RAIL) - 1, -1, -1):       # deep layers first, white rail on top
            c = RAIL[depth]
            for t in range(16):
                if mask & 1: px(im, t, depth, c)            # north: top rows
                if mask & 2: px(im, 15 - depth, t, c)       # east: right columns
                if mask & 4: px(im, t, 15 - depth, c)       # south: bottom rows
                if mask & 8: px(im, depth, t, c)            # west: left columns
        frames.append(im)
    return frames


def course_wall_corners():
    """16 overlays for fairway touching only diagonally: NE=1, SE=2, SW=4, NW=8."""
    frames = []
    for mask in range(16):
        im = canvas()
        for bit, (cx, cy) in enumerate([(15, 0), (15, 15), (0, 15), (0, 0)]):
            if not mask & (1 << bit):
                continue
            for y in range(16):
                for x in range(16):
                    depth = max(abs(x - cx), abs(y - cy))
                    if depth < len(RAIL):
                        px(im, x, y, RAIL[depth])
        frames.append(im)
    return frames


# ---------------------------------------------------------------- redesigned original assets
# Health bar layout (shared with the scene's HealthBar fill range and the Level text anchor).
# Same pixel language as the XP bar and the in-game ball: 1px K outlines, flat palette shades,
# a faint white top line, and drawn at the same on-screen pixel size as the world (6 px per pixel).
HP_W, HP_H = 80, 16
HP_BALL_ORIGIN = (1, 2)                 # top-left of the 12x12 ball icon
HP_BALL_CENTRE = (7.0, 8.0)             # where the level number goes
HP_TRACK = (12, 76, 5, 10)              # interior x0..x1, y0..y1 (inclusive)
HP_FILL_START = 13 / HP_W               # first fill column not hidden behind the ball
HP_FILL_END = 77 / HP_W                 # just past the rounded right end

def capsule_mask(w, h, xa, xb, cy, r):
    """Pixels whose centre lies within r of the segment (xa, cy)-(xb, cy)."""
    inside = set()
    for y in range(h):
        for x in range(w):
            cx = min(max(x + 0.5, xa), xb)
            if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r:
                inside.add((x, y))
    return inside


def disc_mask(w, h, cx, cy, r):
    return {(x, y) for y in range(h) for x in range(w)
            if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r}


# The in-game ball (BALL_BASE) redrawn at 12px so a level number fits inside it.
HP_BALL = [
    "....KKKK....",
    "..KKHHBBKK..",
    ".KHHHBBBBBK.",
    ".KHHBBBBBBK.",
    "KHHBBBBBBBSK",
    "KHBBBBBBBBSK",
    "KBBBBBBBBBSK",
    "KBBBBBBBBSSK",
    ".KBBBBBBSSK.",
    ".KBBBBBSSSK.",
    "..KKSSSSKK..",
    "....KKKK....",
]
HP_BALL_DIMPLES = [(4, 1), (9, 3), (2, 7), (10, 6), (5, 9), (8, 9)]   # kept to the rim, clear of the number


def hp_bar_layers():
    """Background, fill, shell and thick shell for the 80x16 health bar: a slim rounded bar in the
    XP bar's style, capped on the left by the golf ball (the player's level is printed on it)."""
    w, h = HP_W, HP_H
    x0, x1, y0, y1 = HP_TRACK
    track = {(x, y) for x in range(x0, x1 + 1) for y in range(y0, y1 + 1)}
    track -= {(x1, y0), (x1, y1)}                     # round the right end off

    bg = canvas(w, h)
    for (x, y) in track:
        px(bg, x, y, hexc("15101a") if y == y0 else NAVY)

    fill = canvas(w, h)
    shades = {y0: PINK, y1 - 1: RED_D, y1: RED_D}
    for (x, y) in track:
        px(fill, x, y, shades.get(y, RED))
    for x in range(x0 + 3, x1 - 1, 7):               # little glints, like the XP bar's
        px(fill, x, y0 + 1, hexc("e8848d"))

    def shell(thick):
        im = canvas(w, h)
        ring = {(x + dx, y + dy) for (x, y) in track for dx, dy in [(1, 0), (-1, 0), (0, 1), (0, -1)]} - track
        if thick:
            ring |= {(x + dx, y + dy) for (x, y) in ring for dx, dy in [(1, 0), (0, 1), (0, -1)]} - track
        ball = ascii_img(HP_BALL, BALL_MAP, w, h, *HP_BALL_ORIGIN)
        solid = ring | track | {(x, y) for y in range(h) for x in range(w) if get(ball, x, y)[3] == 255}
        for (x, y) in solid:                          # drop shadow one pixel down-right, like the world sprites
            if (x + 1, y + 1) not in solid and 0 <= x + 1 < w and 0 <= y + 1 < h:
                px(im, x + 1, y + 1, shadow(80))
        for (x, y) in ring:
            px(im, x, y, K)
        for x in range(x0, x1 + 1):                   # glassy top line over track and fill
            if (x, y0) in track:
                px(im, x, y0, (255, 255, 255, 60))
        for k in (1, 2, 3):                           # quarter marks, top row only (like the XP ticks)
            tx = round(HP_FILL_START * w + (HP_FILL_END - HP_FILL_START) * w * k / 4)
            px(im, tx, y0, (28, 19, 26, 150))
        for (dx, dy) in HP_BALL_DIMPLES:
            x, y = HP_BALL_ORIGIN[0] + dx, HP_BALL_ORIGIN[1] + dy
            c = get(ball, x, y)
            if c in DIMPLE:
                px(ball, x, y, DIMPLE[c])
        im.alpha_composite(ball)
        return im

    return bg, fill, shell(False), shell(True)


def xp_bar_layers():
    """Fill and shell for the 96x16 XP bar. Fill interior is x 9..86, y 6..9."""
    x0, x1, y0, y1 = 9, 86, 6, 9
    fill = canvas(96, 16)
    rect(fill, x0, y0, x1, y0, CYAN)
    rect(fill, x0, y0 + 1, x1, y1 - 1, SKY)
    rect(fill, x0, y1, x1, y1, BLUE)
    for x in range(x0 + 2, x1, 7):
        px(fill, x, y0 + 1, ICE)

    shell = canvas(96, 16)
    ellipse(shell, 48, 11.5, 40, 1.0, shadow(80))
    rect(shell, x0 - 1, y0 - 1, x1 + 1, y0 - 1, K)
    rect(shell, x0 - 1, y1 + 1, x1 + 1, y1 + 1, K)
    rect(shell, x0 - 1, y0, x0 - 1, y1, K)
    rect(shell, x1 + 1, y0, x1 + 1, y1, K)
    for x in (x0 - 1, x1 + 1):                       # rounded ends
        px(shell, x, y0 - 1, CLEAR); px(shell, x, y1 + 1, CLEAR)
    px(shell, x0 - 2, (y0 + y1) // 2, K); px(shell, x0 - 2, (y0 + y1) // 2 + 1, K)
    px(shell, x1 + 2, (y0 + y1) // 2, K); px(shell, x1 + 2, (y0 + y1) // 2 + 1, K)
    for k in range(1, 10):                           # 10% ticks
        tx = x0 + round((x1 - x0 + 1) * k / 10)
        px(shell, tx, y0, (28, 19, 26, 150))
    for x in range(x0, x1 + 1):
        if get(shell, x, y0)[3] == 0:
            px(shell, x, y0, (255, 255, 255, 60))
    return fill, shell


def fire_explosion():
    frames = []
    hot = [WHITE, YELLOW, ORANGE, hexc("f78436"), RED, RED_D]
    r = rng("explosion")
    jag = [r.uniform(-0.8, 0.8) for _ in range(16)]

    def blob(im, radius, colours, cx=7.5, cy=7.5):
        # colours: list of (fraction_of_radius, colour) from outside to inside
        for y in range(16):
            for x in range(16):
                a = math.atan2(y - cy, x - cx)
                k = int(((a + math.pi) / math.tau) * 16) % 16
                d = math.hypot(x - cx, y - cy)
                rr = radius + jag[k]
                for frac, c in colours:
                    if d <= rr * frac:
                        px(im, x, y, c)

    im = canvas()                                     # 0: flash
    blob(im, 3.6, [(1.0, ORANGE), (0.75, YELLOW), (0.4, WHITE)])
    for dx, dy in [(0, -5), (5, 0), (0, 5), (-5, 0)]:
        px(im, round(7.5 + dx), round(7.5 + dy), YELLOW)
    frames.append(im)

    im = canvas()                                     # 1: fireball
    blob(im, 6.4, [(1.0, RED_D), (0.88, RED), (0.72, ORANGE), (0.5, YELLOW), (0.22, WHITE)])
    frames.append(im)

    im = canvas()                                     # 2: rolling fire with smoke starting
    blob(im, 7.4, [(1.0, RED_D), (0.86, ORANGE), (0.6, hexc("f78436")), (0.4, YELLOW)])
    for a in range(4):                                # smoke curling off the rim
        ang = a * math.tau / 4 + 0.8
        x, y = 7.5 + math.cos(ang) * 6.2, 7.5 + math.sin(ang) * 6.2
        disc(im, x, y, 1.4, GREY_DD)
        px(im, round(x - 0.5), round(y - 0.5), GREY)
    frames.append(im)

    im = canvas()                                     # 3: breaking ring of smoke and flame
    for a in range(7):
        ang = a * math.tau / 7 + 0.3
        cx, cy = 7.5 + math.cos(ang) * 5, 7.5 + math.sin(ang) * 5
        disc(im, cx, cy, 2.0, GREY_DD)
        disc(im, cx - 0.4, cy - 0.5, 1.2, GREY)
        if a % 2 == 0:
            px(im, round(cx), round(cy) + 1, ORANGE)
    frames.append(im)

    im = canvas()                                     # 4: smoke wisps and embers
    for a in range(5):
        ang = a * math.tau / 5 + 0.9
        cx, cy = 7.5 + math.cos(ang) * 6, 7.5 + math.sin(ang) * 6
        disc(im, cx, cy - 0.5, 1.3, GREY)
    for y in range(16):
        for x in range(16):
            if (x + y) % 2 and get(im, x, y)[3]:
                px(im, x, y, CLEAR)
    for (x, y) in [(2, 3), (13, 2), (14, 12), (1, 12), (8, 0)]:
        px(im, x, y, ORANGE if x % 2 else YELLOW)
    frames.append(im)
    return frames


PREVIEW_ONLY = False


def overwrite_png(rel, image, allow_resize=False):
    """Redraw one of the user's original PNGs in place, keeping its .meta (and so every reference).
    allow_resize: only for Single-mode sprites, whose rect follows the texture size."""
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
      border: {{x: 0, y: 0, z: 0, w: 0}}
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


def write_sheet(rel, frames, columns=None, pivot=None, names=None, tiles=False):
    """Pack frames (all the same size) into a sheet and write PNG + .meta.

    rel     : path under Assets/Art, e.g. "Player/BallRollX-Sheet.png"
    columns : frames per row (default: all in one row)
    pivot   : (x, y) normalised custom pivot, default centre
    names   : optional sprite names (default <file>_<index>)
    tiles   : use FullRect meshes (tilemaps), and give every frame a 1px extruded border
              so neighbouring frames can't bleed into tile seams when the camera isn't
              at an exact pixel-perfect scale (odd window sizes)
    """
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
        sprites.append(SPRITE.format(
            name=name, x=col * cw + pad, y=(rows - 1 - row) * ch + pad, w=fw, h=fh,
            align=9 if pivot else 0, px=pivot[0] if pivot else 0, py=pivot[1] if pivot else 0,
            sid=stable_guid(rel_key + ":sprite:" + name), iid=iid))
        table.append(f"      {name}: {iid}\n")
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


def build():
    write_sheet("Player/BallRollX-Sheet.png", ball_roll_x())
    write_sheet("Player/BallRollY-Sheet.png", ball_roll_y())
    write_sheet("Player/BallSink-Sheet.png", ball_sink())
    write_sheet("FX/AimDot.png", aim_dot())
    write_sheet("FX/AimRing.png", aim_ring())
    write_sheet("FX/Dust-Sheet.png", dust())
    write_sheet("FX/SandPuff-Sheet.png", sand_puff())
    write_sheet("FX/HitSpark-Sheet.png", hit_spark())
    write_sheet("FX/Splash-Sheet.png", splash())
    write_sheet("Hole/Cup.png", cup())
    write_sheet("Hole/Flag-Sheet.png", goal_flag(), pivot=(0.5, 2.5 / 32))
    write_sheet("Tilemaps/Terrain-Sheet.png", terrain(), columns=3, tiles=True,
                names=["Fairway_Light", "Fairway_Dark", "Rough", "PuttingGreen", "Sand", "TeeBox"])
    write_sheet("Tilemaps/Water-Sheet.png", water(), tiles=True)
    write_sheet("Obstacles/Windmill.png", windmill(), names=["Windmill_Base", "Windmill_Blades"])
    write_sheet("Obstacles/Bumper-Sheet.png", bumper())
    write_sheet("Obstacles/Sprinkler-Sheet.png", sprinkler())
    write_sheet("Obstacles/Spray-Sheet.png", spray())
    write_sheet("Obstacles/Mower-Sheet.png", mower())
    write_sheet("Obstacles/RakeGate-Sheet.png", rake_gate(), tiles=True)
    write_sheet("Obstacles/Tree.png", tree(), pivot=(0.5, 0.3))
    write_sheet("Obstacles/Bush.png", bush())
    write_sheet("Obstacles/SlopeArrows-Sheet.png", slope_arrows(), tiles=True)
    write_sheet("Tee/Tee-Sheet.png", tee(),
                names=["Tee_Idle0", "Tee_Idle1", "Tee_Windup0", "Tee_Windup1", "Tee_Dash",
                       "Tee_Hurt", "Tee_Death0", "Tee_Death1", "Tee_Blink"])
    write_sheet("Enemies/WindFlag-Sheet.png", wind_flag(), pivot=(0.5, 2.5 / 32))
    write_sheet("Enemies/LaserFlag-Sheet.png", laser_flag(), pivot=(0.5, 2.5 / 32))
    write_sheet("Enemies/GolfCart-Sheet.png", golf_cart())
    write_sheet("UI/Icons/Coin-Sheet.png", coin())
    write_sheet("UI/Icons/Icons.png", icons(), names=["Icon_Stroke", "Icon_Par", "Icon_Heart"])
    write_sheet("Tilemaps/CourseWalls-Sheet.png", course_wall_edges(), columns=8, tiles=True)
    write_sheet("Tilemaps/CourseWallCorners-Sheet.png", course_wall_corners(), columns=8, tiles=True)

    # Redrawn versions of the original hand-made assets (same size, same .meta).
    bg, fill, shell, thick = hp_bar_layers()
    overwrite_png("UI/HealthBar/Healthbar background..png", bg, allow_resize=True)
    overwrite_png("UI/HealthBar/InnerHealthbar.png", fill, allow_resize=True)
    overwrite_png("UI/HealthBar/Healthbar Shell.png", shell, allow_resize=True)
    overwrite_png("UI/HealthBar/Healthbar Thicc Shell.png", thick, allow_resize=True)
    xp_fill, xp_shell = xp_bar_layers()
    overwrite_png("UI/EXPBar/EXPInner 1.png", xp_fill)
    overwrite_png("UI/EXPBar/EXPShell 1.png", xp_shell)
    overwrite_png("Abilites/Fire/Fire Explosion-Sheet.png", strip(fire_explosion()))


def preview(out_path, scale=5):
    pad = 4
    rows = [sheet for _, _, sheet in REGISTRY]
    w = max(s.width for s in rows) * scale + pad * 2
    h = sum(s.height * scale + pad for s in rows) + pad
    out = Image.new("RGBA", (w, h), hexc("2b3a22"))
    y = pad
    for s in rows:
        big = s.resize((s.width * scale, s.height * scale), Image.NEAREST)
        out.alpha_composite(big, (pad, y))
        y += big.height + pad
    out.save(out_path)
    print("preview:", out_path)


if __name__ == "__main__":
    if "--out" in sys.argv:  # render somewhere else (e.g. to review before touching Assets)
        ART = os.path.abspath(sys.argv[sys.argv.index("--out") + 1])
        ROOT = os.path.dirname(ART)
        PREVIEW_ONLY = True
    build()
    for rel, guid, sheet in REGISTRY:
        print(f"{rel:55s} {sheet.width}x{sheet.height}  guid {guid}")
    if "--preview" in sys.argv:
        i = sys.argv.index("--preview")
        target = sys.argv[i + 1] if len(sys.argv) > i + 1 else os.path.join(ROOT, "Tools", "ArtGen", "preview.png")
        preview(target)
