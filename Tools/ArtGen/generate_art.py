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

from PIL import Image, ImageChops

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
VIOLET_L = hexc("9a5fc8")    # the Void element (ChoiceScreen.Violet)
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





def goal_flag():
    """The pin: a red flag rippling from a white pole. 32 px wide, so the cloth has room to end."""
    frames = []
    top, height, length = 4, 9, 12
    for f in range(4):
        im = canvas(32, 32)
        ellipse(im, 16.5, 29.5, 4.2, 1.3, shadow())
        cl = canvas(32, 32)
        for i in range(length):
            phase = i * 0.62 - (f + 3) * math.pi / 2     # frame 0 is the one shown when it is still
            off = round(math.sin(phase) * 1.3 * min(1.0, i / 4))
            slope = math.cos(phase)                          # which way the fold faces the light
            body = PINK if slope > 0.45 else RED_D if slope < -0.55 else RED
            for d in range(height):
                px(cl, 17 + i, top + off + d, RED_D if d == height - 1 else body)
            for d in (3, 4, 5):                              # white band across the middle
                px(cl, 17 + i, top + off + d, ICE if slope < -0.55 else WHITE)
        outline(cl)
        im.alpha_composite(cl)
        pole = canvas(32, 32)
        rect(pole, 15, 3, 15, 29, WHITE)
        rect(pole, 16, 3, 16, 29, GREY_L)
        for y in (18, 19, 24, 25):                           # red bands down the pole
            px(pole, 15, y, RED)
            px(pole, 16, y, RED_D)
        rect(pole, 15, 1, 16, 2, YELLOW)
        px(pole, 16, 2, ORANGE)
        outline(pole)
        im.alpha_composite(pole)
        frames.append(im)
    return frames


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


def turf(base, shade, tip, name, tufts, blades):
    """Seamless grass: "v" tufts and single blades (lit tip over a darker root), spread evenly over
    the tile so no clump gives the 16 px repeat away."""
    im = Image.new("RGBA", (16, 16), base)
    r = rng(name)
    spots = []
    for i in range(tufts + blades):
        def gap(p):
            return min((min(abs(p[0] - x), 16 - abs(p[0] - x)) ** 2 + min(abs(p[1] - y), 16 - abs(p[1] - y)) ** 2
                        for x, y in spots), default=0)
        x, y = max([(r.randrange(16), r.randrange(16)) for _ in range(24)], key=gap)
        spots.append((x, y))
        if i < tufts:
            marks = [(0, 0, tip), (2, 0, tip), (0, 1, shade), (2, 1, shade), (1, 2, shade)]
        else:
            marks = [(0, 0, tip), (0, 1, shade)]
        for dx, dy, c in marks:
            px(im, (x + dx) % 16, (y + dy) % 16, c)
    return im


def mown(a, b, tip, name, size):
    """Close-cut turf: a faint checker of mower passes with a few bright blades."""
    im = Image.new("RGBA", (16, 16), a)
    r = rng(name)
    for y in range(16):
        for x in range(16):
            if (x // size + y // size) % 2:
                px(im, x, y, b)
    for _ in range(5):
        px(im, r.randrange(16), r.randrange(16), tip)
    return im


TURF_L, TURF_L_SHADE, TURF_L_TIP = hexc("70bb3a"), hexc("5fa933"), hexc("8bd04c")
TURF_D, TURF_D_SHADE, TURF_D_TIP = hexc("62ac36"), hexc("52982f"), hexc("78c042")
ROUGH, ROUGH_SHADE, ROUGH_TIP = hexc("4f922d"), hexc("3f7b29"), hexc("69a939")


def terrain():
    return [
        turf(TURF_L, TURF_L_SHADE, TURF_L_TIP, "fairway_light", 2, 5),
        turf(TURF_D, TURF_D_SHADE, TURF_D_TIP, "fairway_dark", 2, 5),
        turf(ROUGH, ROUGH_SHADE, ROUGH_TIP, "rough", 6, 6),
        mown(hexc("98dd5a"), hexc("8dd350"), hexc("b0ec74"), "green", 4),
        speckle(TAN, [(SKIN, 22, False), (BROWN, 5, False), (MUSTARD, 3, False)], "sand"),
        mown(hexc("58a03a"), hexc("4e9434"), hexc("6fb546"), "tee_box", 8),
    ]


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
    """A windmill from the front: a cream tower under a red cap, its hub in the middle of the sprite
    (the sails turn about it). The tower stays inside the round collider."""
    base = canvas(32, 32)
    ellipse(base, 18.5, 26.5, 11, 3.5, shadow())
    cream, cream_d = hexc("f0e2c4"), hexc("c9ae86")
    b = canvas(32, 32)
    for y in range(11, 28):                                  # tapering tower
        half = 6.4 + (y - 11) * 0.2
        for x in range(32):
            d = x - 15.5
            if abs(d) <= half:
                px(b, x, y, cream_d if d > half * 0.35 else WHITE if d < -half * 0.6 else cream)
    for y in (15, 19, 23):                                   # stone courses
        for x in range(8 + y % 4, 24, 5):
            if get(b, x, y)[3]:
                px(b, x, y, cream_d)
                px(b, x + 1, y, cream_d if get(b, x + 1, y)[3] else CLEAR)
    rect(b, 13, 22, 17, 27, BROWN_D)                         # door
    rect(b, 14, 21, 16, 21, BROWN_D)
    rect(b, 14, 22, 15, 27, BROWN)
    px(b, 16, 25, YELLOW)
    for y in range(3, 12):                                   # pointed cap with an overhanging brim
        half = min(8.4, 1.2 + (y - 3) * 1.05)
        for x in range(32):
            d = x - 15.5
            if abs(d) <= half:
                px(b, x, y, RED_D if d > half * 0.3 or y == 11 else PINK if d < -half * 0.45 else RED)
    outline(b)
    base.alpha_composite(b)
    blades = canvas(32, 32)
    for a in range(4):
        b = canvas(32, 32)
        rect(b, 17, 3, 20, 12, WHITE)                        # sail cloth on a light frame
        rect(b, 20, 3, 20, 12, cream_d)
        for y in (3, 7, 12):
            rect(b, 17, y, 20, y, cream_d)
        rect(b, 15, 2, 16, 15, TAN)                          # arm
        rect(b, 16, 2, 16, 15, BROWN)
        outline(b)
        for _ in range(a):  # exact 90-degree turns about the sprite centre (no resampling)
            b = b.transpose(Image.Transpose.ROTATE_270)
        blades.alpha_composite(b)
    disc(blades, 15.5, 15.5, 2.6, K)
    disc(blades, 15.5, 15.5, 1.6, MUSTARD)
    px(blades, 15, 15, YELLOW)
    return [base, blades]


def star(im, cx, cy, c, c2):
    """A small five-point star, 7 px across."""
    for y, row in enumerate(["...#...", "..##+..", "#####++", ".####+.", ".##.#+."]):
        for x, ch in enumerate(row):
            if ch != ".":
                px(im, cx - 3 + x, cy - 2 + y, c if ch == "#" else c2)


def bumper(cap=RED, cap_d=RED_D, rim=WHITE, mark=YELLOW, mark_d=ORANGE, body=WHITE, lit=YELLOW):
    """A pinball bumper: a domed cap with a star, on a striped drum in a metal ring.
    Frames: idle, hit (cap slammed down and lit), rebound (popped up)."""
    frames = []
    for state, top in enumerate((6.0, 8.0, 5.0)):
        im = canvas(20, 20)                                  # the sprite's middle is the collider's
        ellipse(im, 10.5, 15.6, 7.6, 2.2, shadow())
        b = canvas(20, 20)
        ellipse(b, 9.5, 14.4, 6.6, 2.6, GREY)                # metal ring round the foot
        ellipse(b, 9.5, 13.6, 6.6, 2.4, GREY_L)
        for y in range(round(top) + 1, 15):                  # drum
            for x in range(4, 16):
                if abs(x - 9.5) <= 5 - max(0, y - 13):
                    stripe = (x - 4) // 2 % 2
                    px(b, x, y, (cap if x < 11 else cap_d) if stripe else (body if x < 12 else GREY_L))
        outline(b)
        c = canvas(20, 20)
        ellipse(c, 9.5, top + 1, 7.0, 4.0, cap_d)            # cap: its edge, a pale rim, the dome
        ellipse(c, 9.5, top, 7.0, 4.0, rim)
        ellipse(c, 9.5, top, 6.0, 3.2, lit if state == 1 else cap)
        star(c, 9, round(top), WHITE if state == 1 else mark, mark_d)
        outline(c)
        b.alpha_composite(c)
        im.alpha_composite(b)
        frames.append(im)
    return frames


def sprinkler():
    """A brass nozzle on a round base, pointing right, down, left, up."""
    frames = []
    for dx, dy in [(1, 0), (0, 1), (-1, 0), (0, -1)]:
        im = canvas()
        ellipse(im, 8.5, 9.5, 5.4, 4.4, shadow())
        base = canvas()
        disc(base, 7.5, 7.5, 4.6, BLUE_D)                    # base plate with four bolts
        disc(base, 7.2, 7.0, 3.6, SKY)
        for x, y in [(5, 5), (10, 5), (5, 10), (10, 10)]:
            px(base, x, y, ICE)
        outline(base)
        im.alpha_composite(base)
        arm = canvas()
        for t in range(-1, 6):                               # nozzle, two pixels thick, flared at the mouth
            for s in ((-1, 0, 1, 2) if t == 5 else (0, 1)):
                x, y = (7 + s, 7 + dy * t + (dy < 0)) if dy else (7 + dx * t + (dx < 0), 7 + s)
                px(arm, x, y, ORANGE if t == 5 else YELLOW if s == 0 else MUSTARD)
        outline(arm)
        im.alpha_composite(arm)
        rect(im, 7, 7, 8, 8, WHITE)
        frames.append(im)
    return frames


def spray():
    """Droplets flying right in three spreading lanes: a white head, a cyan tail and a sky-blue
    underside, so the jet reads on the pale fairway and putting green (it used to be faint)."""
    frames = []
    drops = [(0, 0), (-1, 5), (1, 9), (0, 12), (-1, 2), (1, 14)]   # (lane, phase offset)
    for f in range(4):
        im = canvas()
        for lane, off in drops:
            x = 1 + ((off + f * 4) % 14)
            y = round(7.5 + lane * x * 0.35)
            px(im, x - 1, y, CYAN)
            px(im, x, y, WHITE)
            px(im, x - 1, y + 1, SKY)
            px(im, x, y + 1, SKY)
        frames.append(im)
    return frames


def mower():
    """A push mower from above, driving right: grass box, handle, red deck, engine and four wheels."""
    frames = []
    for f in range(2):
        im = canvas()
        for wx, wy in [(5, 2), (11, 2), (5, 12), (11, 12)]:  # wheels stick out past the deck
            rect(im, wx, wy, wx + 2, wy + 1, SLATE)
            px(im, wx + (f * 2), wy + (wy < 7), GREY_L)      # a tread mark that moves
        rect(im, 4, 4, 13, 11, RED)                          # deck, rounded at the front
        rect(im, 14, 5, 14, 10, RED)
        rect(im, 4, 4, 13, 4, PINK)
        rect(im, 4, 11, 13, 11, RED_D)
        disc(im, 9.5, 7.5, 2.7, GREY_L)                      # engine with its fan
        disc(im, 9.5, 7.5, 1.6, GREY_DD)
        px(im, 9 + f, 7, WHITE)
        px(im, 10 - f, 8, WHITE)
        rect(im, 1, 4, 3, 11, TEAL)                          # grass box
        rect(im, 1, 4, 3, 4, GREEN)
        rect(im, 1, 11, 3, 11, OLIVE)
        outline(im)
        for x, y in ([(0, 2), (2, 14)] if f else [(1, 1), (0, 13)]):
            px(im, x, y, LIME)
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


LEAF_DD = hexc("1f3f26")     # broadleaf canopy: darker than the turf at its foot, light where the sun catches it
LEAF_D = hexc("2d5f2c")
LEAF = hexc("3f8232")
LEAF_L = hexc("64ad35")
LEAF_HI = hexc("a5e04f")


def leaf_clump(im, cx, cy, r, name):
    """A ball of leaves lit from the upper left, its edge and shading broken up into leaves."""
    rr = rng(name)
    for y in range(im.height):
        for x in range(im.width):
            dx, dy = (x - cx) / r, (y - cy) / r
            d = math.hypot(dx, dy)
            if d > 1 + 0.07 * math.sin(math.atan2(dy, dx) * 7 + cx):
                continue
            light = -(dx * 0.55 + dy * 0.85) + rr.uniform(-0.17, 0.17)
            px(im, x, y, LEAF_HI if light > 0.78 else LEAF_L if light > 0.36 else LEAF if light > -0.22
               else LEAF_D if light > -0.68 else LEAF_DD)


def tree():
    """A broadleaf tree: roots and trunk under a crown of leaf clumps."""
    im = canvas(32, 32)
    ellipse(im, 18.5, 26.5, 11.5, 4.5, shadow())
    trunk = canvas(32, 32)
    rect(trunk, 13, 18, 18, 28, BROWN)
    rect(trunk, 13, 18, 14, 27, TAN)
    rect(trunk, 17, 18, 18, 28, BROWN_D)
    line(trunk, 15, 22, 15, 26, BROWN_D)
    for x, y, c in [(12, 27, TAN), (11, 28, TAN), (12, 28, BROWN), (19, 27, BROWN_D), (20, 28, BROWN_D), (19, 28, BROWN_D)]:
        px(trunk, x, y, c)                                   # roots
    outline(trunk)
    im.alpha_composite(trunk)
    crown = canvas(32, 32)
    for i, (x, y, r) in enumerate([(15.5, 7, 6.2), (9, 10.5, 6), (22, 10.5, 6), (7.5, 16, 5.2), (23.5, 16, 5.2), (15.5, 16, 6.6)]):
        leaf_clump(crown, x, y, r, f"tree{i}")
    outline(crown)
    im.alpha_composite(crown)
    return [im]


def bush():
    """A low bush: leaf clumps on the ground, with red berries."""
    im = canvas()
    ellipse(im, 8.5, 13, 7, 2, shadow())
    b = canvas()
    for i, (x, y, r) in enumerate([(5.4, 6.6, 3.7), (10.0, 6.2, 3.8), (3.9, 10, 3.1), (10.9, 10, 3.0), (7.4, 9.8, 3.6)]):
        leaf_clump(b, x, y, r, f"bush{i}")
    rect(b, 0, 13, 15, 15, CLEAR)                            # flat where it meets the turf
    for x, y in [(4, 7), (10, 5), (12, 10), (7, 11)]:
        px(b, x, y, PINK)
        px(b, x + 1, y, RED)
    outline(b)
    im.alpha_composite(b)
    return [im]


# ---------------------------------------------------------------- clubhouse (main menu level)
SHOP_W, SHOP_H = 64, 72      # 4 tiles wide; 3.5 tiles of stall over the wall + 1 tile of doormat
SHOP_BASE = 56               # first row of the doormat = the wall/floor boundary (the sprite's pivot)


def pro_shop():
    """The pro shop: a market stall standing on the course's top wall, with real stock on show (hats on
    the top shelf, balls on the counter). Its doormat hangs one tile down onto the fairway: rolling the
    ball onto the mat opens the shop. The blank board on the awning carries the "PRO SHOP" label
    (world-space text, so it can be renamed without new art)."""
    im = canvas(SHOP_W, SHOP_H)
    body = canvas(SHOP_W, SHOP_H)

    # Dark back of the stall between two posts.
    rect(body, 5, 22, 58, 50, NAVY)
    rect(body, 5, 22, 58, 27, hexc("161421"))             # the awning's shade
    for x in (3, 58):
        rect(body, x, 22, x + 2, 55, BROWN)
        line(body, x, 22, x, 55, TAN)

    # Top shelf: hats, each on a ball.
    rect(body, 6, 42, 57, 42, TAN)
    hat_art = dict(hats())
    for x, name in ((7, "Cap"), (24, "Party"), (41, "Crown")):
        shown = canvas(HAT_W, HAT_H)
        shown.alpha_composite(skin_frame(BALL_SKINS[0][1]), (0, 4))
        shown.alpha_composite(hat_art["Hat_" + name])
        body.alpha_composite(shown, (x, 26))

    # Counter: balls in a row over a planked front, a price tag under each.
    rect(body, 2, 51, 61, 55, BROWN)
    line(body, 2, 51, 61, 51, TAN)
    line(body, 2, 55, 61, 55, BROWN_D)
    skins = dict(BALL_SKINS)
    for x, name in ((8, "Neon"), (18, "Bubblegum"), (28, "Crystal"), (38, "Ember"), (48, "Gold")):
        body.alpha_composite(skin_frame(skins[name]), (x - 4, 39))
        rect(body, x + 2, 52, x + 5, 53, WHITE)
        px(body, x + 3, 53, RED)

    # Striped awning with a scalloped hem.
    for x in range(1, 63):
        stripe = WHITE if ((x - 1) // 6) % 2 == 0 else RED
        rect(body, x, 5, x, 22, stripe)
        if (x - 1) % 6 not in (0, 5):
            px(body, x, 23, stripe)
        px(body, x, 21, GREY_L if stripe == WHITE else RED_D)
    line(body, 1, 5, 62, 5, PINK)

    # Name board on the awning (left blank for the label).
    rect(body, 13, 7, 50, 18, BROWN_D)
    rect(body, 14, 8, 49, 17, TAN)
    line(body, 14, 8, 49, 8, SKIN)
    line(body, 14, 17, 49, 17, BROWN)
    for x in (15, 48):
        px(body, x, 9, BROWN_D)
        px(body, x, 16, BROWN_D)

    outline(body)

    # A little pin flag on top.
    flag = canvas(SHOP_W, SHOP_H)
    line(flag, 54, 0, 54, 4, WHITE)
    rect(flag, 55, 0, 59, 2, YELLOW)
    outline(flag)

    # Shadow along the footing, then the step and the doormat on the fairway.
    rect(im, 4, 56, 59, 57, shadow(70))
    im.alpha_composite(body)
    im.alpha_composite(flag)

    mat = canvas(SHOP_W, SHOP_H)
    rect(mat, 22, 57, 41, 68, PLUM)
    rect(mat, 23, 58, 40, 67, RED_D)
    rect(mat, 24, 59, 39, 66, RED)
    for x in range(24, 40, 2):           # woven edge
        px(mat, x, 59, RED_D)
        px(mat, x + 1, 66, RED_D)
    ellipse(mat, 31.5, 62.5, 3.7, 2.7, MUSTARD)    # the club's coin
    ellipse(mat, 31.5, 62.5, 2.7, 1.8, YELLOW)
    px(mat, 31, 62, WHITE)
    outline(mat)
    rect(mat, 24, 56, 39, 56, GREY_L)    # stone step
    im.alpha_composite(mat)
    return [im]


def course_sign():
    """Wooden signpost beside a course flag in the clubhouse; the course name and difficulty are
    world-space text on the blank board."""
    im = canvas(64, 32)
    ellipse(im, 32.5, 29.5, 24, 2.5, shadow())
    body = canvas(64, 32)
    for x0 in (10, 50):                  # posts
        rect(body, x0, 20, x0 + 3, 29, BROWN)
        line(body, x0, 20, x0, 29, TAN)
    rect(body, 2, 1, 61, 21, BROWN_D)    # board
    rect(body, 3, 2, 60, 20, TAN)
    line(body, 3, 2, 60, 2, SKIN)
    line(body, 3, 20, 60, 20, BROWN)
    for (x, y) in [(5, 4), (58, 4), (5, 18), (58, 18)]:
        px(body, x, y, BROWN_D)          # nails
    outline(body)
    im.alpha_composite(body)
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


# ---------------------------------------------------------------- flag enemies
# Flags are drawn on a 32x32 canvas (pole at x=15-16, foot at y=29.5, cloth flying right), then
# placed on a 48 px wide frame so the toppling death frames fit. The game flips the sprite to
# face the ball. FLAG_MUZZLE is where gusts and beams come from, in drawing pixels.
FLAG_W, FLAG_H = 48, 32
FLAG_PAD = 8
FLAG_POLE_X = 15
FLAG_MUZZLE = (21, 9)


def flag_pole(im):
    for y in range(5, 30):
        px(im, FLAG_POLE_X, y, WHITE)
        px(im, FLAG_POLE_X + 1, y, GREY_L)
    px(im, FLAG_POLE_X, 4, YELLOW); px(im, FLAG_POLE_X + 1, 4, ORANGE)


def flag_cloth(cloth, hi, length=9, top=6, bottom=13, amp=1.0, phase=0.0, bulge=0.0, taper=1):
    """Cloth flying from the pole: a wave travels along it (amp, phase), bulge puffs the middle."""
    cl = canvas(32, 32)
    x0 = FLAG_POLE_X + 2
    for i in range(length):
        t = i / max(1, length - 1)
        off = round(math.sin(phase + i * 0.8) * amp * t)
        puff = round(math.sin(t * math.pi) * bulge)
        shrink = round(t * taper * 2)
        y0 = top + off - puff + shrink // 2
        y1 = bottom + off + puff - (shrink - shrink // 2)
        for y in range(y0, y1 + 1):
            px(cl, x0 + i, y, hi if y == y0 else cloth)
        px(cl, x0 + i, y1, shade(cloth))
    return cl


def shade(c):
    return {BLUE: INDIGO, RED_D: PLUM, RED: RED_D}.get(c, c)


def flag_shadow(im):
    ellipse(im, FLAG_PAD + 15.5, 29.5, 3.6, 1.3, shadow())


def finish_flag(cloth_layer, face=None, shake=0):
    im = canvas(32, 32)
    flag_pole(im)
    outline(cloth_layer)
    im.alpha_composite(cloth_layer)
    if face:
        face(im)
    out = canvas(FLAG_W, FLAG_H)
    flag_shadow(out)
    out.alpha_composite(im, (FLAG_PAD + shake, 0))
    return out


def topple(im, frame, cloth, hi):
    """Death: the flag tips over (rotated about its foot), then snaps, cloth crumpled on the turf."""
    out = canvas(FLAG_W, FLAG_H)
    flag_shadow(out)
    if frame < 2:
        upright = im.copy()
        for y in range(27, 32):                 # drop the shadow, it stays flat on the ground
            for x in range(FLAG_W):
                if upright.getpixel((x, y))[3] < 255:
                    upright.putpixel((x, y), CLEAR)
        out.alpha_composite(upright.rotate([-16, -38][frame], resample=Image.NEAREST,
                                           center=(FLAG_PAD + FLAG_POLE_X + 1, 29.5)))
        return out
    x = FLAG_PAD + FLAG_POLE_X
    for y in range(25, 30):                     # snapped stub
        px(out, x, y, WHITE); px(out, x + 1, y, GREY_L)
    px(out, x + 1, 24, WHITE)
    pile = canvas(FLAG_W, FLAG_H)
    ellipse(pile, x + 7, 28, 5.2, 1.8, cloth)
    for xx in range(x + 3, x + 11):
        px(pile, xx, 27 if xx % 3 else 26, hi)
    rect(pile, x + 9, 20, x + 9, 27, WHITE)     # the rest of the pole, lying behind the cloth
    outline(pile)
    out.alpha_composite(pile)
    r = rng("flag_topple")
    for _ in range(8):
        px(out, r.randrange(x - 6, x + 16), r.randrange(19, 31), [ICE, GREY_L, WHITE][r.randrange(3)])
    return out


def wind_face(mood, f=0):
    """mood: idle (eyes, little mouth), puff (cheeks out, eyes squeezed), blow (mouth wide open)."""
    def draw(im):
        bob = [0, 1, 0, -1][f % 4] if mood == "idle" else 0
        ey = 8 + bob
        if mood == "puff":
            for x in (19, 20, 23, 24):
                px(im, x, ey, K)
            ellipse(im, 19.5, 11 + bob, 1.2, 1.0, SKY)
            ellipse(im, 24.5, 11 + bob, 1.2, 1.0, SKY)
            px(im, 22, 11 + bob, K)
        elif mood == "blow":
            px(im, 19, ey, K); px(im, 19, ey - 1, ICE)
            px(im, 22, ey, K); px(im, 22, ey - 1, ICE)
            rect(im, 24, 9, 26, 11, K)
            px(im, 25, 10, NAVY)
        else:
            px(im, 19, ey, K); px(im, 19, ey - 1, ICE)
            px(im, 22, ey, K); px(im, 22, ey - 1, ICE)
            px(im, 20, ey + 3, K); px(im, 21, ey + 3, K)
    return draw


def wind_flag():
    frames = []
    for f in range(4):                                     # Idle0-3: lazy flapping
        frames.append(finish_flag(flag_cloth(BLUE, SKY, length=10, amp=1.2, phase=f * math.pi / 2),
                                  wind_face("idle", f)))
    for f in range(2):                                     # Windup0-1: drawing a deep breath
        frames.append(finish_flag(flag_cloth(BLUE, SKY, length=10, top=5, bottom=14, amp=0.6,
                                             phase=f * math.pi, bulge=1.4, taper=0),
                                  wind_face("puff"), shake=(-1, 1)[f]))
    for f in range(2):                                     # Gust0-1: blowing flat out
        frames.append(finish_flag(flag_cloth(BLUE, SKY, length=12, top=7, bottom=12, amp=0.5,
                                             phase=f * math.pi, taper=1),
                                  wind_face("blow")))
    for f in range(3):                                     # Death0-2
        frames.append(topple(frames[0], f, BLUE, SKY))
    return frames


def laser_eye(level, f=0):
    """level 0: dim and drowsy, 1: charging (bright, sparks), 2: firing (white hot)."""
    def draw(im):
        cx, cy = FLAG_MUZZLE
        ellipse(im, cx, cy + 0.5, 2.2, 1.6, K)
        if level == 0:
            rect(im, cx - 1, cy, cx + 1, cy + 1, ORANGE)
            px(im, cx, cy + 1, YELLOW)
            rect(im, cx - 2, cy - 1, cx + 2, cy - 1, RED_D)    # heavy lid
        elif level == 1:
            rect(im, cx - 1, cy, cx + 1, cy + 1, YELLOW)
            px(im, cx, cy, WHITE)
            for i, (dx, dy) in enumerate([(-3, -2), (3, -2), (-3, 3), (3, 3)]):
                if (i + f) % 2 == 0:
                    px(im, cx + dx, cy + dy, YELLOW)
        else:
            rect(im, cx - 1, cy, cx + 1, cy + 1, WHITE)
            px(im, cx - 2, cy + 1, YELLOW); px(im, cx + 2, cy, YELLOW)
    return draw


def laser_flag():
    frames = []
    for f in range(4):                                     # Idle0-3: heavy, slow flapping
        frames.append(finish_flag(flag_cloth(RED_D, RED, length=10, amp=0.7, phase=f * math.pi / 2),
                                  laser_eye(0, f)))
    for f in range(2):                                     # Charge0-1
        frames.append(finish_flag(flag_cloth(RED_D, RED, length=10, amp=0.4, phase=f * math.pi),
                                  laser_eye(1, f), shake=(-1, 1)[f]))
    for f in range(2):                                     # Fire0-1
        frames.append(finish_flag(flag_cloth(RED_D, RED, length=10, amp=0.3, phase=f * math.pi),
                                  laser_eye(2, f)))
    for f in range(3):                                     # Death0-2
        frames.append(topple(frames[0], f, RED_D, RED))
    return frames


FLAG_NAMES = ["Idle0", "Idle1", "Idle2", "Idle3", "Windup0", "Windup1", "Attack0", "Attack1",
              "Death0", "Death1", "Death2"]


def wind_streak():
    """A curl of wind, flying right; three frames as it unrolls and thins out."""
    frames = []
    shapes = [
        [(0, 3), (1, 3), (2, 3), (3, 3), (4, 3), (5, 2), (6, 2), (7, 2), (8, 3), (9, 4), (8, 5), (7, 5), (7, 4)],
        [(0, 3), (1, 3), (2, 3), (3, 3), (4, 3), (5, 3), (6, 2), (7, 2), (8, 2), (9, 3), (10, 3), (11, 3)],
        [(3, 3), (4, 3), (6, 3), (7, 3), (9, 3), (10, 3)],
    ]
    for i, pts in enumerate(shapes):
        im = canvas(12, 8)
        cells = set(pts)
        for (x, y) in pts:   # a soft shadow under the curl, so it reads on pale turf
            if (x, y + 1) not in cells:
                px(im, x, y + 1, shadow(90))
        for j, (x, y) in enumerate(pts):
            px(im, x, y, ICE if (i < 2 and j < 3) else WHITE)
        frames.append(im)
    return frames


def laser_beam():
    """Cross-sections of the beam (1 px long, stretched along the beam in game), plus the thin aim line."""
    profiles = [
        [RED, ORANGE, YELLOW, WHITE, YELLOW, ORANGE, RED],
        [CLEAR, RED, ORANGE, WHITE, ORANGE, RED, CLEAR],
        [RED, YELLOW, WHITE, WHITE, WHITE, YELLOW, RED],
        [CLEAR, CLEAR, CLEAR, RED, CLEAR, CLEAR, CLEAR],
    ]
    frames = []
    for prof in profiles:
        im = canvas(1, 7)
        for y, c in enumerate(prof):
            px(im, 0, y, c)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- gopher
GOPHER_MAP = {"K": K, "B": BROWN, "D": BROWN_D, "T": TAN, "S": SKIN, "W": WHITE, "P": PINK, "E": K, "H": hexc("4a2a1e")}
GOPHER_UP = [
    "....KK....KK....",
    "...KDBK..KBDK...",
    "...KBBBKKBBBK...",
    "..KBBBBBBBBBBK..",
    "..KBEWBBBBEWBK..",
    "..KBEEBBBBEEBK..",
    "..KBBBTPPTBBBK..",
    "..KBBTTKKTTBBK..",
    "...KBTTWWTTBK...",
    "...KBSTWWTSBK...",
    "..KBBSSSSSSBBK..",
    "..KBBSSSSSSBBK..",
]
GOPHER_BITE = [
    "....KK....KK....",
    "...KDBK..KBDK...",
    "...KBBBKKBBBK...",
    "..KBBBBBBBBBBK..",
    "..KBKKBBBBKKBK..",
    "..KBBBBBBBBBBK..",
    "..KBBTKKKKTBBK..",
    "..KBTKPPPPKTBK..",
    "...KTKWPPWKTK...",
    "...KBTKKKKTBK...",
    "..KBBSSSSSSBBK..",
    "..KBBSSSSSSBBK..",
]


def dirt_hole(im, cy=12.5, rx=5.6, ry=2.4):
    ellipse(im, 7.5, cy, rx + 1, ry + 1, BROWN_D)
    ellipse(im, 7.5, cy + 0.3, rx, ry, K)
    for x in range(2, 14, 3):
        px(im, x, round(cy - ry - 0.5), BROWN)


def gopher_body(rows, sink=0):
    """The gopher drawn upright, sunk `sink` px into its hole (nothing below the hole's middle shows)."""
    im = canvas()
    for y, row in enumerate(rows):
        oy = y + 1 + sink
        if oy > 12:
            break
        for x, ch in enumerate(row):
            if ch in GOPHER_MAP:
                px(im, x, oy, GOPHER_MAP[ch])
    return im


def gopher():
    frames = []
    for f in range(2):                                          # Mound0-1: tunnelling
        im = canvas()
        ellipse(im, 7.5, 11.5, 5.5, 3.2, BROWN_D)
        ellipse(im, 7.5, 10.8, 4.4, 2.3, BROWN)
        for (x, y) in [(5, 9), (9, 9), (7, 8)]:
            px(im, x + f, y, TAN)
        for (x, y) in [(2, 6), (13, 5), (4, 3)] if f == 0 else [(12, 7), (3, 4), (11, 2)]:
            px(im, x, y, BROWN)
        outline(im)
        frames.append(im)
    for sink in (7, 3):                                         # Rise0-1: popping out of the hole
        im = canvas()
        dirt_hole(im)
        im.alpha_composite(gopher_body(GOPHER_UP, sink))
        frames.append(im)
    for f in range(2):                                          # Up0-1: looking around
        im = canvas()
        dirt_hole(im)
        body = gopher_body(GOPHER_UP)
        if f == 1:                                              # glance the other way
            body = recolor(body, {})
            for (x, y) in [(5, 5), (11, 5), (5, 6), (11, 6)]:
                px(body, x, y, BROWN)
            for (x, y) in [(4, 5), (10, 5)]:
                px(body, x, y, WHITE)
            for (x, y) in [(4, 6), (10, 6)]:
                px(body, x, y, K)
        im.alpha_composite(body)
        frames.append(im)
    im = canvas()                                               # Bite
    dirt_hole(im)
    im.alpha_composite(shift(gopher_body(GOPHER_BITE), 0, -1))
    frames.append(im)
    im = canvas()                                               # Dive
    dirt_hole(im)
    im.alpha_composite(gopher_body(GOPHER_UP, 6))
    frames.append(im)
    for f in range(2):                                          # Death0-1: dazed, then gone
        im = canvas()
        dirt_hole(im)
        if f == 0:
            dazed = gopher_body(GOPHER_UP)
            for (x, y) in [(4, 5), (5, 5), (10, 5), (11, 5)]:
                px(dazed, x, y, BROWN)
            for (x, y) in [(4, 5), (11, 5)]:
                px(dazed, x, y, K)
            im.alpha_composite(shift(dazed, 0, 1))
            for (x, y) in [(2, 1), (8, 0), (13, 2)]:
                px(im, x, y, YELLOW)
        else:
            for (x, y) in [(3, 6), (12, 5), (7, 3), (5, 9), (10, 8)]:
                px(im, x, y, TAN)
        frames.append(im)
    return frames


GOPHER_NAMES = ["Mound0", "Mound1", "Rise0", "Rise1", "Up0", "Up1", "Bite", "Dive", "Death0", "Death1"]


# ---------------------------------------------------------------- ball machine (driving range dispenser)
# 24x24 frames, the foot of the machine on the pivot (12, 21.5). Three chute positions: "side"
# (pointing right; flipped in game for left), "up" (a tube rising behind the cabinet, away from
# the camera) and "down" (a port on the cabinet's front, towards the camera). Muzzles in pixels:
MACHINE_W = 24
MACHINE_MUZZLE = {"side": (22, 15), "up": (19, 3), "down": (11.5, 20)}


def ball_machine_frame(lamp=None, shake=0, recoil=0, broken=0, chute="side"):
    im = canvas(MACHINE_W, MACHINE_W)
    ellipse(im, 11.5, 21.5, 8, 1.6, shadow())
    body = canvas(MACHINE_W, MACHINE_W)
    if chute == "up":                                          # tube behind the cabinet (drawn first)
        rect(body, 17, 3 + recoil, 20, 12, SLATE)
        rect(body, 17, 3 + recoil, 17, 12, GREY)
        rect(body, 18, 3 + recoil, 19, 4 + recoil, K)
    rect(body, 4, 11, 18, 20, GREY_D)                          # cabinet
    rect(body, 4, 11, 18, 11, GREY_L)
    rect(body, 4, 15, 18, 16, GREEN)                           # driving-range stripe
    rect(body, 4, 16, 18, 16, TEAL)
    rect(body, 5, 19, 17, 20, GREY_DD)
    if chute == "side":
        rect(body, 19 - recoil, 13, 22 - recoil, 17, SLATE)      # chute
        rect(body, 19 - recoil, 13, 22 - recoil, 13, GREY)
        rect(body, 21 - recoil, 14, 22 - recoil, 16, K)
    if broken < 2:                                             # glass hopper full of range balls
        ellipse(body, 11, 7, 6.4, 4.6, ICE)
        ellipse(body, 11, 7.4, 5.3, 3.6, hexc("dfe8fb"))
        r = rng("machine_balls")
        for _ in range(9):
            x, y = r.randrange(7, 16), r.randrange(5, 11)
            if ((x - 11) / 5.3) ** 2 + ((y - 7.4) / 3.6) ** 2 <= 1:
                px(body, x + (1 if shake > 0 and y < 8 else 0), y, WHITE)
                px(body, x, y + 1, GREY_L)
        rect(body, 10, 2, 12, 2, GREY_L)
        if broken == 1:
            line(body, 8, 4, 12, 9, K)
            line(body, 12, 9, 15, 6, K)
    else:
        rect(body, 7, 9, 15, 10, ICE)
        px(body, 8, 8, ICE); px(body, 14, 7, ICE)
    if chute == "down":                                        # port on the front panel, facing the camera
        ellipse(body, 11.5, 18.5 - recoil, 3.2, 2.6, SLATE)
        ellipse(body, 11.5, 18.0 - recoil, 3.2, 1.2, GREY)
        ellipse(body, 11.5, 19.2 - recoil, 2.0, 1.4, K)
    lamp_c = lamp or RED_D
    lx = 5 if chute == "up" else 16
    px(body, lx, 11, lamp_c); px(body, lx + 1, 11, lamp_c)
    outline(body)
    if shake:
        body = shift(body, shake, 0)
    im.alpha_composite(body)
    if recoil:
        puff = {"side": [(23, 13), (23, 17), (22, 12)], "up": [(17, 1), (21, 1), (19, 0)],
                "down": [(8, 22), (15, 22), (11, 23)]}[chute]
        for (x, y) in puff:
            px(im, x, y, WHITE)
    return im


def ball_machine_aim(chute):
    """Idle0-1, Windup0-1, Attack0-1 with the chute pointing one way."""
    return [ball_machine_frame(chute=chute), ball_machine_frame(lamp=RED, chute=chute),
            ball_machine_frame(lamp=YELLOW, shake=-1, chute=chute), ball_machine_frame(lamp=ORANGE, shake=1, chute=chute),
            ball_machine_frame(lamp=YELLOW, recoil=2, chute=chute), ball_machine_frame(lamp=ORANGE, recoil=1, chute=chute)]


def ball_machine():
    frames = [ball_machine_frame(), ball_machine_frame(lamp=RED)]                         # Idle0-1
    frames += [ball_machine_frame(lamp=YELLOW, shake=-1), ball_machine_frame(lamp=ORANGE, shake=1)]  # Windup0-1
    frames += [ball_machine_frame(lamp=YELLOW, recoil=2), ball_machine_frame(lamp=ORANGE, recoil=1)]  # Attack0-1
    frames += [ball_machine_frame(broken=1, shake=1), ball_machine_frame(broken=2)]     # Death0-1
    im = ball_machine_frame(broken=2)                                                   # Death2: balls spill
    for (x, y) in [(2, 20), (20, 21), (5, 22), (17, 19)]:
        px(im, x, y, WHITE); px(im, x, y + 1, GREY_L)
    frames.append(im)
    return frames


MACHINE_NAMES = ["Idle0", "Idle1", "Windup0", "Windup1", "Attack0", "Attack1", "Death0", "Death1", "Death2"]
MACHINE_AIM_NAMES = ["Idle0", "Idle1", "Windup0", "Windup1", "Attack0", "Attack1"]


def range_ball():
    """The machine's projectile: a small striped range ball, two spin frames."""
    frames = []
    for f in range(2):
        im = canvas(8, 8)
        disc(im, 3.5, 3.5, 2.6, WHITE)
        if f == 0:
            line(im, 1, 3, 6, 3, RED)
        else:
            line(im, 3, 1, 3, 6, RED)
        px(im, 4, 2, ICE); px(im, 2, 5, ICE)
        outline(im)
        frames.append(im)
    return frames


def laser_hit():
    frames = []
    for f in range(3):
        im = canvas(8, 8)
        r = [1.6, 2.6, 2.0][f]
        disc(im, 3.5, 3.5, r + 0.8, [ORANGE, RED, ORANGE][f])
        disc(im, 3.5, 3.5, r, [YELLOW, ORANGE, YELLOW][f])
        disc(im, 3.5, 3.5, r - 1, WHITE)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- golf cart boss
# 40x36 frames in the ball machine's 3/4 view, pivot on the middle of the wheel footprint
# (CART_PIVOT). Three views: "Side" (driving right; flipped in game for left), "Up" (driving away
# from the camera: the back, with the golf bag) and "Down" (driving at the camera: the angry face).
CART_W, CART_H = 40, 36
CART_FOOT = (20, 29.5)
CART_PIVOT = (CART_FOOT[0] / CART_W, (CART_H - CART_FOOT[1]) / CART_H)
CART_VIEWS = ["Side", "Up", "Down"]
CART_POSES = ["Drive", "Rev", "Stun"]


def cart_wheel_side(im, cx, f):
    disc(im, cx, 29.5, 3.3, K)
    disc(im, cx, 29.5, 1.5, GREY_DD)
    px(im, cx + (-1 if f == 0 else 1), 28 + (0 if f == 0 else 2), GREY)


def cart_wheel_front(im, x0, f):
    rect(im, x0, 24, x0 + 3, 31, K)
    for y in range(25 + f, 31, 2):
        px(im, x0 + 1, y, GREY_DD)


def cart_steam(im, f):
    for i, (x, y) in enumerate([(33, 14), (35, 11), (32, 9)] if f == 0 else [(34, 13), (32, 10), (35, 8)]):
        disc(im, x, y, 1.6 - i * 0.3, ICE if i else WHITE)


def cart_side(f=0, lamp=None, shake=0, exhaust=False, stun=False, wreck=False):
    lamp = lamp or YELLOW
    im = canvas(CART_W, CART_H)
    ellipse(im, 20, 31.5, 17, 2.4, shadow())
    b = canvas(CART_W, CART_H)
    if not wreck:
        rect(b, 7, 5, 31, 7, WHITE)                       # roof canopy
        rect(b, 7, 8, 31, 8, GREY_L)
        rect(b, 9, 9, 9, 21, GREY)                        # posts
        rect(b, 29, 9, 29, 19, GREY)
        for y in range(9, 20):                            # windshield, raked back
            x0 = 30 + (y - 9) // 4
            rect(b, x0, y, x0 + 1, y, CYAN)
        px(b, 30, 11, ICE); px(b, 31, 14, ICE)
    else:
        for x in range(7, 32):                            # caved-in roof
            y = 11 + (x - 7) // 6
            rect(b, x, y, x, y + 1, GREY_L)
        rect(b, 9, 13, 9, 21, GREY)
    rect(b, 2, 10, 6, 23, BROWN)                          # golf bag on the back
    rect(b, 6, 10, 6, 23, BROWN_D)
    rect(b, 2, 15, 6, 16, BROWN_D)
    rect(b, 2, 10, 6, 10, TAN)
    for (x, top) in [(3, 6), (5, 5)]:                     # clubs
        rect(b, x, top + 1, x, 9, GREY_L)
        px(b, x - 1, top, GREY); px(b, x, top, GREY)
    rect(b, 11, 13, 12, 20, BROWN)                        # seat
    rect(b, 11, 19, 22, 21, BROWN)
    rect(b, 11, 19, 22, 19, TAN)
    line(b, 24, 19, 26, 15, K)                            # steering wheel
    rect(b, 25, 14, 27, 14, K)
    rect(b, 4, 22, 35, 28, WHITE)                         # body
    rect(b, 33, 20, 36, 22, WHITE)                        # hood
    rect(b, 4, 27, 35, 28, ICE)
    rect(b, 4, 24, 36, 25, RED)                           # racing stripe
    rect(b, 37, 23, 37, 28, GREY_D)                       # bumpers
    rect(b, 3, 24, 3, 28, GREY_D)
    if stun:
        px(b, 34, 21, K); px(b, 35, 22, K); px(b, 35, 21, K); px(b, 34, 22, K)
    else:
        rect(b, 34, 21, 35, 22, lamp)                     # headlight eye
        line(b, 32, 19, 35, 20, K)                        # angry brow
    cart_wheel_side(b, 10, f)
    if not wreck:
        cart_wheel_side(b, 30, f)
    outline(b)
    if wreck:
        b = recolor(b, {WHITE: GREY_L, ICE: GREY, RED: RED_D, CYAN: GREY_D, YELLOW: K})
        line(b, 14, 23, 18, 27, K); line(b, 26, 22, 24, 26, K)
        for (x, y, r, c) in [(14, 14, 2.2, GREY_DD), (18, 11, 1.8, GREY), (21, 8, 1.4, GREY_DD)]:
            disc(b, x, y, r, c)
    if shake:
        b = shift(b, shake, 0)
    im.alpha_composite(b)
    if exhaust:
        for (x, y, c) in [(1, 27, WHITE), (0, 26, GREY_L), (1, 25, GREY_L)] if f == 0 else [(0, 28, WHITE), (1, 27, GREY_L), (0, 25, WHITE)]:
            px(im, x, y, c)
    if stun:
        cart_steam(im, f)
    return im


def cart_front(f=0, lamp=None, shake=0, exhaust=False, stun=False):
    lamp = lamp or YELLOW
    im = canvas(CART_W, CART_H)
    ellipse(im, 20, 31.5, 16, 2.4, shadow())
    b = canvas(CART_W, CART_H)
    rect(b, 6, 4, 33, 6, WHITE)                           # roof
    rect(b, 6, 7, 33, 7, GREY_L)
    rect(b, 7, 8, 7, 18, GREY); rect(b, 32, 8, 32, 18, GREY)
    rect(b, 8, 8, 31, 15, CYAN)                           # windshield
    line(b, 10, 14, 15, 9, ICE); line(b, 13, 14, 17, 10, ICE)
    rect(b, 18, 13, 21, 13, K)                            # steering wheel behind the glass
    rect(b, 5, 16, 34, 26, WHITE)                         # hood
    rect(b, 5, 26, 34, 26, ICE)
    rect(b, 18, 16, 21, 21, RED)                          # racing stripe
    if stun:
        for (cx, cy) in [(10, 19), (28, 19)]:
            line(b, cx, cy, cx + 2, cy + 2, K); line(b, cx + 2, cy, cx, cy + 2, K)
    else:
        rect(b, 9, 19, 12, 21, lamp)                      # headlight eyes
        rect(b, 27, 19, 30, 21, lamp)
        px(b, 11, 20, K); px(b, 28, 20, K)
        line(b, 8, 17, 13, 19, K)                         # angry brows
        line(b, 31, 17, 26, 19, K)
    rect(b, 14, 22, 25, 25, K)                            # grille mouth with teeth
    for x in range(15, 25, 2):
        px(b, x, 22, WHITE)
        px(b, x + 1, 25, WHITE)
    rect(b, 4, 27, 35, 28, GREY_D)                        # bumper
    rect(b, 4, 27, 35, 27, GREY)
    cart_wheel_front(b, 2, f)
    cart_wheel_front(b, 34, f)
    outline(b)
    if shake:
        b = shift(b, shake, 0)
    im.alpha_composite(b)
    if exhaust:
        for (x, y) in ([(3, 33), (36, 33)] if f == 0 else [(2, 32), (37, 32)]):
            px(im, x, y, WHITE); px(im, x + (1 if x > 20 else -1), y - 1, GREY_L)
    if stun:
        cart_steam(im, f)
    return im


def cart_back(f=0, lamp=None, shake=0, exhaust=False, stun=False):
    lamp = lamp or RED
    im = canvas(CART_W, CART_H)
    ellipse(im, 20, 31.5, 16, 2.4, shadow())
    b = canvas(CART_W, CART_H)
    rect(b, 6, 4, 33, 6, WHITE)                           # roof
    rect(b, 6, 7, 33, 7, GREY_L)
    rect(b, 7, 8, 7, 18, GREY); rect(b, 32, 8, 32, 18, GREY)
    rect(b, 9, 10, 30, 15, BROWN)                         # seat back
    rect(b, 9, 10, 30, 10, TAN)
    rect(b, 5, 16, 34, 26, WHITE)                         # body
    rect(b, 5, 26, 34, 26, ICE)
    rect(b, 7, 19, 9, 20, lamp)                           # tail lights
    rect(b, 30, 19, 32, 20, lamp)
    rect(b, 16, 9, 23, 25, BROWN)                         # golf bag strapped to the back
    rect(b, 23, 9, 23, 25, BROWN_D)
    rect(b, 16, 9, 23, 9, TAN)
    rect(b, 16, 17, 23, 18, BROWN_D)
    for (x, top) in [(17, 3), (19, 2), (22, 4)]:          # clubs over the roof
        rect(b, x, top + 1, x, 8, GREY_L)
        px(b, x, top, GREY); px(b, x + 1, top, GREY)
    rect(b, 4, 27, 35, 28, GREY_D)                        # bumper
    rect(b, 4, 27, 35, 27, GREY)
    cart_wheel_front(b, 2, f)
    cart_wheel_front(b, 34, f)
    outline(b)
    if shake:
        b = shift(b, shake, 0)
    im.alpha_composite(b)
    if exhaust:
        for (x, y) in ([(11, 30), (12, 32)] if f == 0 else [(10, 31), (12, 33)]):
            px(im, x, y, WHITE); px(im, x + 1, y, GREY_L)
    if stun:
        cart_steam(im, f)
    return im


def golf_cart():
    """Every cart frame, named Cart_<View><Pose><i> (Drive, Rev, Stun; 2 frames each) plus Cart_Wreck0."""
    draw = {"Side": cart_side, "Up": cart_back, "Down": cart_front}
    names, frames = [], []
    for view in CART_VIEWS:
        d = draw[view]
        poses = {
            "Drive": [d(f=0), d(f=1)],
            "Rev": [d(f=0, lamp=RED if view != "Up" else YELLOW, shake=-1, exhaust=True),
                    d(f=1, lamp=ORANGE if view != "Up" else WHITE, shake=1, exhaust=True)],
            "Stun": [d(f=0, stun=True), d(f=1, stun=True)],
        }
        for pose in CART_POSES:
            for i, im in enumerate(poses[pose]):
                names.append(f"Cart_{view}{pose}{i}")
                frames.append(im)
    names.append("Cart_Wreck0")
    frames.append(cart_side(wreck=True))
    return names, frames


# The caddie: a walking golf bag in a visor cap, 16x20, pivot between its feet.
CADDIE_W, CADDIE_H = 16, 20
CADDIE_PIVOT = (8 / CADDIE_W, 1.5 / CADDIE_H)


def caddie_frame(pose="idle", f=0):
    im = canvas(CADDIE_W, CADDIE_H)
    ellipse(im, 7.5, 18.5, 4.5, 1.2, shadow())
    b = canvas(CADDIE_W, CADDIE_H)
    up = 1 if (pose == "idle" and f) else (2 if pose == "hop" else 0)
    if pose == "run":
        legs = [(5, 15, 6, 18), (10, 15, 10, 17)] if f == 0 else [(6, 15, 6, 17), (9, 15, 10, 18)]
        for (x0, y0, x1, y1) in legs:
            line(b, x0, y0, x1, y1, BROWN_D)
    elif pose == "hop":
        rect(b, 5, 14, 6, 14, BROWN_D); rect(b, 9, 14, 10, 14, BROWN_D)
    else:
        rect(b, 5, 15, 5, 18, BROWN_D); rect(b, 10, 15, 10, 18, BROWN_D)
    y0 = 6 - up
    for (x, top) in [(5, 1), (9, 0), (11, 2)]:            # clubs poking out of the bag
        rect(b, x, top - up + 1, x, y0, GREY_L)
        px(b, x, top - up, GREY); px(b, x + 1, top - up, GREY)
    rect(b, 3, y0, 12, y0 + 1, GREEN)                     # visor cap (bag rim)
    rect(b, 9, y0 + 1, 14, y0 + 1, TEAL)
    rect(b, 4, y0 + 2, 11, 15 - up, BROWN)                # the bag
    rect(b, 4, y0 + 2, 4, 15 - up, TAN)
    rect(b, 11, y0 + 2, 11, 15 - up, BROWN_D)
    rect(b, 4, y0 + 8, 11, y0 + 8, BROWN_D)               # strap
    ey = y0 + 4
    px(b, 6, ey, K); px(b, 9, ey, K)                      # eyes and cross brows
    px(b, 5, ey - 1, K); px(b, 10, ey - 1, K)
    if pose == "whistle":
        rect(b, 7, ey + 2, 9, ey + 2, YELLOW)
        px(b, 10, ey + 2, ORANGE)
    else:
        rect(b, 7, ey + 2, 8, ey + 2, K)
    outline(b)
    if pose == "dead":
        b = b.rotate(-90 if f else -40, resample=Image.NEAREST, center=(8, 17))
    im.alpha_composite(b)
    if pose == "whistle":                                 # sound lines
        for (x, y) in ([(13, ey + 1), (14, ey)] if f == 0 else [(13, ey + 2), (14, ey + 1), (15, ey)]):
            px(im, x, y, WHITE)
    if pose == "dead" and f:
        for (x, y) in [(2, 16), (13, 17)]:
            px(im, x, y, GREY); px(im, x + 1, y, GREY_L)
    return im


def caddie():
    spec = [("Idle", "idle", 2), ("Whistle", "whistle", 2), ("Run", "run", 2), ("Hop", "hop", 1), ("Death", "dead", 2)]
    names, frames = [], []
    for name, pose, count in spec:
        for f in range(count):
            names.append(f"Caddie_{name}{f}")
            frames.append(caddie_frame(pose, f))
    return names, frames


# The Umbrella Caddie: the caddie under a red and white golf umbrella, 20x28, pivot between its feet.
UMBRELLA_W, UMBRELLA_H = 20, 28
UMBRELLA_PIVOT = (10 / UMBRELLA_W, 1.5 / UMBRELLA_H)
UMBRELLA_NAMES = ["Idle0", "Idle1", "Walk0", "Walk1", "Open0", "Open1", "Open2", "Death0", "Death1"]


def umbrella_canopy(im, cx, top, half_width, depth):
    """A dome of alternating red and white panels from x = cx - half_width to cx + half_width."""
    c = canvas(im.width, im.height)
    for x in range(cx - half_width, cx + half_width + 1):
        t = (x - cx) / max(1, half_width)
        y0 = top + round(depth * (1 - math.sqrt(max(0.0, 1 - t * t))) * 0.9)
        y1 = top + depth
        panel = int((x - cx + half_width) // max(1, (2 * half_width + 1) / 4)) % 2
        colour = RED if panel == 0 else WHITE
        rect(c, x, y0, x, y1, colour)
        px(c, x, y1, RED_D if panel == 0 else GREY_L)           # scalloped rim in shadow
    if half_width >= 4:
        for x in range(cx - half_width + 2, cx + half_width - 1, 4):   # hem points between panels
            px(c, x, top + depth + 1, RED_D)
    px(c, cx, top - 1, GREY_DD)                                  # finial
    outline(c)
    im.alpha_composite(c)


def umbrella_caddie_frame(pose, f=0):
    im = canvas(UMBRELLA_W, UMBRELLA_H)
    body_pose = {"Idle": "idle", "Walk": "run", "Open": "idle", "Death": "dead"}[pose]
    body = caddie_frame(body_pose, f if pose != "Open" else 0)
    if pose == "Death":
        # The umbrella blows away: just the toppled caddie, and the folded umbrella beside it.
        im.alpha_composite(body, (2, 8))
        u = canvas(UMBRELLA_W, UMBRELLA_H)
        line(u, 3 + 2 * f, 25, 15 + 2 * f, 21 - 3 * f, GREY_DD)
        ellipse(u, 13 + 2 * f, 22 - 3 * f, 3, 1.4, RED)
        outline(u)
        im.alpha_composite(u)
        return im
    im.alpha_composite(body, (2, 8))
    bob = 1 if (pose == "Idle" and f) else 0
    pole = canvas(UMBRELLA_W, UMBRELLA_H)
    hand_x, hand_y = 15, 18 - bob
    top = 3 - bob
    rect(pole, hand_x, top + 3, hand_x, hand_y, GREY_DD)          # shaft
    px(pole, hand_x - 1, hand_y + 1, BROWN_D); px(pole, hand_x, hand_y + 1, BROWN_D)   # J handle
    outline(pole)
    im.alpha_composite(pole)
    if pose == "Open" and f == 0:                                 # furled
        furl = canvas(UMBRELLA_W, UMBRELLA_H)
        rect(furl, hand_x - 1, top + 1, hand_x + 1, top + 8, RED)
        rect(furl, hand_x, top + 2, hand_x, top + 7, WHITE)
        px(furl, hand_x, top, GREY_DD)
        outline(furl)
        im.alpha_composite(furl)
    else:
        half = 4 if (pose == "Open" and f == 1) else 9
        depth = 6 if half > 4 else 5
        umbrella_canopy(im, hand_x - (0 if half == 4 else 4), top, half, depth)
    return im


def umbrella_caddie():
    names, frames = [], []
    for name in UMBRELLA_NAMES:
        pose, f = name[:-1], int(name[-1])
        names.append("UmbrellaCaddie_" + name)
        frames.append(umbrella_caddie_frame(pose, f))
    return names, frames


# The Angry Goose: a Canada goose seen from the side, facing right, 26x24, pivot at the middle of its body.
GOOSE_W, GOOSE_H = 26, 24
GOOSE_PIVOT = (12 / GOOSE_W, 8 / GOOSE_H)
GOOSE_NAMES = ["Waddle0", "Waddle1", "Honk0", "Honk1", "Charge0", "Charge1", "Flap0", "Flap1", "Death0", "Death1", "Anger"]


def goose_head(b, x, y, beak_open=False):
    """Black head with its white cheek; (x, y) is the head's middle, the beak points right."""
    rect(b, x - 1, y - 1, x + 1, y + 1, NAVY)
    rect(b, x - 1, y + 1, x, y + 1, WHITE)
    px(b, x + 1, y - 1, WHITE)                            # eye
    if beak_open:
        line(b, x + 2, y - 1, x + 4, y - 2, ORANGE)
        line(b, x + 2, y + 1, x + 4, y + 2, ORANGE)
        px(b, x + 2, y, RED)
    else:
        rect(b, x + 2, y, x + 3, y, ORANGE)


def goose_frame(pose, f=0):
    im = canvas(GOOSE_W, GOOSE_H)
    if pose == "Anger":                                   # drawn over the other frames, above its head
        for (x, y) in [(11, 1), (11, 2), (10, 2), (14, 1), (14, 2), (15, 2),
                       (11, 6), (11, 5), (10, 5), (14, 6), (14, 5), (15, 5)]:
            px(im, x, y, PINK)
        return outline(im)
    if pose == "Death":                                   # feathers left behind
        spots = [(8, 13), (13, 10), (17, 15), (11, 17)] if f == 0 else [(5, 11), (13, 6), (21, 13), (10, 19)]
        for i, (x, y) in enumerate(spots):
            line(im, x, y, x + 2, y - 1, [WHITE, BROWN, TAN, WHITE][i])
        return outline(im)
    ellipse(im, 11.5, 21.5, 7, 1.6, shadow())
    b = canvas(GOOSE_W, GOOSE_H)
    low = pose == "Charge"
    lift = 2 if pose in ("Charge", "Flap") else 0
    y = 15 - lift
    if lift:
        line(b, 7, y + 4, 5, y + 5, ORANGE)               # feet tucked back
    else:
        a, c = (1, 0) if (pose == "Waddle" and f) else (0, 1 if pose == "Waddle" else 0)
        for (x, up) in [(9, a), (14, c)]:
            rect(b, x, 19, x, 21 - up, ORANGE)
            px(b, x + 1, 21 - up, ORANGE)
    ellipse(b, 11, y, 7, 4, BROWN)                        # body, pale breast and white rump
    ellipse(b, 15, y + 1, 3, 2.6, TAN)
    rect(b, 3, y - 1, 5, y + 1, WHITE)
    rect(b, 2, y - 2, 3, y - 1, NAVY)                     # tail
    if low:                                               # neck stretched out along the charge
        rect(b, 16, y - 2, 19, y - 1, NAVY)
        goose_head(b, 20, y - 2, beak_open=True)
    else:
        tilt = 1 if pose == "Honk" else 0
        top = 5 if pose == "Honk" else 7
        rect(b, 16, top + 1, 17, y - 1, NAVY)
        goose_head(b, 17 + tilt, top - (f if pose == "Honk" else 0), beak_open=pose == "Honk")
    if pose == "Waddle":                                  # folded wing
        ellipse(b, 9, y - 1, 4.5, 2, BROWN_D)
    elif (pose == "Honk") or f == 0:                      # wings raised
        for i in range(5):
            line(b, 6 + i, y - 1, 3 + i, y - 9 + i, BROWN_D if i % 2 else BROWN)
    else:                                                 # wings down
        for i in range(5):
            line(b, 6 + i, y, 5 + i, y + 5 - i // 2, BROWN_D if i % 2 else BROWN)
    outline(b)
    im.alpha_composite(b)
    if pose == "Honk" and f:                              # HONK
        for (x, yy) in [(24, 1), (25, 4), (24, 7)]:
            px(im, x, yy, WHITE)
    return im


def goose():
    return [goose_frame(n.rstrip("01"), int(n[-1]) if n[-1].isdigit() else 0) for n in GOOSE_NAMES]


# The Marshal: a course marshal in a white cap and hi-vis vest, whistle in hand, 28x22 (room to topple), pivot between his feet.
MARSHAL_W, MARSHAL_H = 28, 22
MARSHAL_PIVOT = (14 / MARSHAL_W, 1.5 / MARSHAL_H)
MARSHAL_NAMES = ["Idle0", "Idle1", "Walk0", "Walk1", "Whistle0", "Whistle1", "Death0", "Death1"]


def marshal_frame(pose, f=0):
    im = canvas(16, MARSHAL_H)
    ellipse(im, 7.5, 20.5, 4.5, 1.2, shadow())
    b = canvas(16, MARSHAL_H)
    if pose == "Walk":
        legs = [(6, 16, 5, 20), (9, 16, 10, 19)] if f == 0 else [(6, 16, 6, 19), (9, 16, 10, 20)]
        for (x0, y0, x1, y1) in legs:
            line(b, x0, y0, x1, y1, NAVY)
    else:
        rect(b, 6, 16, 6, 20, NAVY); rect(b, 9, 16, 9, 20, NAVY)
    up = 1 if (pose == "Idle" and f) else 0
    y = 9 - up
    rect(b, 4, y, 11, 16 - up, ORANGE)                    # hi-vis vest and its bands
    rect(b, 5, y, 5, 16 - up, YELLOW); rect(b, 10, y, 10, 16 - up, YELLOW)
    rect(b, 4, y + 4, 11, y + 4, YELLOW)
    rect(b, 5, y - 5, 10, y - 1, SKIN)                    # head
    rect(b, 5, y - 7, 10, y - 5, WHITE)                   # cap, its band and peak
    rect(b, 5, y - 5, 12, y - 5, RED)
    px(b, 7, y - 3, K); px(b, 10, y - 3, K)               # eyes
    rect(b, 3, y + 1, 3, y + 5, SKIN)                     # far arm
    if pose == "Whistle":                                 # hand up, whistle in his mouth
        line(b, 12, y + 2, 12, y - 1, SKIN)
        rect(b, 10, y - 2, 12, y - 2, GREY_L)
    else:                                                 # looking at the stopwatch
        rect(b, 7, y - 1, 9, y - 1, BROWN)                # moustache
        rect(b, 12, y + 1, 12, y + 3, SKIN)
        rect(b, 12, y + 3, 13, y + 4, WHITE)
    outline(b)
    wide = canvas(MARSHAL_W, MARSHAL_H)
    if pose == "Death":
        wide.alpha_composite(b, (6, 0))
        wide = wide.rotate(-90 if f else -40, resample=Image.NEAREST, center=(14, 11))
        return ImageChops.offset(wide, 0, 3) if f else wide
    im.alpha_composite(b)
    if pose == "Whistle":
        for (x, yy) in ([(14, y - 3)] if f == 0 else [(14, y - 4), (15, y - 2), (14, y)]):
            px(im, x, yy, WHITE)
    wide.alpha_composite(im, (6, 0))
    return wide


def marshal_ring(steps=24):
    """The slow-play timer: fills clockwise from the top, yellow, then red for the last quarter."""
    frames = []
    for i in range(steps):
        im = canvas(40, 40)
        for y in range(40):
            for x in range(40):
                d = math.hypot(x - 19.5, y - 19.5)
                turn = (math.atan2(x - 19.5, 19.5 - y) / (2 * math.pi)) % 1.0
                if 16.5 <= d <= 18.5:
                    filled = turn < i / steps
                    px(im, x, y, (RED if i >= steps * 0.75 else YELLOW) if filled else shadow(110))
        frames.append(im)
    return frames


# The Rake Knight: a groundskeeper in dungarees with a bucket for a helmet, 28x22 (room to topple), pivot at the middle of his body.
KNIGHT_W, KNIGHT_H = 28, 22
KNIGHT_PIVOT = (14 / KNIGHT_W, 9 / KNIGHT_H)
KNIGHT_NAMES = ["Idle0", "Idle1", "Walk0", "Walk1", "Death0", "Death1"]


def knight_frame(pose, f=0):
    im = canvas(16, KNIGHT_H)
    ellipse(im, 7.5, 20.5, 5, 1.2, shadow())
    b = canvas(16, KNIGHT_H)
    if pose == "Walk":
        legs = [(5, 17, 4, 20), (10, 17, 11, 19)] if f == 0 else [(5, 17, 5, 19), (10, 17, 11, 20)]
    else:
        legs = [(5, 17, 5, 20), (10, 17, 10, 20)]
    for (x0, y0, x1, y1) in legs:
        line(b, x0, y0, x1, y1, BROWN_D); line(b, x0 + 1, y0, x1 + 1, y1, BROWN_D)
    y = 9 - (1 if (pose == "Idle" and f) else 0)
    rect(b, 3, y, 12, y + 7, OLIVE)                       # shirt, then dungarees over it
    rect(b, 5, y + 1, 10, y + 8, BLUE_D)
    rect(b, 5, y, 5, y + 2, INDIGO); rect(b, 10, y, 10, y + 2, INDIGO)
    rect(b, 6, y + 4, 9, y + 5, INDIGO)                   # pocket
    rect(b, 4, y - 3, 11, y - 1, GREY_L)                  # bucket helmet, wide rim at the bottom
    rect(b, 5, y - 7, 10, y - 4, GREY_L)
    rect(b, 4, y - 1, 11, y - 1, GREY)
    rect(b, 5, y - 7, 5, y - 2, WHITE)
    rect(b, 10, y - 7, 10, y - 2, GREY)
    rect(b, 7, y - 4, 11, y - 4, K)                       # eye slit
    px(b, 8, y - 4, YELLOW); px(b, 10, y - 4, YELLOW)
    rect(b, 7, y - 8, 8, y - 8, GREEN)                    # a tuft of grass for a plume
    px(b, 6, y - 9, LIME); px(b, 9, y - 9, LIME)
    outline(b)
    wide = canvas(KNIGHT_W, KNIGHT_H)
    if pose == "Death":
        wide.alpha_composite(b, (6, 0))
        wide = wide.rotate(-90 if f else -40, resample=Image.NEAREST, center=(14, 11))
        return ImageChops.offset(wide, 0, 3) if f else wide
    im.alpha_composite(b)
    wide.alpha_composite(im, (6, 0))
    return wide


def knight_rake():
    """His rake, 18x16, pointing right with the tines outward; pivot in his hands (4, 7.5)."""
    im = canvas(18, 16)
    rect(im, 2, 7, 12, 8, BROWN)
    rect(im, 2, 8, 12, 8, BROWN_D)
    rect(im, 13, 1, 13, 14, GREY)
    for y in range(1, 15, 2):
        rect(im, 14, y, 15, y, GREY_L)
    rect(im, 13, 1, 13, 14, GREY_L)
    return outline(im)


def knight_cone():
    """Where the sweep reaches: the front 120 degrees out to 1.2 tiles, pointing right."""
    im = canvas(48, 48)
    for y in range(48):
        for x in range(48):
            dx, dy = x - 23.5, y - 23.5
            d = math.hypot(dx, dy)
            if d <= 23 and abs(math.degrees(math.atan2(dy, dx))) <= 60:
                im.putpixel((x, y), RED[:3] + ((200,) if d > 21.8 else (90,)))
    return im


# The Magpie: black and white with a blue wing and a long tail, facing right, 26x20.
MAGPIE_W, MAGPIE_H = 26, 20
MAGPIE_NAMES = ["Fly0", "Fly1", "Swoop0", "Swoop1", "Carry0", "Carry1", "Death0", "Death1"]


def magpie_frame(pose, f=0):
    b = canvas(MAGPIE_W, MAGPIE_H)
    if pose == "Death":                                   # feathers left behind
        spots = [(9, 10), (14, 7), (17, 12), (11, 14)] if f == 0 else [(5, 9), (14, 3), (21, 11), (9, 17)]
        for i, (x, y) in enumerate(spots):
            line(b, x, y, x + 2, y - 1, [WHITE, NAVY, BLUE, NAVY][i])
        return outline(b)
    y = 10
    line(b, 1, y, 8, y, TEAL); line(b, 2, y + 1, 8, y + 1, NAVY)   # long tail with a green sheen
    ellipse(b, 12, y, 5, 3, NAVY)
    ellipse(b, 13, y + 1.5, 3.5, 1.6, WHITE)              # white belly
    rect(b, 16, y - 4, 19, y - 1, NAVY)                   # head
    px(b, 18, y - 3, YELLOW)
    rect(b, 20, y - 2, 21, y - 2, GREY_L); px(b, 22, y - 2, GREY)
    if pose == "Swoop":                                   # wings swept back, claws out
        line(b, 13, y - 2, 6, y - 6 - f, BLUE); line(b, 13, y - 1, 5, y - 5 - f, NAVY); line(b, 12, y - 2, 4, y - 6 - f, WHITE)
    elif f == 0:                                          # wings up
        for i in range(5):
            line(b, 9 + i, y - 1, 7 + i, y - 8 + i // 2, [NAVY, BLUE, BLUE, NAVY, WHITE][i])
    else:                                                 # wings down
        for i in range(5):
            line(b, 9 + i, y, 7 + i, y + 6 - i // 2, [NAVY, BLUE, BLUE, NAVY, WHITE][i])
    if pose != "Fly":                                     # legs
        for x in (12, 15):
            rect(b, x, y + 3, x, y + 6, ORANGE); px(b, x + 1, y + 6, ORANGE)
    return outline(b)


def magpie_shadow():
    im = canvas(16, 10)
    ellipse(im, 7.5, 4.5, 7, 4, (255, 255, 255, 255))  # Magpie.cs tints it: dark, red while it swoops
    return im


# The Robo-Mower: a little green robot from above, facing right, blades out in front, 22x16.
ROBO_MOWER_NAMES = ["Drive0", "Drive1", "Death0", "Death1"]


def robo_mower_frame(pose, f=0):
    im = canvas(22, 16)
    if pose == "Death":                                   # the shell bursts into scrap
        spots = [(6, 6), (12, 4), (14, 10), (8, 11)] if f == 0 else [(3, 4), (13, 1), (18, 11), (5, 13)]
        for i, (x, y) in enumerate(spots):
            rect(im, x, y, x + 2, y + 1, [TEAL, GREY_L, GREEN, GREY_DD][i])
        return outline(im)
    for y in (2, 12):                                     # wheels, treads rolling
        rect(im, 3, y, 6, y + 1, GREY_DD); rect(im, 11, y, 13, y + 1, GREY_DD)
        px(im, 4 + f, y, GREY); px(im, 12 + f, y, GREY)
    rect(im, 2, 4, 13, 11, TEAL)                          # shell
    rect(im, 3, 3, 12, 12, TEAL)
    rect(im, 4, 4, 11, 6, GREEN)
    rect(im, 5, 6, 8, 9, GREY_L); px(im, 6, 7, RED if f else PINK)   # stop button
    rect(im, 11, 5, 12, 10, K)                            # visor, two eyes
    px(im, 12, 6, CYAN); px(im, 12, 9, CYAN)
    rect(im, 15, 2, 16, 13, GREY)                         # cutter bar and its teeth
    for y in range(2 + f, 14, 2):
        rect(im, 17, y, 18, y, WHITE)
    rect(im, 14, 6, 14, 9, GREY_D)
    return outline(im)


def mown_grass():
    """A tile of short grass: paler, with diagonal mowing stripes."""
    im = canvas()
    for y in range(16):
        for x in range(16):
            im.putpixel((x, y), (205, 240, 130) + ((150,) if (x + y) // 4 % 2 else (95,)))
    return im


def umbrella_dome():
    """The Umbrella Caddie's shelter: a faint 2-tile (32 px) radius ring with a soft fill (2 shimmer frames)."""
    frames = []
    size, c = 66, 32.5
    for f in range(2):
        im = canvas(size, size)
        for y in range(size):
            for x in range(size):
                d = math.hypot(x - c, y - c)
                ang = math.atan2(y - c, x - c)
                if 30.8 <= d <= 32.4:
                    dash = int((ang + math.pi) / math.tau * 32 + f) % 2 == 0
                    px(im, x, y, (255, 255, 255, 190) if dash else (217, 87, 99, 150))
                elif d < 30.8:
                    px(im, x, y, (217, 87, 99, 26 if d < 27 else 46))
        frames.append(im)
    return frames


def cart_mine():
    """Golf-ball mine: Mine0 resting, Mine1 armed, Mine2 about to blow."""
    frames = []
    for lamp in (RED_D, RED, YELLOW):
        im = canvas(10, 10)
        ellipse(im, 4.5, 8.4, 3.6, 1.0, shadow())
        b = canvas(10, 10)
        disc(b, 4.5, 5.2, 3.2, WHITE)
        for (x, y) in [(3, 5), (6, 6), (4, 7), (6, 4)]:
            px(b, x, y, ICE)
        rect(b, 4, 1, 5, 2, lamp)
        outline(b)
        im.alpha_composite(b)
        if lamp == YELLOW:
            for (x, y) in [(2, 0), (7, 0), (4, -1)]:
                px(im, x, y + 1, WHITE)
        frames.append(im)
    return frames


def dizzy_stars():
    frames = []
    for f in range(4):
        im = canvas(16, 10)
        for k in range(3):
            a = f * math.tau / 12 + k * math.tau / 3
            x, y = 7.5 + math.cos(a) * 6, 5 + math.sin(a) * 2.5
            c = YELLOW if math.sin(a) > -0.3 else MUSTARD
            px(im, round(x), round(y), WHITE if c == YELLOW else c)
            for dx, dy in [(1, 0), (-1, 0), (0, 1), (0, -1)]:
                px(im, round(x) + dx, round(y) + dy, c)
        frames.append(im)
    return frames


def cart_lane():
    """Ram warning: a 1px cross-section, stretched along the lane in game (pivot on its left end)."""
    im = canvas(1, 16)
    for y in range(16):
        edge = min(y, 15 - y)
        a = [235, 175, 120][edge] if edge < 3 else 85
        px(im, 0, y, (RED[0], RED[1], RED[2], a))
    return im


# ---------------------------------------------------------------- Tee Rex (Phase 8c enemy boss)
# A 2x2-tile tee in royal purple with a tiny crown; phase 3 swaps in the tees' own red (TeeRexRage_*).
# 40x40 frames, the 32x32 body drawn at (4, 6) so stretched and toppling frames aren't cut off.
# The pivot is on the body's middle (TREX_PIVOT), so dashes can tilt it round its centre.
TREX_W, TREX_H = 40, 40
TREX_OX, TREX_OY = 4, 6          # the 32x32 body sits here inside the 40x40 frame (tip at y 36)
TREX_R = hexc("8a4bb0")     # royal purple tee; it turns the tees' own red when enraged
TREX_D = hexc("5e2f7e")
TREX_DD = hexc("2e1640")
TREX_P = hexc("c08ad8")
TREX_RAGE = {TREX_R: hexc("ca0000"), TREX_D: hexc("920606"), TREX_DD: hexc("4a0808"), TREX_P: PINK}


def teerex_body(squash=0.0, eyes="normal", rage=False, crown_dx=0, crown_dy=0, crown=True, mouth="grin", bob=0):
    """Upright Tee Rex. squash > 0 flattens (wind-up / landing), < 0 stretches (dash / air)."""
    im = canvas(32, 32)
    # Proportions: cup body rows, then the shaft to the tip at the bottom.
    cup_h = round(11 * (1 - squash * 0.35))
    shaft_h = round(10 * (1 - squash * 0.45))
    widen = 1 + squash * 0.25
    tip = 30
    shaft_top = tip - shaft_h
    cup_bot = shaft_top
    cup_top = cup_bot - cup_h
    top = cup_top + bob
    cx = 15.5
    # shaft: tapering from half-width 3 to 1
    for y in range(shaft_top, tip + 1):
        t = (y - shaft_top) / max(1, tip - shaft_top)
        hw = (3.2 - 2.2 * t)
        for x in range(32):
            if abs(x - cx) <= hw:
                c = TREX_R
                if x - cx > hw - 1.6:
                    c = TREX_D
                if x - cx < -hw + 1.2 and t < 0.7:
                    c = TREX_P
                px(im, x, y + bob, c)
    # cup body: wide at the rim, narrowing to the shaft, rounded bottom
    for y in range(cup_top, cup_bot + 1):
        t = (y - cup_top) / max(1, cup_h)
        hw = (11.5 - 7.2 * t * t) * widen
        for x in range(32):
            if abs(x - cx) <= hw:
                c = TREX_R
                if x - cx > hw - 2.2 or t > 0.82:
                    c = TREX_D
                if x - cx < -hw + 1.6 and t < 0.6:
                    c = TREX_P
                px(im, x, y + bob, c)
    # rim: an ellipse (the cup's opening), dark inside with a light lip
    rx = 11.5 * widen
    ellipse(im, cx, top, rx, 2.6, TREX_P)
    ellipse(im, cx, top + 0.3, rx - 2, 1.5, TREX_DD)
    # face
    ey = top + 5 + round(squash * 1)
    for side in (-1, 1):
        ex = round(cx + side * 4.5)
        if eyes == "dizzy":
            rect(im, ex - 1, ey - 1, ex + 1, ey + 1, WHITE)
            px(im, ex, ey, K)
            px(im, ex + side, ey - 1, K)
        elif eyes == "closed":
            line(im, ex - 1, ey + 1, ex + 1, ey + 1, K)
        else:
            glow = eyes == "glow"
            rect(im, ex - 1, ey - 1, ex + 1, ey + 1, YELLOW if glow else WHITE)
            px(im, ex - side * 0, ey, K if not glow else ORANGE)
            px(im, ex + side * -1 + (1 if side < 0 else 0), ey + 1, K if not glow else ORANGE)
            # angry brow slanting down to the middle
            line(im, ex - 2, ey - 2 - (1 if side < 0 else 0), ex + 2, ey - 2 - (0 if side < 0 else 1), K)
    my = ey + 4
    if mouth == "grin":
        line(im, round(cx) - 4, my, round(cx) + 4, my, K)
        for x in range(round(cx) - 3, round(cx) + 4, 2):
            px(im, x, my + 1, WHITE)
            px(im, x, my - 1, WHITE)
        line(im, round(cx) - 4, my + 2, round(cx) + 4, my + 2, K) if squash < 0.3 else None
    elif mouth == "roar":
        ellipse(im, cx, my + 1, 3.2, 2.0, K)
        rect(im, round(cx) - 2, my - 1, round(cx) + 2, my - 1, WHITE)
        px(im, round(cx), my + 2, PINK)
    elif mouth == "wobble":
        for i, x in enumerate(range(round(cx) - 3, round(cx) + 4)):
            px(im, x, my + (i % 2), K)
    outline(im)
    if crown:
        crown_layer = canvas(32, 32)
        bx, by = round(cx) - 4 + crown_dx, top - 5 + crown_dy
        rect(crown_layer, bx, by + 2, bx + 8, by + 4, YELLOW)
        for k in (0, 4, 8):
            rect(crown_layer, bx + k, by, bx + k, by + 1, YELLOW)
        rect(crown_layer, bx, by + 4, bx + 8, by + 4, MUSTARD)
        px(crown_layer, bx + 2, by + 3, RED)
        px(crown_layer, bx + 6, by + 3, SKY)
        px(crown_layer, bx + 4, by + 3, WHITE)
        outline(crown_layer)
        im.alpha_composite(crown_layer)
    if rage:
        im = recolor(im, TREX_RAGE)
    out = canvas(TREX_W, TREX_H)
    out.alpha_composite(im, (TREX_OX, TREX_OY))
    return out


def teerex_speed_lines(im, f=0):
    out = im.copy()
    for (x, y0) in [(6, 2), (25, 4), (10, 0), (21, 1)]:
        line(out, x, y0 + f, x, y0 + 3 + f, ICE)
    return out


def teerex_steam(im, f):
    out = im.copy()
    for i, (x, y) in enumerate([(5, 6), (26, 5)] if f == 0 else [(4, 4), (27, 3)]):
        disc(out, x, y, 1.4, WHITE if i == f else ICE)
    return out


def teerex_poses(rage=False):
    n = {}
    n["Idle0"] = teerex_body(rage=rage)
    n["Idle1"] = teerex_body(rage=rage, bob=1, crown_dy=0)
    n["Windup0"] = teerex_body(squash=0.45, eyes="glow", rage=rage, mouth="roar")
    n["Windup1"] = shift(teerex_body(squash=0.45, eyes="glow", rage=rage, mouth="roar"), 1, 0)
    n["Dash0"] = teerex_speed_lines(teerex_body(squash=-0.35, eyes="glow", rage=rage), 0)
    n["Dash1"] = teerex_speed_lines(teerex_body(squash=-0.35, eyes="glow", rage=rage), 1)
    n["Dizzy0"] = teerex_body(eyes="dizzy", rage=rage, mouth="wobble", crown_dx=-1, crown_dy=1)
    n["Dizzy1"] = shift(teerex_body(eyes="dizzy", rage=rage, mouth="wobble", crown_dx=1, crown_dy=1), 1, 0)
    n["Crouch0"] = teerex_body(squash=0.6, eyes="glow", rage=rage, mouth="roar")
    n["Air0"] = teerex_body(squash=-0.3, eyes="glow", rage=rage, mouth="roar", crown_dy=-2)
    n["Land0"] = teerex_body(squash=0.7, eyes="closed", rage=rage, mouth="grin")
    if rage:
        for k in ("Idle0", "Idle1", "Dizzy0", "Dizzy1"):
            n[k] = teerex_steam(n[k], int(k[-1]))
    return n


def teerex_topple(angle, crown=False):
    """Falling over to the right, pivoting on its tip (40x40, so nothing is cut off)."""
    base = teerex_body(eyes="dizzy", mouth="wobble", crown=crown)
    big = base.resize((TREX_W * 4, TREX_H * 4), Image.NEAREST)
    big = big.rotate(-angle, resample=Image.NEAREST, center=(20 * 4, 30 * 4), translate=(0, 0))
    return big.resize((TREX_W, TREX_H), Image.NEAREST)


def teerex_death():
    out = []
    out.append(teerex_body(eyes="dizzy", mouth="wobble", crown_dy=-4))
    out.append(teerex_topple(35))
    out.append(teerex_topple(70))
    corpse = teerex_topple(90)
    out.append(corpse)
    return out


def teerex_crown():
    im = canvas(12, 8)
    rect(im, 1, 3, 9, 5, YELLOW)
    for k in (1, 5, 9):
        rect(im, k, 1, k, 2, YELLOW)
    rect(im, 1, 5, 9, 5, MUSTARD)
    px(im, 3, 4, RED)
    px(im, 7, 4, SKY)
    px(im, 5, 4, WHITE)
    outline(im)
    return im


def teerex_landing():
    """Where it will land: a dark ellipse with a pulsing red rim, 2 frames, 40x20."""
    out = []
    for f in range(2):
        im = canvas(40, 20)
        ellipse(im, 19.5, 9.5, 18, 8, (RED[0], RED[1], RED[2], 235 if f else 190))
        ellipse(im, 19.5, 9.5, 16.5, 6.8, shadow(150))
        ellipse(im, 19.5, 9.5, 9, 3.6, shadow(70))
        out.append(im)
    return out


def shockwave():
    """Expanding ring, 6 frames at 96x96 (3 tiles radius at 16 px/tile)."""
    out = []
    n = 6
    for f in range(n):
        im = canvas(96, 96)
        r = 6 + (47 - 6) * (f + 1) / n
        thick = 3.2 - f * 0.3
        for y in range(96):
            for x in range(96):
                d = math.hypot(x - 47.5, (y - 47.5))
                if abs(d - r) <= thick:
                    edge = abs(d - r) / thick
                    c = WHITE if edge < 0.35 else (TAN if edge < 0.7 else BROWN)
                    a = 255 if f < n - 2 else (180 if f == n - 2 else 110)
                    px(im, x, y, (c[0], c[1], c[2], a))
        # rubble specks along the ring
        rr = rng("shock%d" % f)
        for _ in range(10):
            a = rr.random() * math.tau
            px(im, round(47.5 + math.cos(a) * (r - 4)), round(47.5 + math.sin(a) * (r - 4)), BROWN_D)
        out.append(im)
    return out


def divots():
    out = []
    for v in range(2):
        im = canvas(16, 16)
        rr = rng("divot%d" % v)
        ellipse(im, 7.5, 8.5, 6.2, 4.4, BROWN_D)
        ellipse(im, 7.5, 8.0, 5.0, 3.2, BROWN)
        for _ in range(7):
            px(im, rr.randint(4, 11), rr.randint(6, 10), TAN if rr.random() < 0.5 else BROWN_D)
        for (x, y) in [(2, 4), (13, 5), (3, 13), (12, 12)][v:v + 3]:
            px(im, x, y, GRASS_D)
            px(im, x, y - 1, GREEN)
        out.append(im)
    return out

TREX_POSES = ["Idle0", "Idle1", "Windup0", "Windup1", "Dash0", "Dash1", "Dizzy0", "Dizzy1", "Crouch0", "Air0", "Land0"]
TREX_PIVOT = (0.5, (TREX_H - 22) / TREX_H)


def tee_rex():
    """TeeRex_<pose>, TeeRexRage_<pose>, TeeRex_Death0..2 and TeeRex_Corpse0."""
    names, out = [], []
    for prefix, rage in (("TeeRex_", False), ("TeeRexRage_", True)):
        poses = teerex_poses(rage)
        for pose in TREX_POSES:
            names.append(prefix + pose)
            out.append(poses[pose])
    death = teerex_death()
    for i, im in enumerate(death[:3]):
        names.append(f"TeeRex_Death{i}")
        out.append(im)
    names.append("TeeRex_Corpse0")
    out.append(death[3])
    return names, out


# ---------------------------------------------------------------- Gopher Queen (Phase 8c enemy boss)
# A 2x2-tile gopher in a red, ermine-trimmed cape with a gold tiara. 40x40 frames, the pivot on the
# middle of her burrow (QUEEN_HOLE), which every frame draws so she lines up with the burrow prop.
QUEEN_W = 40
QUEEN_HOLE = (19.5, 33.5)
QUEEN_PIVOT = (0.5, (QUEEN_W - QUEEN_HOLE[1]) / QUEEN_W)
QUEEN_GEM = hexc("d77bba")


def queen_hole(im):
    cx, cy = QUEEN_HOLE
    ellipse(im, cx, cy, 12.5, 5.0, BROWN_D)
    ellipse(im, cx, cy + 0.3, 11.2, 3.9, K)
    for x in range(9, 32, 4):
        px(im, x, round(cy - 5.2), BROWN)
        px(im, x + 1, round(cy + 4.8), BROWN)


def queen_tiara(im, cx, top, tilt=0):
    """A low gold band with a tall middle point and a pink gem (Tee Rex wears a crown)."""
    layer = canvas(im.width, im.height)
    x0, x1 = round(cx) - 6, round(cx) + 5
    rect(layer, x0, top + 4, x1, top + 5, YELLOW)
    line(layer, x0, top + 5 + tilt, x1, top + 5 - tilt, MUSTARD)
    for x, h in ((x0, 1), (round(cx) - 3, 2), (round(cx) + 2, 2), (x1, 1)):
        rect(layer, x, top + 4 - h, x, top + 3, YELLOW)
    rect(layer, round(cx) - 1, top, round(cx), top + 3, YELLOW)
    rect(layer, round(cx) - 1, top + 2, round(cx), top + 3, QUEEN_GEM)
    px(layer, round(cx) - 1, top + 2, WHITE)
    outline(layer)
    im.alpha_composite(layer)


def queen_body(eyes="normal", mouth="teeth", tiara=True, rage=False, lean=0, cheeks=False, paws="hold",
               tiara_dy=0):
    """Her upper body, standing in the burrow (40x40, nothing cut yet)."""
    im = canvas(QUEEN_W, QUEEN_W)
    cx = 19.5 + lean
    # cape behind the body, ermine collar over the shoulders
    for y in range(21, 36):
        t = (y - 21) / 14
        hw = 9.5 + 3.5 * t
        for x in range(QUEEN_W):
            if abs(x - cx) <= hw:
                px(im, x, y, RED_D if x - cx > hw - 3 else RED)
    ellipse(im, cx, 26, 9.2, 11, BROWN)                        # body
    for y in range(16, 36):
        for x in range(QUEEN_W):
            if get(im, x, y) == BROWN and x - cx > 5.5:
                px(im, x, y, BROWN_D)
    ellipse(im, cx, 28.5, 5.2, 5.5, TAN)                        # belly
    ellipse(im, cx, 14.5, 8.6, 7.4, BROWN)                      # head
    for y in range(8, 22):
        for x in range(QUEEN_W):
            if get(im, x, y) == BROWN and x - cx > 6.2:
                px(im, x, y, BROWN_D)
    for side in (-1, 1):                                        # ears
        disc(im, cx + side * 7.2, 9.2, 2.3, BROWN_D)
        px(im, round(cx + side * 7.2), 9, PINK)
    for x in range(round(cx) - 9, round(cx) + 10):              # ermine collar
        for y in (21, 22, 23):
            if abs(x - cx) <= 10.5 - (y - 21) * 0.2:
                px(im, x, y, WHITE)
        if (x + 1) % 4 == 0:
            px(im, x, 22, K)
    # muzzle, nose, teeth and mouth
    ellipse(im, cx, 17.3, 4.4 + (1.2 if cheeks else 0), 2.8 + (0.6 if cheeks else 0), TAN)
    if cheeks:
        for side in (-1, 1):
            disc(im, cx + side * 4.6, 17.6, 1.9, TAN)
            px(im, round(cx + side * 4.6), 17, PINK)
    else:
        for side in (-1, 1):
            px(im, round(cx + side * 5.5), 16, PINK)
    ellipse(im, cx, 15.6, 1.6, 1.0, PINK)
    mx = round(cx)
    if mouth == "teeth":
        line(im, mx - 2, 18, mx + 1, 18, K)
        rect(im, mx - 2, 19, mx + 1, 20, WHITE)
        line(im, mx - 0.5, 19, mx - 0.5, 20, K)
    elif mouth == "open":                                       # spitting
        ellipse(im, cx, 19.3, 2.2, 1.7, K)
        rect(im, mx - 1, 18, mx, 18, WHITE)
    elif mouth == "bite":
        ellipse(im, cx, 19.8, 3.4, 2.6, K)
        rect(im, mx - 2, 17, mx + 1, 18, WHITE)
        line(im, mx - 0.5, 17, mx - 0.5, 18, K)
        ellipse(im, cx, 21, 1.6, 0.9, PINK)
    elif mouth == "puff":
        line(im, mx - 1, 19, mx, 19, K)
    elif mouth == "wobble":
        for i, x in enumerate(range(mx - 3, mx + 3)):
            px(im, x, 19 + (i % 2), K)
    # eyes
    for side in (-1, 1):
        ex = round(cx + side * 3.6) - (1 if side < 0 else 0)
        ey = 12
        if eyes == "shut":
            line(im, ex - 1, ey + (1 if side < 0 else 0), ex + 1, ey + (0 if side < 0 else 1), K)
            line(im, ex - 1, ey + 2 - (1 if side < 0 else 0), ex + 1, ey + 2 - (0 if side < 0 else 1), K)
        elif eyes == "dizzy":
            rect(im, ex - 1, ey - 1, ex + 1, ey + 1, WHITE)
            px(im, ex, ey, K)
            px(im, ex + side, ey - 1, K)
            px(im, ex - side, ey + 1, K)
        else:
            rect(im, ex - 1, ey - 1, ex + 1, ey + 1, WHITE)
            look = 1 if eyes == "right" else (-1 if eyes == "left" else 0)
            pupil = ORANGE if rage else K
            rect(im, ex + look, ey, ex + look, ey + 1, pupil)
            if eyes == "angry" or rage:
                line(im, ex - 2, ey - 2 - (0 if side < 0 else 1), ex + 2, ey - 2 - (1 if side < 0 else 0), K)
    # paws
    if paws == "hold":
        for side in (-1, 1):
            ellipse(im, cx + side * 3.6, 26.5, 1.9, 1.4, SKIN)
    elif paws == "up":
        for side in (-1, 1):
            ellipse(im, cx + side * 9.8, 18.5, 1.6, 2.0, SKIN)
    outline(im)
    if tiara:
        queen_tiara(im, cx, 1 + tiara_dy)
    return im


def queen_in_hole(body, sink=0):
    """The hole, then the body sunk `sink` px into it (nothing below the hole's middle shows)."""
    im = canvas(QUEEN_W, QUEEN_W)
    queen_hole(im)
    cut = canvas(QUEEN_W, QUEEN_W)
    cut.paste(body, (0, sink), body)
    limit = round(QUEEN_HOLE[1])
    for y in range(limit, QUEEN_W):
        for x in range(QUEEN_W):
            cut.putpixel((x, y), CLEAR)
    im.alpha_composite(cut)
    return im


def queen_mound(f=0):
    """Underground: a dirt mound with the tip of her tiara poking out."""
    im = canvas(QUEEN_W, QUEEN_W)
    cx, cy = QUEEN_HOLE
    ellipse(im, cx, cy - 1, 9.5, 5.2, BROWN_D)
    ellipse(im, cx, cy - 1.8, 7.8, 3.9, BROWN)
    for (x, y) in [(15, 31), (22, 30), (19, 29), (25, 32), (13, 33)]:
        px(im, x + (f if x % 2 else -f), y, TAN)
    outline(im)
    gem = canvas(QUEEN_W, QUEEN_W)
    rect(gem, 19, 23 + f, 20, 26, YELLOW)
    rect(gem, 19, 25 + f, 20, 26, QUEEN_GEM)
    px(gem, 19, 25 + f, WHITE)
    outline(gem)
    im.alpha_composite(gem)
    for (x, y) in ([(9, 24), (30, 22), (14, 19)] if f == 0 else [(29, 25), (10, 21), (25, 18)]):
        px(im, x, y, BROWN)
    return im


QUEEN_POSES = ["Up0", "Up1", "Spit0", "Spit1", "Bite", "Hurt", "Roar"]


def queen_poses(rage=False):
    eyes = "angry" if rage else "normal"
    n = {}
    n["Up0"] = queen_in_hole(queen_body(eyes=eyes, rage=rage))
    n["Up1"] = queen_in_hole(queen_body(eyes="right" if not rage else "angry", rage=rage), 1)
    n["Spit0"] = queen_in_hole(queen_body(eyes=eyes, rage=rage, mouth="puff", cheeks=True), 1)
    n["Spit1"] = queen_in_hole(queen_body(eyes=eyes, rage=rage, mouth="open"))
    n["Bite"] = queen_in_hole(queen_body(eyes="angry", rage=rage, mouth="bite", paws="up"), 0)
    n["Hurt"] = queen_in_hole(queen_body(eyes="shut", rage=rage, mouth="wobble", tiara_dy=1), 3)
    n["Roar"] = queen_in_hole(queen_body(eyes="angry", rage=True, mouth="bite", paws="up"))
    return n


def gopher_queen():
    """GopherQueen_<pose>, GopherQueenRage_<pose>, Mound0-1, Rise0-1, Dive, Dizzy0-1, Death0-2, Burrow."""
    names, out = [], []
    for prefix, rage in (("GopherQueen_", False), ("GopherQueenRage_", True)):
        poses = queen_poses(rage)
        for pose in QUEEN_POSES:
            names.append(prefix + pose)
            out.append(poses[pose])
    base = queen_body()
    extra = [
        ("Mound0", queen_mound(0)), ("Mound1", queen_mound(1)),
        ("Rise0", queen_in_hole(base, 17)), ("Rise1", queen_in_hole(base, 8)),
        ("Dive", queen_in_hole(queen_body(eyes="shut", mouth="puff"), 10)),
        ("Dizzy0", queen_in_hole(queen_body(eyes="dizzy", mouth="wobble", paws="none", tiara_dy=1), 1)),
        ("Dizzy1", shift(queen_in_hole(queen_body(eyes="dizzy", mouth="wobble", paws="none", tiara_dy=1, lean=1), 1),
                         0, 0)),
        ("Death0", queen_in_hole(queen_body(eyes="dizzy", mouth="wobble", paws="none", tiara=False), 6)),
        ("Death1", queen_in_hole(queen_body(eyes="dizzy", mouth="wobble", paws="none", tiara=False), 13)),
        ("Death2", queen_in_hole(queen_body(eyes="shut", mouth="wobble", paws="none", tiara=False), 20)),
    ]
    burrow = canvas(QUEEN_W, QUEEN_W)
    queen_hole(burrow)
    extra.append(("Burrow", burrow))
    for name, im in extra:
        names.append("GopherQueen_" + name)
        out.append(im)
    return names, out


def queen_tiara_prop():
    im = canvas(14, 9)
    queen_tiara(im, 7, 1)
    return im


def big_mound():
    """The mound that chases the ball (phase 2+) and erupts under it: 2 frames at 32x24."""
    out = []
    for f in range(2):
        im = canvas(32, 24)
        ellipse(im, 15.5, 15 - f, 11.5, 6.5 + f * 0.5, BROWN_D)
        ellipse(im, 15.5, 14 - f, 9.5, 4.8 + f * 0.5, BROWN)
        line(im, 12, 12 - f, 14, 14 - f, BROWN_D)
        line(im, 14, 14 - f, 13, 16 - f, BROWN_D)
        line(im, 19, 11 - f, 20, 14 - f, BROWN_D)
        for (x, y) in [(10, 13), (21, 12), (16, 10), (24, 15)]:
            px(im, x, y - f, TAN)
        outline(im)
        for (x, y) in ([(4, 9), (27, 7), (9, 4)] if f == 0 else [(26, 10), (5, 6), (21, 3)]):
            px(im, x, y, BROWN)
        out.append(im)
    return out


def dirt_burst():
    """The mound erupting: a fountain of dirt and clods, 5 frames at 40x40."""
    out = []
    rr = rng("dirtburst")
    clods = [(rr.uniform(-1, 1), rr.uniform(0.4, 1.0), rr.choice([BROWN, BROWN_D, TAN])) for _ in range(14)]
    for f in range(5):
        im = canvas(40, 40)
        t = (f + 1) / 5
        if f < 3:
            ellipse(im, 19.5, 26, 8 + f * 2, 4 + f, BROWN_D)
            ellipse(im, 19.5, 25, 6 + f * 2, 3 + f, BROWN)
        for dx, up, c in clods:
            x = 19.5 + dx * 16 * math.sqrt(t)
            y = 26 - up * 26 * math.sin(min(1.0, t * 1.4) * math.pi * 0.9)
            r = 1.6 if f < 3 else 1.0
            disc(im, x, y, r, c)
        if f >= 3:
            for y in range(40):
                for x in range(40):
                    c = im.getpixel((x, y))
                    if c[3]:
                        im.putpixel((x, y), (c[0], c[1], c[2], 200 if f == 3 else 120))
        else:
            outline(im)
        out.append(im)
    return out


def dirt_trail():
    """What her tunnelling leaves behind: clumps that settle and fade, 4 frames at 16x16."""
    out = []
    rr = rng("dirttrail")
    clumps = [(rr.uniform(4, 11), rr.uniform(5, 11), rr.uniform(1.0, 1.8)) for _ in range(4)]
    for f in range(4):
        im = canvas(16, 16)
        a = [255, 230, 170, 100][f]
        for (x, y, r) in clumps:
            disc(im, x, y + f * 0.3, r * (1 - f * 0.12), (BROWN[0], BROWN[1], BROWN[2], a))
            px(im, round(x), round(y - r * 0.5), (TAN[0], TAN[1], TAN[2], a))
        out.append(im)
    return out


def dirt_clod():
    """Her spit: a lump of earth (drawn at the ball's 0.6 art scale), 2 frames at 12x12."""
    out = []
    for f in range(2):
        im = canvas(12, 12)
        ellipse(im, 5.5, 5.5, 4.2, 3.6, BROWN)
        ellipse(im, 6.5, 6.5, 2.8, 2.2, BROWN_D)
        px(im, 4 + f, 3, TAN)
        px(im, 3, 4 + f, TAN)
        px(im, 7 - f, 8, K)
        outline(im)
        out.append(im if f == 0 else im.transpose(Image.ROTATE_90))
    return out


def crumble():
    """The cave-in: Crumble0 cracks (over the turf), Crumble1 the rubble it leaves (a full tile)."""
    cracks = canvas(16, 16)
    for (x0, y0, x1, y1) in [(1, 3, 7, 8), (7, 8, 6, 14), (7, 8, 14, 6), (10, 1, 12, 7)]:
        line(cracks, x0, y0, x1, y1, BROWN_D)
    for (x, y) in [(7, 8), (6, 9), (8, 7)]:
        px(cracks, x, y, K)
    rubble = canvas(16, 16)
    rect(rubble, 0, 0, 15, 15, BROWN)
    rr = rng("rubble")
    for _ in range(26):
        px(rubble, rr.randint(0, 15), rr.randint(0, 15), BROWN_D)
    for _ in range(6):
        x, y = rr.randint(1, 13), rr.randint(1, 13)
        rect(rubble, x, y, x + 1, y + 1, GREY)
        px(rubble, x, y, GREY_L)
        px(rubble, x + 1, y + 1, GREY_DD)
    for _ in range(5):
        px(rubble, rr.randint(0, 15), rr.randint(0, 15), TAN)
    return [cracks, rubble]


# ---------------------------------------------------------------- The Windsock (Phase 8c enemy boss)
# A giant windsock in the middle of the arena: a pole on a round concrete base (the body, which the
# ball hits) and an orange and white striped sock that swivels round the pole's collar. The sock is
# drawn flying right with its pivot on the hoop (SOCK_PIVOT); the game rotates it to the wind and
# mirrors it when it points left, so the face never hangs upside down.
POLE_W, POLE_H = 24, 36
POLE_FOOT = (11.5, 31.5)          # the middle of the base: the boss's position
POLE_COLLAR_Y = 7                 # the sock's hoop is fixed here (pixels from the top)
POLE_PIVOT = (POLE_FOOT[0] / POLE_W + 0.5 / POLE_W, (POLE_H - POLE_FOOT[1]) / POLE_H)
SOCK_W, SOCK_H = 48, 24
SOCK_HOOP = (3, 11.5)
SOCK_PIVOT = (SOCK_HOOP[0] / SOCK_W, (SOCK_H - SOCK_HOOP[1]) / SOCK_H)
SOCK_O = ORANGE
SOCK_OD = hexc("a64f1c")
SOCK_W1 = WHITE
SOCK_W1D = GREY_L
SOCK_RAGE = {SOCK_O: RED, SOCK_OD: RED_D}


def windsock_pole(bare=False):
    """The pole on its base. bare: the sock has torn off and only a rag hangs from the collar."""
    im = canvas(POLE_W, POLE_H)
    fx, fy = POLE_FOOT
    ellipse(im, fx, fy + 1.5, 10.5, 3.4, shadow(90))
    ellipse(im, fx, fy, 9.5, 3.6, GREY_D)                  # concrete base
    ellipse(im, fx, fy - 1, 9.5, 3.4, GREY)
    ellipse(im, fx, fy - 1.6, 7.6, 2.4, GREY_L)
    for x, y in [(5, 30), (16, 29), (9, 32), (18, 31)]:
        px(im, x, y, GREY_DD)
    px_x = round(fx)
    for y in range(POLE_COLLAR_Y - 2, round(fy - 1)):      # the pole
        px(im, px_x - 1, y, WHITE)
        px(im, px_x, y, GREY_L)
        if (y // 4) % 2 == 0 and y > POLE_COLLAR_Y + 2:
            px(im, px_x - 1, y, ICE)
    rect(im, px_x - 2, POLE_COLLAR_Y - 1, px_x + 1, POLE_COLLAR_Y + 1, YELLOW)   # swivel collar
    rect(im, px_x - 2, POLE_COLLAR_Y + 1, px_x + 1, POLE_COLLAR_Y + 1, MUSTARD)
    rect(im, px_x - 1, POLE_COLLAR_Y - 4, px_x, POLE_COLLAR_Y - 2, RED)          # warning light
    px(im, px_x - 1, POLE_COLLAR_Y - 4, PINK)
    if bare:
        for i, (x, y) in enumerate([(px_x + 2, POLE_COLLAR_Y), (px_x + 3, POLE_COLLAR_Y + 1),
                                    (px_x + 3, POLE_COLLAR_Y + 2), (px_x + 4, POLE_COLLAR_Y + 3),
                                    (px_x + 2, POLE_COLLAR_Y + 1), (px_x + 2, POLE_COLLAR_Y + 2)]):
            px(im, x, y, SOCK_O if i % 3 else SOCK_W1)
    outline(im)
    return im


def windsock_sock(length=42, mouth=8.0, tail=2.6, amp=1.0, phase=0.0, bulge=0.0, sag=0.0,
                  eyes="angry", rage=False, shake=0):
    """The sock flying right from its hoop. amp/phase: a ripple running down it; bulge: puffed up
    (breathing in); sag: hanging limp (winded)."""
    im = canvas(SOCK_W, SOCK_H)
    hx, hy = SOCK_HOOP
    hx += shake
    body = canvas(SOCK_W, SOCK_H)
    centre = []
    for i in range(length):
        t = i / max(1, length - 1)
        off = math.sin(phase + i * 0.32) * amp * t * 1.6 + sag * t * t
        half = mouth + (tail - mouth) * t + math.sin(t * math.pi) * bulge
        if sag:
            half *= 1 - 0.35 * t
        cy = hy + off
        centre.append(cy)
        x = hx + 1 + i
        band = (i // 8) % 2 == 0
        light, dark = (SOCK_O, SOCK_OD) if band else (SOCK_W1, SOCK_W1D)
        for y in range(math.floor(cy - half), math.ceil(cy + half) + 1):
            if abs(y - cy) <= half:
                px(body, x, y, dark if y > cy + half - 2.2 else light)
    # the hoop: a ring seen almost side-on, dark inside (the mouth it breathes through)
    ellipse(body, hx + 0.5, hy, 1.8 + bulge * 0.15, mouth + 0.6 + bulge * 0.3, YELLOW)
    ellipse(body, hx + 0.5, hy, 0.9, mouth - 0.8 + bulge * 0.3, NAVY)
    for y in range(round(hy - mouth), round(hy + mouth) + 1, 3):
        px(body, hx + 1, y, MUSTARD)
    outline(body)
    im.alpha_composite(body)
    # the face, on the first orange band
    cy = centre[5] if len(centre) > 5 else hy
    for k, ex in enumerate((hx + 5, hx + 9)):
        ey = round(cy - 2)
        if eyes == "shut":
            line(im, ex - 1, ey, ex + 1, ey + (1 if k == 0 else -1), K)
            line(im, ex - 1, ey + 2, ex + 1, ey + (1 if k == 0 else 3), K)
        elif eyes == "squeeze":
            line(im, ex - 1, ey + 1, ex + 1, ey + 1, K)
            px(im, ex + (1 if k == 0 else -1), ey, K)
        elif eyes == "dizzy":
            rect(im, ex - 1, ey - 1, ex + 1, ey + 1, WHITE)
            px(im, ex, ey, K)
            px(im, ex + 1, ey - 1, K)
            px(im, ex - 1, ey + 1, K)
        else:
            rect(im, ex - 1, ey - 1, ex + 1, ey + 1, WHITE)
            pupil = YELLOW if rage else K
            rect(im, ex, ey, ex + 1, ey + 1, pupil)
            if rage:
                px(im, ex + 1, ey, ORANGE)
            if eyes == "angry":
                line(im, ex - 2, ey - 2 - (0 if k == 0 else 1), ex + 1, ey - 2 - (1 if k == 0 else 0), K)
    if rage:
        im = recolor(im, SOCK_RAGE)
    return im


WINDSOCK_POSES = ["Blow0", "Blow1", "Blow2", "Blow3", "Breath0", "Breath1", "Hurt"]


def windsock_poses(rage=False):
    eyes = "angry"
    n = {}
    for f in range(4):
        n[f"Blow{f}"] = windsock_sock(amp=1.0 if not rage else 1.5, phase=f * math.pi / 2, eyes=eyes, rage=rage)
    for f in range(2):
        n[f"Breath{f}"] = windsock_sock(length=36, mouth=8.6, tail=4.0, amp=0.3, phase=f * math.pi,
                                        bulge=2.4 + f * 0.5, eyes="squeeze", rage=rage, shake=(-1, 0)[f])
    n["Hurt"] = windsock_sock(amp=2.0, phase=0.7, eyes="shut", rage=rage, shake=1)
    return n


def windsock():
    """Windsock_<pose>, WindsockRage_<pose>, Windsock_Limp0-1 (winded, hanging), Windsock_Torn."""
    names, out = [], []
    for prefix, rage in (("Windsock_", False), ("WindsockRage_", True)):
        poses = windsock_poses(rage)
        for pose in WINDSOCK_POSES:
            names.append(prefix + pose)
            out.append(poses[pose])
    for f in range(2):
        names.append(f"Windsock_Limp{f}")
        out.append(windsock_sock(length=34, mouth=7.0, tail=2.2, amp=0.4, phase=f * math.pi, sag=8.5 + f,
                                 eyes="dizzy"))
    names.append("Windsock_Torn")
    out.append(windsock_sock(length=30, mouth=6.0, tail=2.0, amp=2.4, phase=1.3, eyes="shut"))
    return names, out


def tornado():
    """A small roaming tornado: 4 frames at 20x28, the pivot on its tip."""
    out = []
    rr = rng("tornado")
    bits = [(rr.uniform(0, math.tau), rr.uniform(6, 24), rr.choice([GRASS_D, BROWN, GREEN])) for _ in range(6)]
    for f in range(4):
        im = canvas(20, 28)
        ellipse(im, 9.5, 26, 4.0, 1.3, shadow(70))
        layer = canvas(20, 28)
        for y in range(2, 26):
            t = (25 - y) / 23                            # 0 at the tip, 1 at the top
            half = 1.2 + t * t * 7.0
            cx = 9.5 + math.sin(y * 0.45 + f * math.pi / 2) * (0.6 + t * 1.2)
            for x in range(20):
                d = abs(x - cx)
                if d <= half:
                    swirl = math.sin((x - cx) * 0.9 + y * 0.7 - f * math.pi / 2)
                    px(layer, x, y, (WHITE if swirl > 0.55 else (ICE if swirl > -0.3 else GREY_L))[:3] + (225,))
        outline(layer, (GREY_D[0], GREY_D[1], GREY_D[2], 200))
        im.alpha_composite(layer)
        for a, y, c in bits:
            t = (25 - y) / 23
            x = 9.5 + math.cos(a + f * math.pi / 2) * (1.2 + t * t * 6.5)
            if math.sin(a + f * math.pi / 2) > -0.4:
                px(im, round(x), round(y), c)
        out.append(im)
    return out


def hurricane_debris():
    """What the hurricane throws round the arena: a leafy branch and a golf tee."""
    branch = canvas(16, 10)
    line(branch, 1, 7, 14, 3, BROWN)
    line(branch, 1, 8, 14, 4, BROWN_D)
    line(branch, 7, 5, 9, 1, BROWN)
    for (x, y) in [(10, 1), (13, 2), (4, 4), (15, 5), (8, 8)]:
        ellipse(branch, x, y, 1.6, 1.1, GREEN)
        px(branch, x, y - 1, LIME)
    outline(branch)
    tee = canvas(10, 10)
    rect(tee, 2, 1, 7, 2, YELLOW)
    rect(tee, 4, 3, 5, 6, YELLOW)
    px(tee, 4, 7, MUSTARD); px(tee, 5, 7, MUSTARD)
    px(tee, 4, 8, MUSTARD)
    rect(tee, 6, 1, 7, 2, MUSTARD)
    px(tee, 5, 3, MUSTARD)
    outline(tee)
    return [branch, tee]


def wind_arrow():
    """The phase 2 warning: a big arrow pointing the way the wind is about to blow (32x16)."""
    im = canvas(32, 16)
    rect(im, 3, 6, 20, 9, WHITE)
    for i in range(8):
        line(im, 20 + i, 1 + i, 20 + i, 14 - i, WHITE)
    rect(im, 3, 9, 20, 9, ICE)
    for i in range(8):
        px(im, 20 + i, 14 - i, ICE)
    for x in range(5, 19, 4):
        px(im, x, 7, ICE)
    outline(im)
    return im


# ---------------------------------------------------------------- The Lighthouse (Phase 8c enemy boss)
# A red and white lighthouse on a rock in the middle of the arena. Its lamp is a great eye (the laser
# flag's, grown up): lit while it watches, bright while it charges, white hot while it fires, and
# shut and steaming while it cools down (its opening). The roof's brim dips in the middle like a
# frown. 32x48 frames, the pivot on the middle of the rock (LIGHT_FOOT); the eye is LIGHT_LAMP.
# Phase 3 (LighthouseRage_*) turns the white stripes black and the eye red.
LIGHT_W, LIGHT_H = 32, 48
LIGHT_FOOT = (15.5, 42.5)
LIGHT_LAMP = (15.5, 10)
LIGHT_PIVOT = ((LIGHT_FOOT[0] + 0.5) / LIGHT_W, (LIGHT_H - LIGHT_FOOT[1] - 0.5) / LIGHT_H)
LIGHT_TOWER_BOTTOM, LIGHT_TOWER_TOP, LIGHT_STUMP_TOP = 38, 17, 28


def lighthouse_rock(im):
    fx, fy = LIGHT_FOOT
    ellipse(im, fx, fy + 2.5, 14.5, 3.2, shadow(90))
    rock = canvas(LIGHT_W, LIGHT_H)
    for cx, cy, rx, ry in [(fx, fy, 13, 4.4), (fx - 7, fy - 1.5, 6, 4), (fx + 7.5, fy - 1, 5.5, 3.8),
                           (fx + 1, fy - 2.5, 8.5, 4)]:
        ellipse(rock, cx, cy, rx, ry, GREY_D)
    for cx, cy, rx, ry in [(fx - 7, fy - 2.6, 4.6, 2.5), (fx + 7.5, fy - 2.2, 4.2, 2.3), (fx + 1, fy - 3.6, 6.8, 2.6)]:
        ellipse(rock, cx, cy, rx, ry, GREY)
    for x, y in [(5, 38), (6, 38), (7, 37), (21, 38), (22, 38), (12, 37), (13, 36), (18, 36)]:
        px(rock, x, y, GREY_L)
    for x in range(LIGHT_W):                               # the waterline: a darker bottom rim
        ys = [y for y in range(LIGHT_H) if rock.getpixel((x, y))[3] == 255]
        if ys:
            px(rock, x, ys[-1], GREY_DD)
            if len(ys) > 3:
                px(rock, x, ys[-2], GREY_DD if x % 3 else GREY_D)
    for x, y, c in [(4, 41, OLIVE), (5, 41, GREEN), (24, 40, GREEN), (25, 41, OLIVE), (10, 44, OLIVE), (21, 44, OLIVE)]:
        px(rock, x, y, c)                                    # moss
    outline(rock)
    im.alpha_composite(rock)


def lighthouse_tower(im, rage=False, top=LIGHT_TOWER_TOP, cracks=0):
    fx = LIGHT_FOOT[0]
    bottom = LIGHT_TOWER_BOTTOM
    tower = canvas(LIGHT_W, LIGHT_H)
    for y in range(top, bottom + 1):
        t = (bottom - y) / (bottom - LIGHT_TOWER_TOP)          # 0 at the foot, 1 at the gallery
        half = 6.0 - 2.0 * t
        x0, x1 = round(fx - half + 0.5), round(fx + half - 0.5)
        red = ((bottom - y) // 5) % 2 == 0
        if red:
            light, mid, dark, edge = PINK, RED, RED_D, RED_D
        elif rage:
            light, mid, dark, edge = INDIGO, NAVY, NAVY, K
        else:
            light, mid, dark, edge = WHITE, WHITE, ICE, GREY_L
        for x in range(x0, x1 + 1):
            px(tower, x, y, light if x == x0 else (edge if x == x1 else (dark if x == x1 - 1 else mid)))
    rect(tower, 14, 35, 17, 38, BROWN_D)                     # the door
    px(tower, 15, 34, BROWN_D); px(tower, 16, 34, BROWN_D)
    rect(tower, 15, 36, 16, 38, BROWN)
    px(tower, 16, 37, YELLOW)
    if top <= 24:
        rect(tower, 15, 24, 16, 25, NAVY)                    # a window
        px(tower, 15, 24, SKY)
    if top > LIGHT_TOWER_TOP:                                # broken off: a jagged, hollow top
        for x in range(LIGHT_W):
            cut = top + (0, 2, 1, 3, 0, 1, 2)[x % 7]
            for y in range(top, cut):
                px(tower, x, y, CLEAR)
        ellipse(tower, fx, top + 2, 3.2, 1.1, NAVY)
    marks = canvas(LIGHT_W, LIGHT_H)
    if cracks >= 1:
        for a, b in [((13, 19), (15, 23)), ((15, 23), (14, 27)), ((14, 27), (16, 30))]:
            line(marks, a[0], a[1], b[0], b[1], K)
    if cracks >= 2:
        for a, b in [((18, 21), (17, 26)), ((17, 26), (19, 31)), ((12, 31), (14, 35))]:
            line(marks, a[0], a[1], b[0], b[1], K)
    for y in range(LIGHT_H):                                 # cracks only where the tower is
        for x in range(LIGHT_W):
            if marks.getpixel((x, y))[3] and tower.getpixel((x, y))[3] == 255:
                px(tower, x, y, K)
    outline(tower)
    im.alpha_composite(tower)


def lighthouse_lamp(im, lamp="idle", f=0, rage=False):
    """The lamp room, its eye, the gallery and the roof. lamp: idle, charge, fire, dark, hurt, broken."""
    cx, cy = LIGHT_LAMP
    top = canvas(LIGHT_W, LIGHT_H)
    glass = {"idle": PLUM if rage else INDIGO, "charge": MUSTARD, "fire": YELLOW, "dark": NAVY,
             "hurt": PLUM if rage else INDIGO, "broken": NAVY}[lamp]
    rect(top, 10, 7, 21, 13, glass)
    iris = RED if rage else YELLOW
    if lamp in ("idle", "charge"):
        ellipse(top, cx, cy, 4.3, 2.5, WHITE)
        disc(top, cx, cy, 1.9, WHITE if lamp == "charge" else iris)
        if lamp == "charge":
            for x, y in [(14, 9), (17, 9), (14, 11), (17, 11)]:
                px(top, x, y, iris)
            rect(top, 15, 9, 16, 11, ORANGE if rage else YELLOW)
        else:
            rect(top, 15, 9, 16, 10, K)
            px(top, 15, 9, WHITE)
        line(top, 11, 7, 15, 8, K)                           # angry brows
        line(top, 16, 8, 20, 7, K)
    elif lamp == "fire":
        ellipse(top, cx, cy, 4.3, 2.5, WHITE)
        rect(top, 15, 8, 16, 12, RED if rage else ORANGE)
        rect(top, 15, 9, 16, 11, YELLOW)
    elif lamp == "dark":
        ellipse(top, cx, cy, 4.3, 2.5, GREY_DD)              # the lid shut, sulking
        for x in range(11, 21):
            px(top, x, 11, K)
            px(top, x, 12, glass)
        for x in (12, 15, 16, 19):
            px(top, x, 12, K)
    elif lamp == "hurt":
        line(top, 12, 8, 14, 10, K); line(top, 14, 10, 12, 12, K)
        line(top, 19, 8, 17, 10, K); line(top, 17, 10, 19, 12, K)
    else:                                                    # broken: shattered glass, dizzy eye
        for x, y in [(11, 8), (12, 9), (19, 8), (20, 12), (11, 12), (16, 8), (13, 12)]:
            px(top, x, y, ICE)
        line(top, 14, 8, 17, 11, K); line(top, 17, 8, 14, 11, K)
    if lamp not in ("broken", "fire"):
        px(top, 11, 8 if f % 2 == 0 else 12, ICE)            # a glint on the glass
    for x in (10, 21):
        for y in range(7, 14):
            px(top, x, y, GREY_DD)
    for x in range(8, 24):                                   # the railing
        px(top, x, 13, GREY_D)
        if x % 2 == 0:
            px(top, x, 14, GREY_DD)
    rect(top, 8, 15, 23, 15, GREY_DD)                        # the gallery
    rect(top, 8, 16, 23, 16, NAVY)
    dome = canvas(LIGHT_W, LIGHT_H)                          # the roof
    ellipse(dome, cx, 6.0, 6.2, 4.4, RED_D)
    ellipse(dome, cx - 1.8, 4.8, 2.6, 1.9, RED)
    for y in range(6, LIGHT_H):
        for x in range(LIGHT_W):
            px(dome, x, y, CLEAR)
    top.alpha_composite(dome)
    for x in range(9, 23):                                   # the brim dips in the middle: a frown
        px(top, x, 6, K)
        if 13 <= x <= 18 and lamp not in ("fire", "hurt"):
            px(top, x, 7, K)
    px(top, 15, 1, GREY_L); px(top, 16, 1, GREY_L)           # the finial
    if lamp == "charge":
        for i, (x, y) in enumerate([(6, 8), (25, 9), (6, 12), (25, 12), (8, 4), (23, 4)]):
            if (i + f) % 2 == 0:
                px(top, x, y, YELLOW)
    outline(top)
    if lamp == "dark":                                       # steam from the vent
        for x, y in ([(17, 0), (18, 1), (19, 0)] if f % 2 == 0 else [(16, 0), (18, 0), (17, 1)]):
            px(top, x, y, GREY_L)
    im.alpha_composite(top)


def lighthouse_frame(lamp="idle", f=0, rage=False, cracks=0, shake=0):
    im = canvas(LIGHT_W, LIGHT_H)
    lighthouse_rock(im)
    upper = canvas(LIGHT_W, LIGHT_H)
    lighthouse_tower(upper, rage=rage, cracks=cracks)
    lighthouse_lamp(upper, lamp, f, rage)
    im.alpha_composite(shift(upper, shake, 0) if shake else upper)
    return im


LIGHTHOUSE_POSES = ["Idle0", "Idle1", "Charge0", "Charge1", "Fire0", "Fire1", "Dark0", "Dark1", "Hurt"]


def lighthouse():
    """Lighthouse_<pose>, LighthouseRage_<pose>, Lighthouse_Crack0-1 (dying) and Lighthouse_Stump."""
    names, out = [], []
    for prefix, rage in (("Lighthouse_", False), ("LighthouseRage_", True)):
        for pose in LIGHTHOUSE_POSES:
            lamp = pose.rstrip("01").lower()
            f = int(pose[-1]) if pose[-1].isdigit() else 0
            shake = (-1, 1)[f] if lamp == "charge" else (1 if lamp == "hurt" else 0)
            names.append(prefix + pose)
            out.append(lighthouse_frame(lamp, f, rage, shake=shake))
    for k in range(2):
        names.append(f"Lighthouse_Crack{k}")
        out.append(lighthouse_frame("broken" if k else "dark", 0, False, cracks=k + 1, shake=(1, -1)[k]))
    stump = canvas(LIGHT_W, LIGHT_H)
    lighthouse_rock(stump)
    lighthouse_tower(stump, top=LIGHT_STUMP_TOP, cracks=2)
    for x, y, c in [(8, 37, GREY_L), (9, 38, GREY), (23, 38, RED), (22, 37, WHITE), (11, 39, RED_D)]:
        px(stump, x, y, c)
    names.append("Lighthouse_Stump")
    out.append(stump)
    return names, out


def lighthouse_top():
    """The lamp room, broken off in the defeat: it tumbles down beside the rock (18x18)."""
    full = canvas(LIGHT_W, LIGHT_H)
    lighthouse_lamp(full, "broken")
    piece = full.crop((7, 0, 25, 18))
    for x in range(18):                                      # torn off along the bottom
        if x % 3 == 1:
            px(piece, x, 17, CLEAR)
    return piece


# The arena's stone pillars: each is a 2x2 block of 'P' cells (big enough that a ball can hide in the
# shadow it casts from The Lighthouse's beams). 32x32, the pivot on the middle of the plinth
# (PILLAR_FOOT), which sits on the block's centre. Pillar0 whole, 1 cracked, 2 badly cracked, 3 rubble.
PILLAR_W, PILLAR_H = 32, 32
PILLAR_FOOT = (15.5, 24.5)
PILLAR_PIVOT = ((PILLAR_FOOT[0] + 0.5) / PILLAR_W, (PILLAR_H - PILLAR_FOOT[1] - 0.5) / PILLAR_H)


def pillar(state=0):
    im = canvas(PILLAR_W, PILLAR_H)
    ellipse(im, 15.5, 27, 15, 3.6, shadow(85))
    body = canvas(PILLAR_W, PILLAR_H)
    if state < 3:
        ellipse(body, 15.5, 26, 13.5, 3, GREY_DD)            # plinth
        rect(body, 2, 22, 29, 26, GREY_D)
        ellipse(body, 15.5, 22, 13.5, 2.6, GREY)
        rect(body, 6, 9, 25, 22, GREY_L)                     # the shaft, fluted
        ellipse(body, 15.5, 22, 9.6, 1.4, GREY_L)
        for x in (9, 13, 17, 21):
            for y in range(10, 23):
                px(body, x, y, GREY)
        for y in range(9, 23):
            px(body, 7, y, ICE)
            px(body, 23, y, GREY)
            px(body, 24, y, GREY)
            px(body, 25, y, GREY_D)
        rect(body, 4, 5, 27, 9, GREY)                        # the capital
        rect(body, 5, 9, 26, 9, GREY_D)
        ellipse(body, 15.5, 5, 11.9, 2.4, GREY_L)
        for x in range(8, 16):
            px(body, x, 3, ICE)
        for x, y, c in [(3, 25, OLIVE), (4, 26, GREEN), (5, 26, OLIVE), (27, 26, OLIVE), (26, 25, GREEN), (6, 21, OLIVE)]:
            px(body, x, y, c)
        if state >= 1:
            for a, b in [((14, 9), (16, 13)), ((16, 13), (13, 17)), ((13, 17), (15, 21)), ((16, 13), (19, 15))]:
                line(body, a[0], a[1], b[0], b[1], GREY_DD)
        if state >= 2:
            for a, b in [((21, 10), (22, 15)), ((22, 15), (20, 19)), ((8, 12), (10, 16)), ((10, 16), (9, 20)),
                         ((18, 23), (21, 26))]:
                line(body, a[0], a[1], b[0], b[1], GREY_DD)
            rect(body, 22, 2, 28, 6, CLEAR)                  # a chunk knocked off the capital
            rect(body, 25, 7, 28, 8, CLEAR)
    else:
        for cx, cy, rx, ry, c in [(8, 25, 5, 3, GREY_D), (22, 25.5, 5.5, 2.8, GREY), (15, 23, 4.5, 2.6, GREY_L),
                                  (26, 22.5, 2.6, 1.8, GREY_D), (4.5, 22, 2.4, 1.8, GREY), (12, 27, 3, 1.6, GREY)]:
            ellipse(body, cx, cy, rx, ry, c)
        for x, y in [(9, 24), (14, 22), (21, 25), (6, 26), (24, 24)]:
            px(body, x, y, GREY_DD)
        for x, y in [(13, 22), (20, 24), (7, 24)]:
            px(body, x, y, ICE)
    outline(body)
    im.alpha_composite(body)
    if 1 <= state < 3:                                       # chips on the grass
        for x, y in ([(1, 27), (30, 26)] if state == 1 else [(1, 27), (30, 26), (0, 25), (29, 28), (31, 24)]):
            px(im, x, y, GREY)
    return im


# Boss health bar: shell, background and fill at 104x10, track interior x 2..101, y 3..6.
BOSS_BAR_W, BOSS_BAR_H = 104, 10
BOSS_TRACK = (2, 101, 3, 6)


def boss_bar_layers():
    w, h = BOSS_BAR_W, BOSS_BAR_H
    x0, x1, y0, y1 = BOSS_TRACK
    track = {(x, y) for x in range(x0, x1 + 1) for y in range(y0, y1 + 1)}
    bg = canvas(w, h)
    for (x, y) in track:
        px(bg, x, y, hexc("15101a") if y == y0 else NAVY)
    fill = canvas(w, h)
    shades = {y0: PINK, y1: RED_D}
    for (x, y) in track:
        px(fill, x, y, shades.get(y, RED))
    for x in range(x0 + 3, x1, 9):
        px(fill, x, y0 + 1, hexc("e8848d"))
    shell = canvas(w, h)
    ring = {(x + dx, y + dy) for (x, y) in track for dx, dy in [(1, 0), (-1, 0), (0, 1), (0, -1)]} - track
    for (x, y) in ring | track:
        if (x + 1, y + 1) not in ring | track:
            px(shell, x + 1, y + 1, shadow(80))
    for (x, y) in ring:
        px(shell, x, y, K)
    for x in range(x0, x1 + 1):
        px(shell, x, y0, (255, 255, 255, 60))
    for k in (1, 2):                                      # phase marks at 1/3 and 2/3
        tx = x0 + round((x1 - x0 + 1) * k / 3)
        rect(shell, tx, y0 - 2, tx, y1, K)
        px(shell, tx, y0 - 3, K)
    return bg, fill, shell


# ---------------------------------------------------------------- minimap (Phase 8)
# The frame is 9x9 and 9-sliced with a 3 px border (MAP_FRAME_BORDER): a dark outline with rounded
# corners, a light rim (brightest along the top) and a dark inner line. Its middle is clear: the map
# shows through it.
MAP_FRAME_SIZE = 9
MAP_FRAME_BORDER = 3


def map_frame():
    n = MAP_FRAME_SIZE
    im = canvas(n, n)
    for y in range(n):
        for x in range(n):
            ring = min(x, y, n - 1 - x, n - 1 - y)
            if ring == 0:
                if x in (0, n - 1) and y in (0, n - 1):
                    continue                              # rounded corners
                px(im, x, y, K)
            elif ring == 1:
                if y == 1 and 1 < x < n - 2:
                    px(im, x, y, ICE)                     # lit from above
                elif y == n - 2 and 1 < x < n - 2:
                    px(im, x, y, GREY)
                else:
                    px(im, x, y, GREY_L)
            elif ring == 2:
                px(im, x, y, K)
    return im


def map_icons():
    """7x7 minimap icons (outlined so they read on any map colour): cup flag, boss skull, and the
    "?" on rooms that are known but not yet seen."""
    flag = ascii_img(["WPRR.", "WRRRR", "WRR..", "W....", "W...."],
                     {"W": WHITE, "R": RED, "P": PINK}, w=7, h=7, ox=1, oy=1)
    outline(flag)
    skull = ascii_img([".WWW.", "WWWWW", "WKWKW", "WWWWW", ".W.W."],
                      {"W": ICE, "K": K}, w=7, h=7, ox=1, oy=1)
    outline(skull)
    unknown = ascii_img(["GGG", "..G", ".GG", "...", ".G."], {"G": GREY_L}, w=7, h=7, ox=2, oy=1)
    outline(unknown)
    return [flag, skull, unknown]


# ---------------------------------------------------------------- run summary UI (Phase 7a)
# Small 9-sliced buttons under the choice cards (Reroll / Banish / Skip), in the card style: the
# outline and dark body (Btn_Base, drawn as is) and a bevelled rim in greys (Btn_Rim) that the UI
# tints with the action's colour. 12x12 with a 4 px border.
BTN_SIZE = 12
BTN_BORDER = 4


def choice_buttons():
    n = BTN_SIZE
    mask = {(x, y) for y in range(n) for x in range(n) if min(x, n - 1 - x) + min(y, n - 1 - y) >= 1}
    dist = card_rings(mask)
    base, rim = canvas(n, n), canvas(n, n)
    for (x, y), d in dist.items():
        if d == 0:
            px(base, x, y, K)
        elif d == 1:
            lit = y <= 1 or x <= 1
            px(rim, x, y, grey(0.95 if lit else 0.62))
        else:
            px(base, x, y, CARD_BODY)
    return [base, rim]


def choice_action_icons():
    """9x9 icons for the buttons: Reroll (a turning arrow), Banish (a cross), Skip (two chevrons)."""
    reroll = ascii_img(["..SSS.S", ".S...SS", "S...SSS", "S......", "S.....S", ".S...S.", "..SSS.."],
                       {"S": SKY}, w=9, h=9, ox=1, oy=1)
    outline(reroll)
    banish = canvas(9, 9)
    for i in range(1, 8):
        px(banish, i, i, PINK); px(banish, i, 8 - i, PINK)
        if i < 7:
            px(banish, i + 1, i, RED); px(banish, i + 1, 8 - i, RED)
    outline(banish)
    skip = canvas(9, 9)
    for ox in (1, 4):
        for i in range(4):
            px(skip, ox + i, 1 + i, YELLOW); px(skip, ox + i, 7 - i, YELLOW)
            px(skip, ox + i + 1, 1 + i, YELLOW if i == 3 else MUSTARD)
            px(skip, ox + i + 1, 7 - i, YELLOW if i == 3 else MUSTARD)
    outline(skip)
    return [reroll, banish, skip]


# Scorecard marks, drawn in white and tinted by the UI, like a real card: a circle round a birdie,
# two for an eagle or better, a square round a bogey, two for a double bogey or worse. 15x15,
# drawn behind the stroke count at 4 screen px per art px.
SCORE_MARK = 15


def score_marks():
    n = SCORE_MARK
    c = (n - 1) / 2

    def ring(im, r):
        for y in range(n):
            for x in range(n):
                if r - 0.5 < math.hypot(x - c, y - c) <= r + 0.5:
                    px(im, x, y, WHITE)

    def square(im, inset):
        rect(im, inset, inset, n - 1 - inset, inset, WHITE)
        rect(im, inset, n - 1 - inset, n - 1 - inset, n - 1 - inset, WHITE)
        rect(im, inset, inset, inset, n - 1 - inset, WHITE)
        rect(im, n - 1 - inset, inset, n - 1 - inset, n - 1 - inset, WHITE)

    circle, double_circle, box, double_box = (canvas(n, n) for _ in range(4))
    ring(circle, 6.3)
    ring(double_circle, 6.3)
    ring(double_circle, 4.2)
    square(box, 1)
    square(double_box, 0)
    square(double_box, 2)
    return [circle, double_circle, box, double_box]


# The clubhouse scoreboard: a board on two posts standing on the top wall, like the pro shop, with
# a mat one tile down on the fairway (rolling onto it opens the full scoreboard). The dark board is
# left blank for world-space text (the course bests and the last run).
BOARD_W, BOARD_H = 80, 64
BOARD_BASE = 48              # first row of the mat = the wall/floor boundary (the sprite's pivot)


def scoreboard():
    im = canvas(BOARD_W, BOARD_H)
    rect(im, 8, 47, 71, 48, shadow(70))
    body = canvas(BOARD_W, BOARD_H)
    for x0 in (12, 64):                               # posts
        rect(body, x0, 36, x0 + 3, 47, BROWN)
        line(body, x0, 36, x0, 47, TAN)
    rect(body, 1, 1, 78, 38, BROWN_D)                 # frame
    rect(body, 2, 2, 77, 37, BROWN)
    line(body, 2, 2, 77, 2, TAN)
    line(body, 2, 37, 77, 37, BROWN_D)
    rect(body, 4, 4, 75, 11, TAN)                     # header plank (the title goes here)
    line(body, 4, 4, 75, 4, SKIN)
    line(body, 4, 11, 75, 11, BROWN)
    rect(body, 4, 13, 75, 35, SLATE)                  # the board
    line(body, 4, 13, 75, 13, K)
    for (x, y) in ((6, 15), (73, 15), (6, 33), (73, 33)):
        px(body, x, y, hexc("3d4946"))                # chalk smudges in the corners
    for x in (3, 76):                                 # pins
        px(body, x, 7, YELLOW)
    outline(body)
    im.alpha_composite(body)

    mat = canvas(BOARD_W, BOARD_H)
    rect(mat, 28, 49, 51, 60, PLUM)
    rect(mat, 29, 50, 50, 59, OLIVE)
    rect(mat, 30, 51, 49, 58, GREEN)
    for x in range(30, 50, 2):
        px(mat, x, 51, OLIVE)
        px(mat, x + 1, 58, OLIVE)
    line(mat, 39, 52, 39, 57, WHITE)                  # a flag stitched on the mat
    rect(mat, 40, 52, 43, 54, RED)
    outline(mat)
    rect(mat, 30, 48, 49, 48, GREY_L)                 # stone step
    im.alpha_composite(mat)
    return [im]


def trophy_cup(im, cx, base, c=None, d=None):
    """A little 5-px-wide trophy cup standing on row `base` (handles, bowl, stem, foot)."""
    c = c or YELLOW
    d = d or MUSTARD
    rect(im, cx - 2, base - 6, cx + 2, base - 4, c)   # bowl
    px(im, cx - 1, base - 3, c); px(im, cx, base - 3, c); px(im, cx + 1, base - 3, d)
    px(im, cx, base - 2, d)                           # stem
    rect(im, cx - 1, base - 1, cx + 1, base - 1, d)   # foot
    px(im, cx - 3, base - 5, d); px(im, cx + 3, base - 5, d)   # handles
    px(im, cx - 1, base - 6, WHITE)


def trophy_case():
    """The clubhouse trophy case: a glass-fronted cabinet on the top wall (same frame and mat as the scoreboard)."""
    im = canvas(BOARD_W, BOARD_H)
    rect(im, 8, 47, 71, 48, shadow(70))
    body = canvas(BOARD_W, BOARD_H)
    rect(body, 7, 1, 72, 47, BROWN_D)                 # cabinet
    rect(body, 8, 2, 71, 46, BROWN)
    line(body, 8, 2, 71, 2, TAN)
    rect(body, 10, 4, 69, 11, TAN)                    # header plank (the title goes here)
    line(body, 10, 4, 69, 4, SKIN)
    line(body, 10, 11, 69, 11, BROWN)
    rect(body, 10, 13, 69, 29, NAVY)                  # glass
    line(body, 10, 13, 69, 13, K)
    for y in (21, 29):                                # shelves
        rect(body, 10, y, 69, y, BROWN_D)
        line(body, 10, y - 1, 69, y - 1, hexc("2c2a44"))
    for (x0, y0) in ((13, 14), (52, 22)):             # glints on the glass
        for i in range(4):
            px(body, x0 + i, y0 + 3 - i, hexc("4a4f7a"))
    # Top shelf: cups of three sizes and a medal; bottom shelf: a ball on a tee, a plaque, a cup.
    trophy_cup(body, 18, 20)
    trophy_cup(body, 30, 20, GREY_L, GREY)
    rect(body, 40, 14, 44, 19, YELLOW)                # tall cup
    rect(body, 41, 20, 43, 20, MUSTARD)
    px(body, 39, 15, MUSTARD); px(body, 45, 15, MUSTARD); px(body, 41, 14, WHITE)
    line(body, 54, 14, 56, 17, BLUE); line(body, 58, 14, 56, 17, RED)   # medal ribbon
    disc(body, 56, 18.5, 1.6, ORANGE); px(body, 56, 18, YELLOW)
    disc(body, 17, 25.5, 2.0, WHITE); px(body, 18, 25, BALL_C)            # ball on a tee
    px(body, 17, 27, TAN); px(body, 17, 28, TAN)
    rect(body, 26, 23, 33, 28, BROWN_D)               # plaque
    rect(body, 27, 24, 32, 27, TAN)
    line(body, 28, 25, 31, 25, MUSTARD)
    trophy_cup(body, 44, 28, ORANGE, BROWN)
    trophy_cup(body, 60, 28)
    rect(body, 10, 31, 69, 45, BROWN)                 # base with two doors
    line(body, 39, 31, 39, 45, BROWN_D)
    rect(body, 27, 32, 52, 37, MUSTARD)               # brass plate (the count goes here)
    rect(body, 28, 33, 51, 36, YELLOW)
    line(body, 28, 36, 51, 36, hexc("d9c23a"))
    for x in (35, 43):                                # door knobs
        px(body, x, 41, YELLOW)
    line(body, 8, 46, 71, 46, BROWN_D)
    outline(body)
    im.alpha_composite(body)

    mat = canvas(BOARD_W, BOARD_H)
    rect(mat, 28, 49, 51, 60, PLUM)
    rect(mat, 29, 50, 50, 59, OLIVE)
    rect(mat, 30, 51, 49, 58, GREEN)
    for x in range(30, 50, 2):
        px(mat, x, 51, OLIVE)
        px(mat, x + 1, 58, OLIVE)
    trophy_cup(mat, 40, 58)                           # a cup stitched on the mat
    outline(mat)
    rect(mat, 30, 48, 49, 48, GREY_L)                 # stone step
    im.alpha_composite(mat)
    return [im]


def space_item_icons():
    """12x12 icons for the Space items (the HUD widget, the stand and its cards): Bump and Stop."""
    out = []
    im = icon_canvas()                                # Bump: a ball and an arrow pushing right
    disc(im, 3.0, 5.5, 2.6, WHITE)
    for (x, y) in ((5, 6), (5, 7), (4, 7), (4, 8), (3, 8)):
        px(im, x, y, BALL_C)                          # shade on the lower right
    rect(im, 6, 5, 7, 6, SKY)                         # shaft
    for i, (y0, y1) in enumerate(((2, 9), (3, 8), (4, 7), (5, 6))):
        line(im, 8 + i, y0, 8 + i, y1, SKY)           # head
    line(im, 6, 6, 8, 6, BLUE)
    line(im, 8, 9, 11, 6, BLUE)
    out.append(("Space_Bump", outline(im)))

    im = icon_canvas()                                # Stop: a stop sign
    for y in range(1, 11):
        inset = max(0, 3 - y + 1, y - 8)              # cut corners -> an octagon
        rect(im, 1 + inset, y, 10 - inset, y, RED)
    for y in range(2, 10):
        inset = max(0, 3 - y + 1, y - 8)
        px(im, 1 + inset, y, PINK)                    # a lit left edge
    rect(im, 3, 5, 8, 6, WHITE)                       # the bar
    line(im, 3, 6, 8, 6, ICE)
    out.append(("Space_Stop", outline(im)))

    im = icon_canvas()                                # Block: a shield with a ball on it
    poly(im, [(1.0, 1.0), (11.0, 1.0), (11.0, 6.5), (6.0, 11.6), (1.0, 6.5)], SKY)
    line(im, 1, 1, 10, 1, ICE); line(im, 1, 1, 1, 6, ICE); line(im, 10, 2, 10, 6, BLUE)
    disc(im, 5.5, 5.0, 2.5, WHITE); px(im, 7, 6, BALL_C); px(im, 6, 7, BALL_C)
    out.append(("Space_Block", outline(im)))

    im = icon_canvas()                                # Deep Breath: a clock with a breeze across it
    disc(im, 5.5, 5.5, 4.8, TEAL)
    disc(im, 5.5, 5.5, 3.8, WHITE)
    line(im, 5, 5, 5, 3, K); line(im, 5, 5, 7, 5, K)
    line(im, 0, 7, 8, 7, CYAN); line(im, 3, 9, 11, 9, CYAN); px(im, 9, 6, CYAN); px(im, 0, 6, CYAN)
    out.append(("Space_DeepBreath", outline(im)))

    im = icon_canvas()                                # Drop: a ball coming down on its old spot
    rect(im, 5, 0, 6, 1, YELLOW); line(im, 3, 2, 8, 2, YELLOW); line(im, 4, 3, 7, 3, YELLOW)
    ellipse(im, 5.5, 9.8, 4.8, 1.6, GREEN); line(im, 3, 10, 8, 10, OLIVE)
    disc(im, 5.5, 7.0, 2.4, WHITE); px(im, 7, 8, BALL_C); px(im, 6, 9, BALL_C)
    out.append(("Space_Drop", outline(im)))
    return out


# ---------------------------------------------------------------- clubs (Phase 14)
def club_icons():
    """12x12 icons for the clubs (the HUD, the rack and its cards): a shaft from the top right to a head at the bottom."""
    out = []

    def shaft(im, x1, y1):
        line(im, 9, 1, x1, y1, GREY_L)
        line(im, 9, 1, 8, 3, BROWN)                   # grip

    im = icon_canvas()                                # Putter: a flat blade
    shaft(im, 6, 8)
    rect(im, 2, 8, 7, 9, SKIN)
    line(im, 2, 9, 7, 9, TAN)
    out.append(("Club_Putter", outline(im)))

    im = icon_canvas()                                # Driver: a big round head
    shaft(im, 6, 6)
    ellipse(im, 4.0, 8.0, 3.2, 2.4, PINK)
    line(im, 2, 10, 6, 10, RED)
    px(im, 6, 9, RED); px(im, 3, 7, WHITE)
    out.append(("Club_Driver", outline(im)))

    im = icon_canvas()                                # Iron: an upright blade with grooves
    shaft(im, 7, 7)
    for y, x0 in ((6, 2), (7, 2), (8, 2), (9, 3), (10, 4)):
        line(im, x0, y, 7, y, ICE)
    line(im, 3, 7, 5, 7, GREY); line(im, 3, 9, 5, 9, GREY)
    line(im, 4, 10, 7, 10, GREY_L)
    out.append(("Club_Iron", outline(im)))

    im = icon_canvas()                                # Wedge: a tilted blade, and a ball going up
    shaft(im, 8, 8)
    for y, x0 in ((8, 5), (9, 3), (10, 2)):
        line(im, x0, y, 8, y, LIME)
    line(im, 2, 10, 8, 10, GREEN)
    rect(im, 2, 2, 3, 3, WHITE)
    px(im, 3, 3, BALL_C)
    px(im, 2, 6, LIME)
    out.append(("Club_Wedge", outline(im)))
    return out


def club_rack():
    """The clubhouse club rack: the Space Item stand with a flag-green panel and a club stitched on the mat."""
    im = recolor(space_stand()[0], {NAVY: hexc("243b2e"), INDIGO: OLIVE})
    rect(im, 33, 53, 46, 56, GREEN)
    line(im, 45, 52, 41, 56, WHITE)
    rect(im, 36, 56, 41, 57, ICE)
    return [im]


def lob_shadow():
    im = canvas(16, 16)
    ellipse(im, 7.5, 7.5, 6.5, 3.6, shadow(170))
    return [im]


LOB_D = 48                   # the landing circle: 3 tiles across (Clubs.LandingRadius 1.5)


def lob_ring():
    """The aim line's landing ring: a dashed circle as wide as the landing hits, with a cross in the middle."""
    im = canvas(LOB_D, LOB_D)
    c = LOB_D / 2 - 0.5
    for y in range(LOB_D):
        for x in range(LOB_D):
            d = math.hypot(x - c, y - c)
            if 21.6 <= d <= 22.9 and (math.degrees(math.atan2(y - c, x - c)) + 11.25) % 45 < 22.5:
                px(im, x, y, WHITE)
    rect(im, 23, 21, 24, 26, WHITE)
    rect(im, 21, 23, 26, 24, WHITE)
    return [outline(im)]


def lob_land():
    """The landing: a ring of turf thrown outwards, thinning as it goes."""
    frames = []
    r = rng("lob_land")
    bits = [(r.uniform(0, 360), r.uniform(0.75, 1.0), r.choice((LIME, GREEN, TAN, BROWN))) for _ in range(26)]
    c = LOB_D / 2 - 0.5
    for f in range(5):
        im = canvas(LOB_D, LOB_D)
        reach = (7, 13, 18, 21, 22.5)[f]
        width = (4.0, 3.0, 2.0, 1.2, 0)[f]
        for y in range(LOB_D):
            for x in range(LOB_D):
                d = math.hypot(x - c, y - c)
                if width and reach - width <= d <= reach:
                    px(im, x, y, WHITE if d > reach - width * 0.5 else LIME)
        for a, far, colour in bits[: 26 - 4 * f]:
            x = c + math.cos(math.radians(a)) * reach * far
            y = c + math.sin(math.radians(a)) * reach * far
            size = 1 if f < 3 else 0
            rect(im, round(x), round(y), round(x) + size, round(y) + size, colour)
        frames.append(im)
    return frames


def space_stand():
    """The clubhouse Space Item stand: a narrow board on two posts on the top wall, a header plank for
    the title and a dark panel where the equipped item's icon and name go (same mat as the scoreboard,
    with a space bar stitched on it)."""
    im = canvas(BOARD_W, BOARD_H)
    rect(im, 18, 47, 61, 48, shadow(70))
    body = canvas(BOARD_W, BOARD_H)
    for x0 in (20, 57):                               # posts
        rect(body, x0, 36, x0 + 2, 47, BROWN)
        line(body, x0, 36, x0, 47, TAN)
    rect(body, 16, 1, 63, 38, BROWN_D)                # frame
    rect(body, 17, 2, 62, 37, BROWN)
    line(body, 17, 2, 62, 2, TAN)
    line(body, 17, 37, 62, 37, BROWN_D)
    rect(body, 18, 4, 61, 11, TAN)                    # header plank (the title goes here)
    line(body, 18, 4, 61, 4, SKIN)
    line(body, 18, 11, 61, 11, BROWN)
    rect(body, 18, 13, 61, 35, NAVY)                  # panel (icon and name)
    line(body, 18, 13, 61, 13, K)
    for (x, y) in ((20, 15), (59, 15), (20, 33), (59, 33)):
        px(body, x, y, INDIGO)                        # screws
    outline(body)
    im.alpha_composite(body)

    mat = canvas(BOARD_W, BOARD_H)
    rect(mat, 28, 49, 51, 60, PLUM)
    rect(mat, 29, 50, 50, 59, OLIVE)
    rect(mat, 30, 51, 49, 58, GREEN)
    for x in range(30, 50, 2):
        px(mat, x, 51, OLIVE)
        px(mat, x + 1, 58, OLIVE)
    rect(mat, 33, 53, 46, 56, WHITE)                  # a space bar stitched on the mat
    line(mat, 33, 56, 46, 56, GREY_L)
    rect(mat, 34, 54, 45, 54, ICE)
    outline(mat)
    rect(mat, 30, 48, 49, 48, GREY_L)                 # stone step
    im.alpha_composite(mat)
    return [im]


def trophy_icons():
    """12x12 icons for the trophy case: an earned cup, and the padlock on locked entries and shop slots."""
    out = []
    im = icon_canvas()                                # Cup
    rect(im, 3, 1, 8, 5, YELLOW)
    rect(im, 4, 6, 7, 6, YELLOW)
    px(im, 5, 7, MUSTARD); px(im, 6, 7, MUSTARD)
    rect(im, 4, 8, 7, 8, MUSTARD)
    rect(im, 3, 9, 8, 10, BROWN)
    line(im, 3, 9, 8, 9, TAN)
    for x in (1, 10):                                 # handles
        px(im, x, 2, MUSTARD); px(im, x, 3, MUSTARD)
    px(im, 2, 1, MUSTARD); px(im, 9, 1, MUSTARD); px(im, 2, 4, MUSTARD); px(im, 9, 4, MUSTARD)
    px(im, 4, 2, WHITE); px(im, 4, 3, WHITE)
    line(im, 8, 1, 8, 5, hexc("d9c23a"))
    out.append(("Trophy_Cup", outline(im)))

    im = icon_canvas()                                # Padlock
    for (x, y) in ((4, 1), (5, 0), (6, 0), (7, 1)):
        px(im, x, y, GREY_L)
    rect(im, 3, 2, 3, 4, GREY_L); rect(im, 8, 2, 8, 4, GREY)
    rect(im, 2, 5, 9, 10, MUSTARD)
    rect(im, 2, 5, 9, 6, YELLOW)
    line(im, 2, 10, 9, 10, BROWN)
    rect(im, 5, 7, 6, 8, K); px(im, 5, 9, K)
    out.append(("Trophy_Lock", outline(im)))
    return out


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
# Garden walls: a pale stone cap round a clipped hedge. Walls above the turf also show their brick
# front, so the cap sits WALL_FACE rows up from the bottom of those tiles.
HEDGE_D, HEDGE, HEDGE_M, HEDGE_L = hexc("2a4a2c"), hexc("31572e"), hexc("3a6532"), hexc("467538")
CAP = [hexc("f4f1e4"), hexc("dcd8ca"), hexc("aaa79f"), K]     # from the fairway side inwards
BRICK, BRICK_L, BRICK_D, MORTAR = hexc("a4563f"), hexc("bd6e50"), hexc("843f33"), hexc("5e2f2c")
WALL_FACE = 7


def hedge():
    """Clipped hedge seen from above: rounded leaf clumps lit from the top left (tiles seamlessly)."""
    im = Image.new("RGBA", (16, 16), HEDGE_D)
    for cx, cy in [(2, 2), (7, 1), (12, 3), (5, 6), (10, 7), (15, 8), (2, 10), (7, 11), (12, 12), (4, 14)]:
        for dy, row in enumerate(["-mm-", "mlmh", "mmhh", "-hh-"]):
            for dx, ch in enumerate(row):
                if ch != "-":
                    px(im, (cx + dx - 1) % 16, (cy + dy - 1) % 16, {"l": HEDGE_L, "m": HEDGE_M, "h": HEDGE}[ch])
    return im


def cap_pixel(im, x, y, depth, along):
    """One pixel of the stone cap; a joint every 8 px splits it into slabs."""
    c = CAP[depth]
    if along % 8 == 3 and 0 < depth < 3:
        c = CAP[2] if depth == 1 else GREY
    px(im, x, y, c)


def brick_face(im):
    top = 16 - WALL_FACE
    rect(im, 0, top, 15, 15, MORTAR)                         # the cap's shadow, the joints and the foot
    for row, offset in ((top + 1, 0), (top + 4, 4)):
        for x in range(16):
            i = (x + offset) % 8
            if i < 7:
                px(im, x, row, BRICK_L if i < 5 else BRICK)
                px(im, x, row + 1, BRICK if i < 5 else BRICK_D)


def course_wall_edges(fill=hedge, face=brick_face):
    """16 tiles indexed by which sides touch fairway: N=1, E=2, S=4, W=8."""
    frames = []
    for mask in range(16):
        im = fill()
        if mask & 4:
            face(im)
        cap_bottom = 15 - WALL_FACE if mask & 4 else 15
        for y in range(cap_bottom + 1):
            for x in range(16):
                sides = [(d, along) for bit, d, along in
                         ((1, y, x), (2, 15 - x, y), (4, cap_bottom - y, x), (8, x, y)) if mask & bit]
                if sides:
                    depth, along = min(sides)
                    if depth < len(CAP):
                        cap_pixel(im, x, y, depth, along)
        frames.append(im)
    return frames


def course_wall_corners():
    """16 overlays for fairway touching only diagonally: NE=1, SE=2, SW=4, NW=8. The lower ones reach
    up past the brick front of the wall beside them to meet its cap."""
    frames = []
    for mask in range(16):
        im = canvas()
        for y in range(16):
            for x in range(16):
                up, down = y, max(0, 15 - WALL_FACE - y)
                depths = [max(dx, dy) for bit, dx, dy in
                          ((1, 15 - x, up), (2, 15 - x, down), (4, x, down), (8, x, up)) if mask & bit]
                if depths and min(depths) < len(CAP):
                    px(im, x, y, CAP[min(depths)])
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
    # No glassy white line here (unlike the health bar): over the dark empty track it reads as a
    # grey stripe. The fill's own CYAN top row gives the highlight.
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


# ---------------------------------------------------------------- blessings (Phase 5)
def ember():
    """Infernal Spinner: a small flickering fireball that orbits the ball (4 frames)."""
    frames = []
    for f in range(4):
        im = canvas()
        # A flame tongue trailing behind (the orbit runs counter-clockwise, so the tail points down-right).
        tail = [(10, 9), (11, 10), (10, 10)] if f % 2 == 0 else [(10, 10), (11, 11), (11, 10)]
        for (x, y) in tail:
            px(im, x, y, ORANGE if (x + y + f) % 3 else RED)
        disc(im, 7.5, 7.5, 2.7, RED)
        disc(im, 7.2, 7.2, 2.0, ORANGE)
        disc(im, 6.9, 6.9, 1.2, YELLOW)
        px(im, 6 + (f % 2), 6, WHITE)
        if f in (1, 3):  # sparks flicking off the top
            px(im, 5 + f, 3, YELLOW)
        outline(im, K)
        frames.append(im)
    return frames


def frost_nova():
    """Ice Nova: an expanding ring of frost with shards on it (5 frames, 48x48)."""
    frames = []
    size, c = 48, 23.5
    r = rng("frost_nova")
    shards = [r.uniform(0, math.tau) for _ in range(9)]
    for f in range(5):
        im = canvas(size, size)
        ring = 5 + f * 4.6
        width = [2.2, 2.0, 1.7, 1.3, 1.0][f]
        for y in range(size):
            for x in range(size):
                d = math.hypot(x - c, y - c)
                if abs(d - ring) <= width:
                    inner = d < ring
                    px(im, x, y, WHITE if (f < 2 and inner) else (ICE if inner else CYAN))
        for a in shards:  # ice shards pointing outwards
            for t in range(3 if f < 3 else 2):
                x = round(c + math.cos(a) * (ring + 1 + t))
                y = round(c + math.sin(a) * (ring + 1 + t))
                px(im, x, y, WHITE if t == 0 else ICE)
        if f == 0:
            disc(im, c, c, 3.2, WHITE)
            disc(im, c, c, 1.6, ICE)
        if f >= 3:  # break the ring up as it fades
            for y in range(size):
                for x in range(size):
                    if (x // 2 + y // 2 + f) % 3 == 0:
                        px(im, x, y, CLEAR)
        frames.append(im)
    return frames


def frost_patch():
    """Frost Trail: icy ground left behind the ball (3 variants, faded out in code)."""
    frames = []
    for v in range(3):
        r = rng(f"frost_patch{v}")
        im = canvas()
        for _ in range(26):
            a = r.uniform(0, math.tau)
            d = r.uniform(0, 5.2) ** 0.9
            x, y = round(7.5 + math.cos(a) * d), round(7.5 + math.sin(a) * d * 0.8)
            px(im, x, y, ICE if r.random() < 0.6 else CYAN)
        for _ in range(4):  # little crystals
            x, y = r.randint(4, 11), r.randint(5, 10)
            px(im, x, y, WHITE)
            px(im, x - 1, y, ICE); px(im, x + 1, y, ICE)
            px(im, x, y - 1, ICE); px(im, x, y + 1, ICE)
        frames.append(im)
    return frames


def zap():
    """Lightning impact: a white-hot flash with forked sparks (4 frames)."""
    frames = []
    im = canvas()
    disc(im, 7.5, 7.5, 2.4, CYAN)
    disc(im, 7.5, 7.5, 1.5, WHITE)
    for d in range(3, 6):
        for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            px(im, round(7.5 + dx * d), round(7.5 + dy * d), WHITE if d < 5 else CYAN)
    frames.append(im)
    im = canvas()
    for k in range(5):  # forks: a zig-zag out from the centre
        ang = k * math.tau / 5 + 0.3
        x, y = 7.5, 7.5
        for t in range(5):
            jog = (1 if t % 2 else -1) * 0.7
            x += math.cos(ang) * 1.3 - math.sin(ang) * jog
            y += math.sin(ang) * 1.3 + math.cos(ang) * jog
            px(im, round(x), round(y), WHITE if t < 2 else (CYAN if t < 4 else SKY))
    disc(im, 7.5, 7.5, 1.2, WHITE)
    frames.append(im)
    im = canvas()
    for k in range(5):
        ang = k * math.tau / 5 + 0.6
        for t in (5, 6):
            px(im, round(7.5 + math.cos(ang) * t), round(7.5 + math.sin(ang) * t), CYAN if t == 5 else SKY)
    px(im, 7, 7, YELLOW)
    frames.append(im)
    im = canvas()
    for k in range(0, 5, 2):
        ang = k * math.tau / 5 + 0.9
        px(im, round(7.5 + math.cos(ang) * 7), round(7.5 + math.sin(ang) * 7), SKY)
    frames.append(im)
    return frames


# ---------------------------------------------------------------- choice cards (favors + blessings)
# A card is three stacked layers drawn at the same size (34x54: a 32x52 card plus a 1px glow margin):
#   CardBase   - outline, dark body, icon socket (drawn as is)
#   CardAccent - rim, socket ring, rivets, dividers in greys; tinted with the card's accent colour
#   CardHeader - the header band in greys; tinted with a darkened accent (darker for bright accents)
#   CardGlow   - a 1px halo outside the outline; tinted and faded in on hover
# The UI places text and pips by these art coordinates (ChoiceScreen.CardArt), so keep them in step.
CARD_W, CARD_H = 34, 54
CARD_BODY = hexc("312a2f")      # the original level-up card's body colour
CARD_SOCKET = NAVY
SOCKET_C = (16.5, 11.5)         # icon socket centre (pixel index coordinates)
SOCKET_R = 7.3                  # inner radius; the ring is the next 1.2 px


def grey(v, a=255):
    g = max(0, min(255, round(v * 255)))
    return (g, g, g, a)


def card_mask():
    """Card pixels: x 1..32, y 1..52, with 2px corners cut."""
    m = set()
    for y in range(1, CARD_H - 1):
        for x in range(1, CARD_W - 1):
            dx = min(x - 1, CARD_W - 2 - x)   # distance from the nearest side edge
            dy = min(y - 1, CARD_H - 2 - y)   # and from the nearest top/bottom edge
            if dx + dy >= 2:
                m.add((x, y))
    return m


def card_rings(mask):
    """Distance (in 4-neighbour steps) from the card edge for every mask pixel: 0 = outline."""
    dist = {}
    frontier = [p for p in mask if any((p[0] + dx, p[1] + dy) not in mask
                                       for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)))]
    for p in frontier:
        dist[p] = 0
    d = 0
    while frontier:
        d += 1
        nxt = []
        for (x, y) in frontier:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                q = (x + dx, y + dy)
                if q in mask and q not in dist:
                    dist[q] = d
                    nxt.append(q)
        frontier = nxt
    return dist


def card_layers():
    mask = card_mask()
    dist = card_rings(mask)
    base, accent, header, glow = (canvas(CARD_W, CARD_H) for _ in range(4))
    cx, cy = SOCKET_C

    for (x, y), d in dist.items():
        if d == 0:
            px(base, x, y, K)
        elif d == 1:                                  # bevelled rim: lit top-left, shaded bottom-right
            lit = y <= 2 or x <= 2
            px(accent, x, y, grey(0.95 if lit else 0.62))
        else:
            px(base, x, y, CARD_BODY)

    # Header: a darker band of the accent colour with faint diagonal stripes.
    for y in range(3, 21):
        for x in range(3, CARD_W - 3):
            v = 0.7 if y == 3 else (0.52 if (x + y) % 4 == 0 else 0.45)
            px(header, x, y, grey(v))
    for x in range(3, CARD_W - 3):
        px(accent, x, 21, grey(0.85))                 # header edge
        px(base, x, 22, K)                            # and its shadow on the body
    for (rx, ry) in ((4, 4), (CARD_W - 6, 4), (4, 18), (CARD_W - 6, 18)):   # rivets
        px(accent, rx, ry, grey(0.95)); px(accent, rx + 1, ry, grey(0.8))
        px(accent, rx, ry + 1, grey(0.8)); px(accent, rx + 1, ry + 1, grey(0.55))

    # Icon socket: a dark well with a dark lip, ringed in the accent colour.
    for y in range(CARD_H):
        for x in range(CARD_W):
            d = math.hypot(x - cx, y - cy)
            if d <= SOCKET_R:
                px(header, x, y, CLEAR)
                px(base, x, y, K if d > SOCKET_R - 1 else CARD_SOCKET)
            elif d <= SOCKET_R + 1.2:
                lit = (x - cx) + (y - cy) < 0
                px(accent, x, y, grey(1.0 if lit else 0.7))
            elif d <= SOCKET_R + 2.0 and 3 <= y <= 20:
                px(header, x, y, grey(0.3))           # shadow ring sinks the socket into the header
    # A faint glint inside the well, top-left.
    px(base, round(cx - 4), round(cy - 3), hexc("2d2b45"))
    px(base, round(cx - 3), round(cy - 4), hexc("2d2b45"))

    # Dotted divider above the footer pips.
    for x in range(5, CARD_W - 5):
        if x % 2 == 0:
            px(accent, x, 45, grey(0.6))

    # Glow: a halo just outside the outline.
    for y in range(CARD_H):
        for x in range(CARD_W):
            if (x, y) in mask:
                continue
            if any((x + dx, y + dy) in mask for dx in (-1, 0, 1) for dy in (-1, 0, 1)):
                px(glow, x, y, WHITE)
    return base, accent, header, glow


def card_pips():
    """Level pips, 4x4: [empty, full]. Full is drawn in greys and tinted in the UI."""
    empty = canvas(4, 4)
    rect(empty, 0, 0, 3, 3, K)
    rect(empty, 1, 1, 2, 2, hexc("4a3f4c"))
    full = canvas(4, 4)
    rect(full, 0, 0, 3, 3, K)
    px(full, 1, 1, WHITE); px(full, 2, 1, grey(0.85)); px(full, 1, 2, grey(0.85)); px(full, 2, 2, grey(0.7))
    return [empty, full]


def badge_new():
    """A small gold "NEW" tag pinned to a card's corner."""
    glyphs = {
        "N": ["X..X", "XX.X", "X.XX", "X..X", "X..X"],
        "E": ["XXX", "X..", "XX.", "X..", "XXX"],
        "W": ["X...X", "X...X", "X.X.X", "X.X.X", ".X.X."],
    }
    im = canvas(18, 9)
    rect(im, 1, 1, 16, 7, YELLOW)
    rect(im, 1, 7, 16, 7, MUSTARD)                    # bottom shade
    x = 2
    for ch in "NEW":
        rows = glyphs[ch]
        for gy, row in enumerate(rows):
            for gx, c in enumerate(row):
                if c == "X":
                    px(im, x + gx, 2 + gy, K)
        x += len(rows[0]) + 1
    return [outline(im, K)]


# ---------------------------------------------------------------- card rarity (Phase 7c)
# Rare and Epic cards lay a pre-coloured rim over the tinted accent rim (so the element colour
# still shows in the header and socket), a corner badge with the rarity word, and Epic cards a
# shine that sweeps across the card now and then.
RARE_LIT, RARE_SHADE, RARE_GEM = ICE, SKY, BLUE
EPIC_LIT, EPIC_SHADE, EPIC_INNER, EPIC_INNER_D = YELLOW, MUSTARD, hexc("d77bba"), VIOLET
CARD_SHINE_FRAMES = 12


def card_rims():
    """[Card_RimRare, Card_RimEpic], 34x54, drawn untinted over the accent layer."""
    dist = card_rings(card_mask())
    rare, epic = canvas(CARD_W, CARD_H), canvas(CARD_W, CARD_H)
    for (x, y), d in dist.items():
        lit = y <= 2 or x <= 2
        if d == 1:
            px(rare, x, y, RARE_LIT if lit else RARE_SHADE)
            px(epic, x, y, EPIC_LIT if lit else EPIC_SHADE)
        elif d == 2:                                  # Epic: a second, purple ring inside the gold
            px(epic, x, y, EPIC_INNER if (y <= 3 or x <= 3) else EPIC_INNER_D)

    rivets = ((4, 4), (CARD_W - 6, 4), (4, 18), (CARD_W - 6, 18))
    for (rx, ry) in rivets:                           # rivets become gems
        px(rare, rx, ry, WHITE); px(rare, rx + 1, ry, RARE_LIT)
        px(rare, rx, ry + 1, RARE_SHADE); px(rare, rx + 1, ry + 1, RARE_GEM)
        px(epic, rx, ry, WHITE); px(epic, rx + 1, ry, EPIC_INNER)
        px(epic, rx, ry + 1, EPIC_INNER); px(epic, rx + 1, ry + 1, EPIC_INNER_D)

    # Header edge in the rarity colour.
    for x in range(3, CARD_W - 3):
        px(rare, x, 21, RARE_LIT if x % 2 else RARE_SHADE)
        px(epic, x, 21, EPIC_LIT if x % 2 else EPIC_SHADE)

    # Epic: little gold studs halfway down each side and at the bottom corners.
    for (sx, sy) in ((1, 26), (CARD_W - 2, 26), (3, CARD_H - 4), (CARD_W - 4, CARD_H - 4)):
        px(epic, sx, sy, EPIC_LIT)
        px(epic, sx, sy + 1, EPIC_SHADE)
    return [rare, epic]


def card_shine():
    """Frames of a diagonal glint crossing the card (Epic). Alpha only; drawn in white."""
    mask = card_mask()
    dist = card_rings(mask)
    frames = []
    span = CARD_W + CARD_H + 8
    for f in range(CARD_SHINE_FRAMES):
        im = canvas(CARD_W, CARD_H)
        s = -6 + f * span / (CARD_SHINE_FRAMES - 1)
        for (x, y) in mask:
            if dist[(x, y)] == 0:
                continue                              # keep the outline dark
            t = (x * 0.6 + y) - s * 0.82              # a slanted band
            if 0 <= t < 2:
                px(im, x, y, (255, 255, 255, 110))
            elif -2 <= t < 0 or 2 <= t < 3:
                px(im, x, y, (255, 255, 255, 45))
        frames.append(im)
    return frames


BADGE_GLYPHS = {
    "R": ["XX.", "X.X", "XX.", "X.X", "X.X"],
    "A": [".X.", "X.X", "XXX", "X.X", "X.X"],
    "E": ["XXX", "X..", "XX.", "X..", "XXX"],
    "P": ["XX.", "X.X", "XX.", "X..", "X.."],
    "I": ["XXX", ".X.", ".X.", ".X.", "XXX"],
    "C": [".XX", "X..", "X..", "X..", ".XX"],
    "V": ["X.X", "X.X", "X.X", "X.X", ".X."],
    "O": [".X.", "X.X", "X.X", "X.X", ".X."],
    "L": ["X..", "X..", "X..", "X..", "XXX"],
    "G": [".XX", "X..", "X.X", "X.X", ".XX"],
    "N": ["X..X", "XX.X", "X.XX", "X..X", "X..X"],
    "D": ["XX.", "X.X", "X.X", "X.X", "XX."],
}
RARITY_BADGE_W = 19


def rarity_badge(word, fill, shade, ink, width=RARITY_BADGE_W):
    """A tag like badge_new, centred on a width x 9 canvas."""
    text_w = sum(len(BADGE_GLYPHS[ch][0]) for ch in word) + len(word) - 1
    w = text_w + 4
    x0 = (width - w) // 2
    im = canvas(width, 9)
    rect(im, x0 + 1, 1, x0 + w - 2, 7, fill)
    rect(im, x0 + 1, 7, x0 + w - 2, 7, shade)
    x = x0 + 2
    for ch in word:
        rows = BADGE_GLYPHS[ch]
        for gy, row in enumerate(rows):
            for gx, c in enumerate(row):
                if c == "X":
                    px(im, x + gx, 2 + gy, ink)
        x += len(rows[0]) + 1
    return outline(im, K)


def rarity_badges():
    return [rarity_badge("RARE", SKY, BLUE, K), rarity_badge("EPIC", VIOLET, PLUM, YELLOW)]


def poly(im, pts, c):
    """Fill a polygon (pixel centres inside, even-odd rule)."""
    for y in range(im.height):
        for x in range(im.width):
            inside = False
            j = len(pts) - 1
            for i in range(len(pts)):
                (xi, yi), (xj, yj) = pts[i], pts[j]
                if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
                    inside = not inside
                j = i
            if inside:
                px(im, x, y, c)


def icon_canvas():
    return canvas(12, 12)


def shade_bottom(im, dark):
    """Repaint the lowest pixel of every column of a shape with a darker shade."""
    src = im.copy()
    for x in range(im.width):
        for y in range(im.height - 1, -1, -1):
            if src.getpixel((x, y))[3]:
                px(im, x, y, dark)
                break


def mini_ball(im, cx, cy, r):
    disc(im, cx, cy, r, WHITE)
    disc(im, cx + 0.5, cy + 0.6, r * 0.75, BALL_D)
    disc(im, cx - 0.3, cy - 0.3, r * 0.6, WHITE)


def icons_cards():
    """12x12 card icons. Returns (names, frames)."""
    out = []

    im = icon_canvas()                                # Power Drive: a bold arrow up and to the right
    for o in (0, 1):
        line(im, 2 + o, 9, 7 + o, 4, ORANGE)
        line(im, 2, 9 - o, 7, 4 - o, ORANGE)
    poly(im, [(4.5, 1.5), (10.5, 1.5), (10.5, 7.5)], ORANGE)
    line(im, 5, 2, 9, 2, YELLOW); px(im, 9, 3, YELLOW)
    out.append(("Icon_PowerDrive", outline(im)))

    im = icon_canvas()                                # Tough Shell: a shield with a heart
    poly(im, [(1.5, 1.5), (10.5, 1.5), (10.5, 6.0), (6.0, 11.0), (1.5, 6.0)], GREY)
    poly(im, [(2.5, 2.5), (9.5, 2.5), (9.5, 5.8), (6.0, 9.6), (2.5, 5.8)], GREY_L)
    heart = ascii_img([".R.R.", "RRRRR", ".RRR.", "..R.."], {"R": RED}, w=12, h=12, ox=3, oy=3)
    im.alpha_composite(heart)
    px(im, 4, 3, PINK)
    out.append(("Icon_ToughShell", outline(im)))

    im = icon_canvas()                                # Rubber Core: a ball springing off a wall
    rect(im, 1, 1, 2, 10, BLUE); rect(im, 1, 1, 1, 10, SKY)
    for (x, y) in ((4, 3), (5, 5), (4, 8)):
        px(im, x, y, SKY)
    mini_ball(im, 7.5, 6.0, 2.4)
    out.append(("Icon_RubberCore", outline(im)))

    im = icon_canvas()                                # On The Move: a ball with speed lines
    mini_ball(im, 7.5, 5.5, 2.6)
    line(im, 1, 4, 3, 4, LIME); line(im, 1, 6, 4, 6, GREEN); line(im, 2, 8, 4, 8, LIME)
    out.append(("Icon_OnTheMove", outline(im)))

    im = icon_canvas()                                # Water Break: a drop
    disc(im, 5.5, 7.0, 3.4, SKY)
    poly(im, [(5.5, 0.5), (8.6, 6.0), (2.4, 6.0)], SKY)
    disc(im, 6.2, 7.6, 2.0, CYAN)
    px(im, 4, 6, ICE); px(im, 4, 7, WHITE)
    out.append(("Icon_WaterBreak", outline(im)))

    im = icon_canvas()                                # Fire Explosion: a burst
    for a in range(8):
        ang = a * math.pi / 4 + 0.2
        line(im, 5.5, 5.5, 5.5 + math.cos(ang) * 5, 5.5 + math.sin(ang) * 5, ORANGE if a % 2 else RED)
    disc(im, 5.5, 5.5, 3.2, ORANGE)
    disc(im, 5.2, 5.2, 2.2, YELLOW)
    disc(im, 5.0, 5.0, 1.0, WHITE)
    out.append(("Icon_FireExplosion", outline(im)))

    im = icon_canvas()                                # Infernal Spinner: a ball with orbiting embers
    for k in range(12):
        ang = k * math.tau / 12
        if k % 3 == 1:
            px(im, round(5.5 + math.cos(ang) * 4.6), round(5.5 + math.sin(ang) * 4.6), RED_D)
    mini_ball(im, 5.5, 5.5, 2.0)
    for ang in (-0.6, -0.6 + math.pi):
        ex, ey = 5.5 + math.cos(ang) * 4.4, 5.5 + math.sin(ang) * 4.4
        disc(im, ex, ey, 1.4, ORANGE)
        px(im, round(ex - 0.4), round(ey - 0.4), YELLOW)
    out.append(("Icon_InfernalSpinner", outline(im)))

    im = icon_canvas()                                # Ice Nova: a snowflake
    for a in range(3):
        ang = a * math.pi / 3 + math.pi / 2
        dx, dy = math.cos(ang) * 4.6, math.sin(ang) * 4.6
        line(im, 5.5 - dx, 5.5 - dy, 5.5 + dx, 5.5 + dy, ICE)
        for s in (-1, 1):                             # little branches near the tips
            bx, by = 5.5 + s * dx * 0.7, 5.5 + s * dy * 0.7
            px(im, round(bx + dy * 0.25), round(by - dx * 0.25), CYAN)
            px(im, round(bx - dy * 0.25), round(by + dx * 0.25), CYAN)
    disc(im, 5.5, 5.5, 1.2, WHITE)
    out.append(("Icon_IceNova", outline(im)))

    im = icon_canvas()                                # Frost Trail: a ball leaving frost crystals
    for (x, y, big) in ((2, 9, True), (5, 7, False), (1, 5, False)):
        px(im, x, y, WHITE)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            px(im, x + dx, y + dy, CYAN if big else ICE)
    mini_ball(im, 7.6, 4.0, 2.5)
    out.append(("Icon_FrostTrail", outline(im)))

    im = icon_canvas()                                # Chain Lightning: a forked bolt
    poly(im, [(6.5, 0.5), (2.5, 6.5), (5.5, 6.5), (3.5, 11.5), (9.5, 4.5), (6.5, 4.5), (8.5, 0.5)], YELLOW)
    line(im, 6, 2, 4, 5, WHITE)
    line(im, 8, 6, 10, 8, CYAN); px(im, 10, 9, CYAN)
    out.append(("Icon_ChainLightning", outline(im)))

    im = icon_canvas()                                # Thunder Strike: a cloud and a bolt
    poly(im, [(5.5, 4.5), (3.5, 8.5), (5.5, 8.5), (4.5, 11.5), (8.0, 6.5), (6.0, 6.5), (7.0, 4.5)], YELLOW)
    disc(im, 3.0, 3.2, 2.1, GREY_L); disc(im, 6.0, 2.6, 2.6, GREY_L); disc(im, 8.8, 3.6, 2.0, GREY_L)
    rect(im, 2, 4, 9, 5, GREY_L)
    line(im, 2, 5, 9, 5, GREY)
    px(im, 5, 1, WHITE); px(im, 6, 1, WHITE)
    out.append(("Icon_ThunderStrike", outline(im)))

    im = ascii_img([".RR.RR..", "RPRRRRR.", "RPRRRRR.", ".RRRRR..", "..RRR...", "...R...."],
                   {"R": RED, "P": PINK}, w=12, h=12, ox=1, oy=2)     # Second Wind: a heart and a plus
    rect(im, 8, 6, 8, 10, WHITE); rect(im, 6, 8, 10, 8, WHITE)
    out.append(("Icon_SecondWind", outline(im)))

    im = icon_canvas()                                # Call It A Round: the hole flag
    ellipse(im, 4.5, 10.0, 3.0, 1.0, GREY_DD)
    line(im, 3, 1, 3, 10, WHITE)
    rect(im, 4, 1, 9, 5, RED); rect(im, 4, 1, 9, 1, PINK); rect(im, 4, 5, 9, 5, RED_D)
    out.append(("Icon_Finish", outline(im)))

    im = icon_canvas()                                # Bonus Holes: a gold star
    pts = []
    for k in range(10):
        ang = -math.pi / 2 + k * math.pi / 5
        r = 5.6 if k % 2 == 0 else 2.4
        pts.append((5.5 + math.cos(ang) * r, 6.0 + math.sin(ang) * r))
    poly(im, pts, YELLOW)
    shade_bottom(im, MUSTARD)
    px(im, 5, 3, WHITE)
    out.append(("Icon_Bonus", outline(im)))

    # ---- favors added with the Holy / Weapon update
    im = icon_canvas()                                # Thick Skin: a knight's helmet
    disc(im, 5.5, 5.5, 4.2, GREY_L)                   # dome
    rect(im, 2, 5, 9, 10, GREY_L)
    rect(im, 2, 9, 9, 10, GREY)
    px(im, 3, 3, WHITE); px(im, 4, 2, WHITE); px(im, 3, 4, WHITE)
    rect(im, 2, 6, 9, 6, K)                           # visor slit
    rect(im, 5, 7, 6, 10, GREY)                       # nose guard
    rect(im, 5, 0, 6, 1, RED)                         # plume
    out.append(("Icon_ThickSkin", outline(im)))

    im = icon_canvas()                                # Smooth Roll: a ball on a long, smooth line
    for x in range(1, 11):
        px(im, x, 9, LIME if x % 3 else GREEN)
    for x in (1, 3, 5):
        px(im, x, 6, GREY_L)
    mini_ball(im, 8.0, 6.0, 2.5)
    out.append(("Icon_SmoothRoll", outline(im)))

    im = icon_canvas()                                # Sponsor Deal: a stack of gold coins
    for i, y in enumerate((8.5, 6.5, 4.5)):
        ellipse(im, 5.5 + (i % 2) * 0.6, y, 4.2, 1.6, MUSTARD)
        ellipse(im, 5.5 + (i % 2) * 0.6, y - 0.6, 4.2, 1.4, YELLOW)
    px(im, 4, 3, WHITE); px(im, 5, 3, WHITE)
    out.append(("Icon_SponsorDeal", outline(im)))

    im = icon_canvas()                                # Quick Study: an open book
    poly(im, [(0.5, 3.0), (5.5, 2.0), (5.5, 10.0), (0.5, 10.5)], WHITE)
    poly(im, [(6.5, 2.0), (11.5, 3.0), (11.5, 10.5), (6.5, 10.0)], ICE)
    rect(im, 5, 2, 6, 10, BROWN)
    for y in (4, 6, 8):
        line(im, 2, y, 4, y, GREY_L); line(im, 8, y, 10, y, GREY_L)
    out.append(("Icon_QuickStudy", outline(im)))

    # ---- Holy blessings
    im = icon_canvas()                                # Halo Ward: a halo over the ball
    for x in range(12):
        for y in range(12):
            d = ((x - 5.5) / 4.6) ** 2 + ((y - 2.5) / 1.7) ** 2
            if 0.45 <= d <= 1.0:
                px(im, x, y, YELLOW if y <= 2 else SKIN)
    mini_ball(im, 5.5, 7.5, 2.8)
    out.append(("Icon_HaloWard", outline(im)))

    im = icon_canvas()                                # Sanctuary: a glowing circle with a beam of light
    for x in range(12):
        for y in range(12):
            d = ((x - 5.5) / 5.2) ** 2 + ((y - 8.5) / 2.2) ** 2
            if 0.5 <= d <= 1.0:
                px(im, x, y, YELLOW)
            elif d < 0.5:
                px(im, x, y, SKIN)
    rect(im, 5, 0, 6, 8, WHITE)
    rect(im, 3, 2, 8, 3, WHITE)                       # a cross in the light
    out.append(("Icon_Sanctuary", outline(im)))

    # ---- Weapon blessings
    im = icon_canvas()                                # Boomerang
    for o in (0, 1):
        line(im, 1 + o, 2, 5 + o, 9, TAN)
        line(im, 5, 9 - o, 10, 3 - o, TAN)
    line(im, 1, 2, 5, 9, SKIN)
    line(im, 5, 10, 10, 4, BROWN)
    out.append(("Icon_Boomerang", outline(im)))

    im = icon_canvas()                                # Flying Sword
    line(im, 3, 8, 10, 1, GREY_L)
    line(im, 4, 8, 10, 2, WHITE)
    line(im, 2, 6, 5, 9, YELLOW)                      # crossguard
    line(im, 1, 10, 3, 8, BROWN)                      # grip
    px(im, 0, 11, YELLOW)
    out.append(("Icon_FlyingSword", outline(im)))

    im = icon_canvas()                                # Shuriken
    poly(im, [(5.5, 0.0), (7.0, 4.0), (11.0, 5.5), (7.0, 7.0), (5.5, 11.0), (4.0, 7.0), (0.0, 5.5), (4.0, 4.0)], GREY_L)
    poly(im, [(5.5, 0.0), (7.0, 4.0), (5.5, 5.5), (4.0, 4.0)], WHITE)
    px(im, 5, 5, K); px(im, 6, 5, K); px(im, 5, 6, K); px(im, 6, 6, K)
    out.append(("Icon_Shuriken", outline(im)))

    # ---- AoE projectile blessings
    im = icon_canvas()                                # Fireball: a fireball streaking down-left
    for t in range(5):
        disc(im, 3.0 + t * 0.9, 8.5 - t * 0.9, 0.6 + t * 0.35, RED if t < 2 else ORANGE)
    disc(im, 7.2, 4.4, 3.0, RED)
    disc(im, 7.5, 4.1, 2.2, ORANGE)
    disc(im, 7.8, 3.8, 1.2, YELLOW)
    px(im, 8, 3, WHITE)
    out.append(("Icon_Fireball", outline(im)))

    im = icon_canvas()                                # Ice Shards: icicles bursting outwards
    for a in range(6):
        ang = a * math.tau / 6 + 0.25
        line(im, 5.5 + math.cos(ang) * 1.6, 5.5 + math.sin(ang) * 1.6,
             5.5 + math.cos(ang) * 5.4, 5.5 + math.sin(ang) * 5.4, ICE if a % 2 else CYAN)
    disc(im, 5.5, 5.5, 1.6, WHITE)
    out.append(("Icon_IceShards", outline(im)))

    im = icon_canvas()                                # Ball Lightning: a crackling orb
    disc(im, 5.5, 5.5, 3.6, BLUE)
    disc(im, 5.5, 5.5, 2.7, CYAN)
    disc(im, 5.2, 5.2, 1.5, ICE)
    px(im, 4, 4, WHITE); px(im, 5, 4, WHITE)
    for (x, y) in ((0, 1), (1, 2), (10, 9), (11, 10), (10, 1), (1, 10)):
        px(im, x, y, YELLOW)
    out.append(("Icon_BallLightning", outline(im)))

    # ---- counterpart blessings
    im = icon_canvas()                                # Fire Trail: a ball leaving flames
    for (x, h) in ((1, 3), (3, 4), (5, 2)):
        line(im, x, 10, x, 10 - h, ORANGE)
        px(im, x, 10, RED); px(im, x, 10 - h, YELLOW)
    mini_ball(im, 8.0, 4.0, 2.5)
    out.append(("Icon_FireTrail", outline(im)))

    im = icon_canvas()                                # Static Trail: a ball leaving sparks
    for (x, y) in ((1, 9), (3, 8), (5, 9), (2, 6)):
        px(im, x, y, YELLOW)
    line(im, 0, 10, 2, 8, CYAN); line(im, 2, 8, 4, 10, CYAN); line(im, 4, 10, 6, 8, CYAN)
    mini_ball(im, 8.0, 4.0, 2.5)
    out.append(("Icon_StaticTrail", outline(im)))

    im = icon_canvas()                                # Frost Orbit: a ball with circling crystals
    for k in range(12):
        ang = k * math.tau / 12
        if k % 3 == 1:
            px(im, round(5.5 + math.cos(ang) * 4.6), round(5.5 + math.sin(ang) * 4.6), BLUE_D)
    mini_ball(im, 5.5, 5.5, 2.0)
    for ang in (-0.6, -0.6 + math.pi):
        ex, ey = 5.5 + math.cos(ang) * 4.4, 5.5 + math.sin(ang) * 4.4
        poly(im, [(ex, ey - 1.8), (ex + 1.1, ey), (ex, ey + 1.8), (ex - 1.1, ey)], CYAN)
        px(im, round(ex), round(ey - 0.5), WHITE)
    out.append(("Icon_FrostOrbit", outline(im)))

    im = icon_canvas()                                # Whirling Blades: blades sweeping round a ball
    for k in range(16):                               # a motion arc
        ang = k * math.tau / 16
        if k % 2 == 0:
            px(im, round(5.5 + math.cos(ang) * 5.0), round(5.5 + math.sin(ang) * 5.0), GREY)
    mini_ball(im, 5.5, 5.5, 2.0)
    for ang in (0.4, 0.4 + math.pi):
        bx, by = 5.5 + math.cos(ang) * 4.4, 5.5 + math.sin(ang) * 4.4
        tx, ty = -math.sin(ang), math.cos(ang)
        line(im, bx - tx * 1.8, by - ty * 1.8, bx + tx * 1.8, by + ty * 1.8, GREY_L)
        px(im, round(bx + tx * 1.8), round(by + ty * 1.8), WHITE)
    out.append(("Icon_WhirlingBlades", outline(im)))

    im = icon_canvas()                                # Smite: a pillar of light on the ground
    ellipse(im, 5.5, 10.0, 4.6, 1.4, SKIN)
    rect(im, 3, 0, 8, 9, YELLOW)
    rect(im, 4, 0, 7, 10, WHITE)
    px(im, 1, 4, YELLOW); px(im, 10, 6, YELLOW); px(im, 0, 8, SKIN); px(im, 11, 2, SKIN)
    out.append(("Icon_Smite", outline(im)))

    im = icon_canvas()                                # Blizzard: a snow cloud with flakes blowing down
    disc(im, 3.0, 3.4, 2.1, ICE); disc(im, 6.0, 2.8, 2.6, ICE); disc(im, 8.8, 3.8, 2.0, ICE)
    rect(im, 2, 4, 9, 5, ICE)
    line(im, 2, 5, 9, 5, CYAN)
    px(im, 5, 1, WHITE); px(im, 6, 1, WHITE)
    for (x, y) in ((2, 8), (5, 7), (8, 8), (3, 11), (7, 10), (10, 10)):
        px(im, x, y, WHITE)
    out.append(("Icon_Blizzard", outline(im)))

    im = icon_canvas()                                # Combustion: a skull bursting into flame
    for a in range(8):
        ang = a * math.pi / 4 + 0.2
        line(im, 5.5, 6.0, 5.5 + math.cos(ang) * 5.2, 6.0 + math.sin(ang) * 5.2, ORANGE if a % 2 else RED)
    disc(im, 5.5, 5.5, 3.2, WHITE)
    rect(im, 4, 7, 7, 9, WHITE)
    px(im, 4, 5, K); px(im, 7, 5, K); px(im, 4, 4, K); px(im, 7, 4, K)
    px(im, 5, 9, GREY_L); px(im, 6, 9, GREY_L)
    out.append(("Icon_Combustion", outline(im)))

    im = icon_canvas()                                # Lucky Tee: a four-leaf clover sitting on a tee
    poly(im, [(3.5, 6.5), (8.5, 6.5), (6.5, 8.5), (5.5, 8.5)], TAN)
    rect(im, 5, 8, 6, 11, TAN); px(im, 6, 9, BROWN); px(im, 6, 10, BROWN); px(im, 6, 11, BROWN)
    line(im, 4, 7, 8, 7, BROWN)
    for (lx, ly) in ((4.3, 2.3), (7.7, 2.3), (4.3, 5.0), (7.7, 5.0)):
        disc(im, lx, ly, 1.6, GREEN)
    for (lx, ly) in ((4, 2), (7, 2), (4, 4), (7, 4)):
        px(im, lx, ly, LIME)
    px(im, 6, 3, OLIVE); px(im, 5, 4, OLIVE)
    out.append(("Icon_LuckyTee", outline(im)))

    im = icon_canvas()                                # Fore!: a megaphone shouting
    poly(im, [(1.5, 4.5), (6.5, 1.0), (6.5, 10.5), (1.5, 7.5)], GREEN)
    line(im, 6, 1, 6, 10, LIME)
    rect(im, 1, 5, 2, 7, WHITE)
    rect(im, 3, 8, 4, 10, GREY_L)
    line(im, 8, 4, 10, 2, YELLOW); line(im, 8, 6, 11, 6, YELLOW); line(im, 8, 8, 10, 10, YELLOW)
    out.append(("Icon_Fore", outline(im)))

    im = icon_canvas()                                # Eagle Eye: a sharp eye with a flag in its pupil
    poly(im, [(0.0, 6.0), (3.0, 2.8), (8.0, 2.8), (11.5, 6.0), (8.0, 9.4), (3.0, 9.4)], WHITE)
    disc(im, 5.5, 6.0, 2.6, GREEN)
    disc(im, 5.5, 6.0, 1.5, K)
    px(im, 5, 5, WHITE)
    line(im, 1, 3, 5, 1, BROWN); line(im, 5, 1, 10, 2, BROWN)
    out.append(("Icon_EagleEye", outline(im)))

    im = icon_canvas()                                # Sweet Spot: dead centre of a target
    disc(im, 5.5, 5.5, 4.9, GREEN)
    disc(im, 5.5, 5.5, 3.6, WHITE)
    disc(im, 5.5, 5.5, 2.3, GREEN)
    disc(im, 5.5, 5.5, 1.1, YELLOW)
    line(im, 10, 0, 10, 2, YELLOW); line(im, 9, 1, 11, 1, YELLOW); px(im, 10, 1, WHITE)
    out.append(("Icon_SweetSpot", outline(im)))

    im = icon_canvas()                                # Cold Snap: icicles hanging off a wall
    rect(im, 0, 0, 11, 2, GREY)
    line(im, 0, 2, 11, 2, WHITE)
    for (x, y) in ((2, 8), (6, 11), (9, 7)):
        poly(im, [(x - 1.5, 3), (x + 1.5, 3), (x, y)], CYAN)
        line(im, x, 3, x, y - 3, WHITE)
    out.append(("Icon_ColdSnap", outline(im)))

    im = icon_canvas()                                # Frostbite: a block of ice cracking apart
    for (x, y) in ((1, 1), (10, 1), (1, 10), (10, 10)):
        line(im, x, y, x + (1 if x < 5 else -1), y + (1 if y < 5 else -1), ICE)
    rect(im, 3, 3, 8, 8, CYAN)
    line(im, 3, 3, 8, 3, WHITE); line(im, 3, 3, 3, 8, ICE)
    line(im, 6, 3, 5, 5, BLUE_D); line(im, 5, 5, 7, 6, BLUE_D); line(im, 7, 6, 5, 8, BLUE_D)
    out.append(("Icon_Frostbite", outline(im)))

    im = icon_canvas()                                # Tesla Coil: two nodes with a beam through the ball
    line(im, 1, 9, 3, 6, CYAN); line(im, 3, 6, 4, 8, CYAN)
    line(im, 7, 3, 8, 5, CYAN); line(im, 8, 5, 10, 2, CYAN)
    mini_ball(im, 5.5, 5.5, 2.0)
    disc(im, 1.0, 9.5, 1.3, YELLOW); disc(im, 10.0, 1.5, 1.3, YELLOW)
    px(im, 1, 9, WHITE); px(im, 10, 1, WHITE)
    out.append(("Icon_TeslaCoil", outline(im)))

    im = icon_canvas()                                # Overcharge: a ball with a bolt on it, sparking
    mini_ball(im, 5.5, 5.5, 3.6)
    bolt = [(7, 1), (6, 2), (7, 2), (5, 3), (6, 3), (4, 4), (5, 4), (4, 5), (5, 5), (6, 5), (7, 5),
            (6, 6), (7, 6), (5, 7), (6, 7), (5, 8), (4, 9)]
    for (x, y) in bolt:
        for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            px(im, x + dx, y + dy, NAVY)
    for (x, y) in bolt:
        px(im, x, y, YELLOW)
    for (x, y) in ((0, 2), (1, 10), (11, 1), (11, 8)):
        px(im, x, y, CYAN)
    out.append(("Icon_Overcharge", outline(im)))

    im = icon_canvas()                                # Guardian Angel: a winged spirit under a halo
    line(im, 4, 1, 7, 1, YELLOW)
    for (x, y0, y1) in ((0, 4, 5), (1, 3, 7), (2, 4, 8), (3, 5, 8)):
        line(im, x, y0, x, y1, ICE); line(im, 11 - x, y0, 11 - x, y1, ICE)
        px(im, x, y0, WHITE); px(im, 11 - x, y0, WHITE)
    disc(im, 5.5, 5.0, 2.6, SKIN)
    poly(im, [(3.5, 7), (7.5, 7), (6.5, 10.5), (4.5, 10.5)], WHITE)
    px(im, 4, 5, K); px(im, 7, 5, K)
    out.append(("Icon_GuardianAngel", outline(im)))

    im = icon_canvas()                                # Caltrops: one four-spiked steel star
    for (x, y, c) in ((8, 10, GREY), (10, 9, GREY_L), (1, 9, GREY_L), (5, 1, WHITE)):
        line(im, 5, 6, x, y, c); line(im, 6, 6, x, y, GREY_L if c == WHITE else c)
    px(im, 5, 6, WHITE)
    out.append(("Icon_Caltrops", outline(im)))

    # ---- Void blessings
    im = icon_canvas()                                # Gravity Well: a spiral winding inwards
    for t in range(60):
        r, ang = 5.3 - t * 0.085, t * 0.21
        x, y = round(5.5 + math.cos(ang) * r), round(5.5 + math.sin(ang) * r)
        px(im, x, y, WHITE if t > 48 else (EVO_PINK if t > 26 else VIOLET_L))
    out.append(("Icon_GravityWell", outline(im)))

    im = icon_canvas()                                # Hex: a slit-pupilled eye
    poly(im, [(0, 5.5), (5.5, 1.5), (11, 5.5), (5.5, 9.5)], VIOLET_L)
    disc(im, 5.5, 5.5, 2.4, WHITE)
    rect(im, 5, 4, 6, 7, VIOLET)
    for x in (2, 9):
        px(im, x, 1, EVO_PINK); px(im, x, 10, EVO_PINK)
    out.append(("Icon_Hex", outline(im)))

    im = icon_canvas()                                # Wormhole: the ball popping out of a portal
    ellipse(im, 3.5, 5.5, 3.2, 5.3, VIOLET_L)
    ellipse(im, 3.5, 5.5, 2.0, 4.0, NAVY)
    mini_ball(im, 8.0, 5.5, 2.6)
    line(im, 3, 4, 4, 4, EVO_PINK); line(im, 2, 7, 4, 7, EVO_PINK)
    out.append(("Icon_Wormhole", outline(im)))

    im = icon_canvas()                                # Black Hole: a dark core with a bright band across it
    disc(im, 5.5, 5.5, 4.6, VIOLET_L)
    disc(im, 5.5, 5.5, 3.4, BLACK)
    line(im, 0, 7, 11, 4, EVO_PINK); line(im, 2, 7, 9, 5, WHITE)
    out.append(("Icon_BlackHole", outline(im)))

    names = [n for n, _ in out]
    return names, [f for _, f in out]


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
                 "Fore", "EagleEye", "SweetSpot"]
EVO_PINK = hexc("d77bba")
EVO_PRISM = [EVO_PINK, SKY, CYAN, LIME, YELLOW, ORANGE]


def card_rim_evolved():
    """Card_RimEvolved, 34x54: diagonal bands of colour round the rim, a white inner sparkle ring."""
    dist = card_rings(card_mask())
    im = canvas(CARD_W, CARD_H)
    for (x, y), d in dist.items():
        if d == 1:
            px(im, x, y, EVO_PRISM[((x + y) // 4) % len(EVO_PRISM)])
        elif d == 2 and (x + y) % 6 == 0:
            px(im, x, y, WHITE)
    for (rx, ry) in ((4, 4), (CARD_W - 6, 4), (4, 18), (CARD_W - 6, 18)):   # rivets become stars
        px(im, rx, ry, WHITE); px(im, rx + 1, ry, YELLOW)
        px(im, rx, ry + 1, EVO_PINK); px(im, rx + 1, ry + 1, WHITE)
    for x in range(3, CARD_W - 3):                                           # header edge
        px(im, x, 21, EVO_PRISM[(x // 3) % len(EVO_PRISM)])
    return im


def badge_evolved():
    return rarity_badge("EVO", EVO_PINK, VIOLET, WHITE)


# ---------------------------------------------------------------- a run that grows (Phase 14b)
def card_rim_legendary():
    """Card_RimLegendary, 34x54: a solid gold frame two pixels deep, with red gems and a crown on the header edge."""
    dist = card_rings(card_mask())
    im = canvas(CARD_W, CARD_H)
    for (x, y), d in dist.items():
        lit = y <= 3 or x <= 3
        if d == 1:
            px(im, x, y, WHITE if (x + y) % 9 == 0 else YELLOW)
        elif d == 2:
            px(im, x, y, TAN if lit else MUSTARD)
    for (rx, ry) in ((4, 4), (CARD_W - 6, 4), (4, 18), (CARD_W - 6, 18), (4, CARD_H - 6), (CARD_W - 6, CARD_H - 6)):
        rect(im, rx, ry, rx + 1, ry + 1, RED)
        px(im, rx, ry, PINK)
    for x in range(4, CARD_W - 4):
        px(im, x, 21, YELLOW if x % 2 else ORANGE)
    return im


def badge_legendary():
    return rarity_badge("LEGEND", YELLOW, ORANGE, RED_D, width=30)


def legendary_icons():
    """12x12 icons for the six legendary blessings, named after their assets."""
    out = []

    def add(name, im):
        out.append(("Icon_" + name, outline(im)))

    im = icon_canvas()                                # Eternal Flame: a tall flame in a gold bowl
    poly(im, [(5.5, 0.0), (9.0, 4.5), (8.5, 8.0), (2.5, 8.0), (2.0, 4.8), (4.0, 3.6)], RED)
    poly(im, [(5.7, 2.6), (7.9, 5.6), (7.4, 8.0), (3.6, 8.0), (3.6, 5.6)], ORANGE)
    poly(im, [(5.6, 4.8), (7.0, 7.0), (6.4, 8.2), (4.6, 8.2), (4.4, 6.8)], YELLOW)
    line(im, 1, 8, 10, 8, YELLOW); line(im, 2, 9, 9, 9, TAN); line(im, 4, 10, 7, 10, MUSTARD)
    add("EternalFlame", im)

    im = icon_canvas()                                # Absolute Zero: a snowflake round a zero
    for (x0, y0, x1, y1) in ((5, 0, 5, 11), (6, 0, 6, 11), (0, 5, 11, 5), (0, 6, 11, 6), (1, 1, 10, 10), (10, 1, 1, 10)):
        line(im, x0, y0, x1, y1, CYAN)
    disc(im, 5.5, 5.5, 3.4, WHITE)
    rect(im, 5, 4, 6, 7, BLUE_D)
    add("AbsoluteZero", im)

    im = icon_canvas()                                # Thunderhead: a storm cloud with three bolts
    disc(im, 3.4, 4.2, 2.6, GREY); disc(im, 7.4, 3.4, 3.2, GREY_L)
    rect(im, 1, 4, 10, 6, GREY); line(im, 1, 6, 10, 6, GREY_D)
    for x, y in ((2, 7), (5, 8), (9, 7)):
        px(im, x, y, YELLOW); px(im, x - 1, y + 1, YELLOW); px(im, x, y + 2, WHITE); px(im, x, y + 1, YELLOW)
    add("Thunderhead", im)

    im = icon_canvas()                                # Grace: a gold shield with wings
    for i, (y, w) in enumerate(((2, 3), (3, 4), (4, 4), (5, 3), (6, 2))):
        line(im, 3 - w + 1, y, 3, y, WHITE if i % 2 == 0 else ICE)
        line(im, 8, y, 8 + w - 1, y, WHITE if i % 2 == 0 else ICE)
    poly(im, [(3.0, 1.5), (9.0, 1.5), (9.0, 7.0), (6.0, 11.0), (3.0, 7.0)], YELLOW)
    line(im, 8, 2, 8, 7, TAN); rect(im, 5, 3, 6, 8, WHITE); line(im, 4, 5, 7, 5, WHITE)
    add("Grace", im)

    im = icon_canvas()                                # Full Bag: a golf bag bristling with blades
    for x, c in ((2, ICE), (5, WHITE), (8, ICE)):
        line(im, x, 0, x + 1, 4, c); px(im, x, 1, c); px(im, x + 1, 1, GREY_L)
    rect(im, 2, 4, 9, 11, RED); line(im, 2, 4, 9, 4, YELLOW); line(im, 9, 5, 9, 11, RED_D)
    line(im, 2, 8, 9, 8, YELLOW); rect(im, 4, 6, 6, 6, PINK)
    add("FullBag", im)

    im = icon_canvas()                                # Black Hole in One: a flag in a black hole
    ellipse(im, 5.5, 8.2, 5.2, 3.0, VIOLET_L)
    ellipse(im, 5.5, 8.2, 3.9, 2.0, VIOLET)
    ellipse(im, 5.5, 8.4, 2.7, 1.2, BLACK)
    line(im, 5, 0, 5, 8, WHITE)
    poly(im, [(5.6, 0.0), (10.0, 2.0), (5.6, 4.0)], YELLOW)
    add("BlackHoleInOne", im)
    return out


UPGRADE_MOTIFS = {   # 5x5 each, drawn in the corner of the club's own icon
    "Blade":       ("Club_Putter", ["...WW", "..WW.", "Y.W..", ".Y...", "Y.Y.."]),
    "ShortGame":   ("Club_Putter", ["..Y..", ".YYY.", "..Y..", ".YYY.", "..Y.."]),
    "LongPutter":  ("Club_Putter", ["LLLLL", ".L.L.", "..L..", ".L.L.", "LLLLL"]),
    "BigDog":      ("Club_Driver", ["O...O", "OOOOO", "OKOKO", "OOOOO", ".OWO."]),
    "LightShaft":  ("Club_Driver", ["..CCC", ".CCC.", "CWWC.", "CCC..", "C...."]),
    "TeeItHigh":   ("Club_Driver", [".WWW.", ".WWW.", "SSSSS", "..S..", "..S.."]),
    "Forged":      ("Club_Iron",   ["..O..", ".OO..", ".OYO.", "OYYO.", ".OO.."]),
    "Stinger":     ("Club_Iron",   ["CCCCC", "CWWWC", "CWWWC", ".CWC.", "..C.."]),
    "FollowUp":    ("Club_Iron",   ["..Y..", ".YYY.", "YYYYY", "..O..", "..O.."]),
    "FlopShot":    ("Club_Wedge",  [".LLL.", "L...L", "L.W.L", "L...L", ".LLL."]),
    "SkipShot":    ("Club_Wedge",  [".....", ".Y...", "Y.Y..", "Y..YY", "...Y."]),
    "SandWedge":   ("Club_Wedge",  ["..T..", "T.S.T", ".SSS.", "SSSSS", "TTTTT"]),
}


def club_upgrade_icons():
    """12x12: the club's icon with a badge in the corner that says which upgrade it got."""
    clubs = dict(club_icons())
    ink = {"W": WHITE, "Y": YELLOW, "L": LIME, "O": ORANGE, "K": K, "C": CYAN, "S": SKIN, "T": TAN}
    out = []
    for name, (club, rows) in UPGRADE_MOTIFS.items():
        im = clubs[club].copy()
        rect(im, 0, 0, 5, 5, CLEAR)
        for y, row in enumerate(rows):
            for x, c in enumerate(row):
                if c != ".":
                    px(im, x, y, ink[c])
        out.append(("Upgrade_" + name, outline(im)))
    return out


def ring_of_fire_icon():
    """Ring of Fire (Infernal Spinner evolved): a closed ring of flames round a ball."""
    im = icon_canvas()
    for y in range(12):
        for x in range(12):
            d = math.hypot(x - 5.5, y - 5.5)
            if 3.6 <= d <= 5.4:
                ang = math.atan2(y - 5.5, x - 5.5)
                lick = math.sin(ang * 7) * 0.5 + 0.5      # seven tongues of flame
                c = YELLOW if d < 4.2 + lick * 0.6 else (ORANGE if d < 4.9 + lick * 0.4 else RED)
                px(im, x, y, c)
    mini_ball(im, 5.5, 5.5, 2.0)
    return outline(im)


def evolve_icon(base):
    """An evolved icon: the base icon over a pink aura ring (the EVO badge's colour), and a star top right."""
    im = icon_canvas()
    for y in range(12):
        for x in range(12):
            d = math.hypot(x - 5.5, y - 5.5)
            if d <= 5.9:
                c = EVO_PINK if d > 4.6 else VIOLET
                px(im, x, y, (c[0], c[1], c[2], 255 if d > 4.6 else 150))
    im.alpha_composite(base)
    for (x, y, c) in ((10, 0, WHITE), (9, 1, YELLOW), (10, 1, WHITE), (11, 1, YELLOW), (10, 2, YELLOW)):
        px(im, x, y, c)
    return im


def remade_icons():
    """What the evolutions that got a new name in Phase 12 show, in place of their base blessing's icon."""
    out = {}

    im = icon_canvas()                                # Powder Trail: a trail of powder up to a lit spark
    for (x, y) in ((1, 9), (2, 10), (3, 9), (4, 8), (5, 8), (6, 7), (7, 5)):
        px(im, x, y, SLATE); px(im, x, y + 1, GREY_DD)
    disc(im, 8.5, 3.0, 1.6, ORANGE); px(im, 8, 3, YELLOW); px(im, 9, 3, WHITE); px(im, 10, 1, YELLOW); px(im, 6, 2, YELLOW)
    out["FireTrail"] = im

    im = icon_canvas()                                # Molten Walls: glowing bricks
    rect(im, 1, 2, 10, 9, RED_D)
    for (x0, y0, x1) in ((1, 2, 4), (6, 2, 10), (1, 5, 2), (4, 5, 7), (9, 5, 10), (1, 8, 4), (6, 8, 10)):
        rect(im, x0, y0, x1, y0 + 1, ORANGE); line(im, x0, y0, x1, y0, YELLOW)
    out["FireExplosion"] = im

    im = icon_canvas()                                # Hailshot: shards fanned out ahead of the ball
    for (x, y) in ((9, 1), (10, 5), (9, 9)):
        line(im, 5, 5, x, y, CYAN); px(im, x, y, WHITE)
    mini_ball(im, 2.5, 5.5, 2.0)
    out["IceShards"] = im

    im = icon_canvas()                                # Black Ice: a dark glossy slick
    ellipse(im, 5.5, 6.0, 5.2, 3.6, INDIGO); ellipse(im, 5.5, 6.3, 4.0, 2.4, NAVY)
    line(im, 2, 5, 5, 3, ICE); line(im, 6, 8, 9, 6, CYAN)
    out["FrostTrail"] = im

    im = icon_canvas()                                # Crystal Bulwark: a shield of ice
    poly(im, [(1, 1), (10, 1), (10, 6), (5.5, 11), (1, 6)], CYAN)
    poly(im, [(3, 3), (8, 3), (8, 6), (5.5, 8.5), (3, 6)], ICE)
    line(im, 5, 2, 5, 9, WHITE)
    out["FrostOrbit"] = im

    im = icon_canvas()                                # Deep Freeze: a sliding ice block
    rect(im, 4, 2, 10, 8, CYAN); rect(im, 5, 3, 9, 7, ICE); line(im, 6, 5, 8, 3, WHITE)
    for y in (3, 5, 7):
        line(im, 0, y, 2, y, SKY)
    out["IceNova"] = im

    im = icon_canvas()                                # Linked Current: three nodes joined up
    line(im, 2, 9, 5, 2, YELLOW); line(im, 5, 2, 9, 8, YELLOW); line(im, 2, 9, 9, 8, YELLOW)
    for (x, y) in ((2, 9), (5, 2), (9, 8)):
        disc(im, x, y, 1.5, CYAN); px(im, x, y, WHITE)
    out["ChainLightning"] = im

    im = icon_canvas()                                # Static Mines: an orb on the floor, prongs out
    for (x0, y0, x1, y1) in ((5, 0, 5, 10), (0, 5, 10, 5), (2, 2, 8, 8), (8, 2, 2, 8)):
        line(im, x0, y0, x1, y1, SKY)
    disc(im, 5, 5, 3.0, CYAN); disc(im, 5, 5, 1.5, WHITE)
    out["BallLightning"] = im

    im = icon_canvas()                                # Lightning Rod: a bolt into the ball
    poly(im, [(6, 0), (9, 0), (6.5, 3.5), (8.5, 3.5), (4, 8), (5.2, 4.8), (3.5, 4.8)], YELLOW)
    mini_ball(im, 4.5, 8.8, 2.2)
    out["ThunderStrike"] = im

    im = icon_canvas()                                # Mirror Halo: a shot bouncing off a curve of light
    for y in range(12):
        for x in range(12):
            if 4.6 <= math.hypot(x + 0.5, y - 5.5) <= 6.4:
                px(im, x, y, WHITE if x >= 5 else YELLOW)
    line(im, 10, 0, 7, 4, RED); line(im, 7, 7, 10, 10, CYAN); line(im, 8, 10, 10, 10, CYAN); px(im, 10, 8, CYAN); px(im, 10, 9, CYAN)
    out["HaloWard"] = im

    im = icon_canvas()                                # Sacred Geometry: a triangle with a light at each corner
    line(im, 5, 1, 1, 9, YELLOW); line(im, 5, 1, 9, 9, YELLOW); line(im, 1, 9, 9, 9, YELLOW)
    for (x, y) in ((5, 1), (1, 9), (9, 9)):
        disc(im, x, y, 1.2, WHITE)
    px(im, 5, 6, SKIN)
    out["Sanctuary"] = im

    im = icon_canvas()                                # Blade Tempest: two blades flying ahead
    for y in (0, 6):
        poly(im, [(2, y), (5, y), (11.5, y + 4), (2, y + 4)], ICE)
        line(im, 2, y + 3, 9, y + 3, GREY_L); line(im, 3, y, 6, y + 1, WHITE)
        line(im, 0, y + 1, 1, y + 1, CYAN)
    out["WhirlingBlades"] = im

    im = icon_canvas()                                # Afterimage: the ball and its ghosts
    disc(im, 2.5, 8.5, 1.8, INDIGO); disc(im, 4.8, 6.2, 2.0, SKY)
    mini_ball(im, 7.8, 3.6, 2.5)
    out["Shuriken"] = im

    im = icon_canvas()                                # Judgement: a gavel
    line(im, 2, 9, 6, 5, BROWN); line(im, 3, 9, 7, 5, TAN)
    poly(im, [(4, 3), (7, 0), (11, 4), (8, 7)], YELLOW); line(im, 5, 3, 8, 6, MUSTARD); line(im, 7, 1, 10, 4, WHITE)
    out["Smite"] = im
    return {name: outline(im) for name, im in out.items()}


def evolved_icons(base_names, base_frames):
    """[(Icon_<Name>Evo, image)] for every blessing in EVO_BLESSINGS."""
    by_name = dict(zip(base_names, base_frames))
    by_name.update({"Icon_" + name: im for name, im in remade_icons().items()})
    out = []
    for name in EVO_BLESSINGS:
        im = evolve_icon(ring_of_fire_icon() if name == "InfernalSpinner" else by_name["Icon_" + name])
        out.append(("Icon_" + name + "Evo", im))
    return out


# ---------------------------------------------------------------- remade evolutions (Phase 12)
def powder_patch():
    """Powder Trail: a scatter of black powder with a few hot grains (3 variants)."""
    frames = []
    for v in range(3):
        r = rng(f"powder_patch{v}")
        im = canvas()
        for _ in range(60):
            a, d = r.uniform(0, math.tau), r.uniform(0, 5.6)
            x, y = round(7.5 + math.cos(a) * d), round(7.5 + math.sin(a) * d * 0.8)
            px(im, x, y, r.choice([K, NAVY, SLATE, GREY_DD]))
        for _ in range(3):
            px(im, r.randint(5, 10), r.randint(6, 9), r.choice([ORANGE, RED]))
        frames.append(im)
    return frames


def hot_wall():
    """Molten Walls: a red-hot glow over a wall tile, brightest in the middle (3 frames, 22x22)."""
    frames = []
    for f in range(3):
        r = rng(f"hot_wall{f}")
        im = canvas(22, 22)
        for y in range(22):
            for x in range(22):
                d = math.hypot(x - 10.5, y - 10.5) + r.uniform(-0.9, 0.9)
                if d < 3.2:
                    px(im, x, y, YELLOW[:3] + (215,))
                elif d < 6.4:
                    px(im, x, y, ORANGE[:3] + (190,))
                elif d < 10.0:
                    px(im, x, y, RED[:3] + (140,))
        frames.append(im)
    return frames


def black_ice():
    """Black Ice: dark, glossy ice; the patches run together into a road (3 variants)."""
    frames = []
    for v in range(3):
        r = rng(f"black_ice{v}")
        im = canvas()
        disc(im, 7.5, 7.5, 7.4, INDIGO[:3] + (205,))
        disc(im, 7.5, 7.5, 6.2, NAVY[:3] + (215,))
        for _ in range(2):                             # glints
            x, y = r.randint(4, 8), r.randint(5, 10)
            line(im, x, y, x + 3, y - 2, ICE); px(im, x + 1, y, CYAN)
        frames.append(im)
    return frames


def ice_block():
    """Deep Freeze: a see-through block of ice drawn over the enemy inside (22x22)."""
    im = canvas(22, 22)
    rect(im, 1, 1, 20, 20, CYAN[:3] + (105,))
    for (x0, y0, x1, y1, c) in ((1, 0, 20, 0, K), (1, 21, 20, 21, K), (0, 1, 0, 20, K), (21, 1, 21, 20, K),
                                (1, 1, 20, 1, WHITE), (1, 2, 1, 20, ICE), (20, 2, 20, 20, SKY), (2, 20, 20, 20, SKY)):
        line(im, x0, y0, x1, y1, c)
    for (x0, y0, x1, y1) in ((4, 9, 9, 4), (4, 12, 12, 4), (14, 18, 18, 14)):   # shine
        line(im, x0, y0, x1, y1, (255, 255, 255, 190))
    return [im]


def mirror_halo():
    """Mirror Halo: a thin bright ring well out from the ball, with glints running round it (4 frames, 60x60)."""
    frames = []
    for f in range(4):
        im = canvas(60, 60)
        for y in range(60):
            for x in range(60):
                d = math.hypot(x - 29.5, y - 29.5)
                if 26.6 <= d <= 29.4:
                    k = ((math.atan2(y - 29.5, x - 29.5) / math.tau + 1) * 6 + f / 4) % 1.0
                    if k < 0.18:
                        px(im, x, y, WHITE)
                    elif 27.4 <= d <= 28.8:
                        px(im, x, y, YELLOW if k < 0.6 else SKIN)
                    elif k < 0.6:
                        px(im, x, y, TAN[:3] + (130,))
        frames.append(im)
    return frames


GAVEL_W, GAVEL_H, GAVEL_X, GAVEL_Y = 88, 112, 43.5, 66.0     # the blow lands at (GAVEL_X, GAVEL_Y)


def gavel_slam():
    """Judgement: a huge golden gavel falls (5 frames), lands (frame 5) and sends out a ring of light."""
    frames = []
    for f in range(10):
        im = canvas(GAVEL_W, GAVEL_H)
        lift = [40, 36, 28, 16, 6, 0, 0, 1, 0, 0][f]
        if f < 5:
            ellipse(im, GAVEL_X, GAVEL_Y + 2, 10 + f * 3, 5 + f * 1.5, (0, 0, 0, 60 + f * 15))
        else:
            r = [16, 25, 32, 37, 40][f - 5]
            for y in range(GAVEL_H):
                for x in range(GAVEL_W):
                    d = math.hypot(x - GAVEL_X, y - GAVEL_Y)
                    if r - (9 - f) - 1 <= d <= r and not (f >= 8 and (x + y) % 2):
                        px(im, x, y, WHITE if d > r - 1.5 else (YELLOW if d > r - 3.5 else SKIN))
                    elif d < r and f < 7 and (x + y) % 2 == 0:
                        px(im, x, y, YELLOW[:3] + (110,))
        if f < 8:
            g = canvas(GAVEL_W, GAVEL_H)
            gx, cy = 43, 54 - lift
            poly(g, [(gx + 4, cy - 3), (gx + 38, cy - 13), (gx + 40, cy - 8), (gx + 4, cy + 3)], BROWN)   # handle
            line(g, gx + 6, cy - 3, gx + 38, cy - 12, TAN)
            rect(g, gx - 11, cy - 12, gx + 11, cy + 12, TAN)                        # head, standing on its face
            rect(g, gx - 11, cy - 12, gx - 6, cy + 12, SKIN)
            rect(g, gx + 7, cy - 12, gx + 11, cy + 12, BROWN)
            for y0 in (cy - 14, cy + 8):                                                       # gold bands at both faces
                rect(g, gx - 13, y0, gx + 13, y0 + 5, YELLOW)
                rect(g, gx - 13, y0, gx - 8, y0 + 5, WHITE)
                rect(g, gx + 8, y0, gx + 13, y0 + 5, MUSTARD)
            outline(g)
            if f == 7:                                                                         # breaks up into light
                for y in range(GAVEL_H):
                    for x in range(GAVEL_W):
                        if (x + y) % 2:
                            px(g, x, y, CLEAR)
            im.alpha_composite(g)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- blessings: holy, weapon
def halo():
    """Halo Ward: a ring of light around the ball while the ward is up (2 shimmer frames)."""
    frames = []
    for f in range(2):
        im = canvas()
        for y in range(16):
            for x in range(16):
                d = math.hypot(x - 7.5, y - 7.5)
                if 5.6 <= d <= 6.6:
                    a = math.atan2(y - 7.5, x - 7.5)
                    k = int((a + math.pi) / math.tau * 12 + f) % 3
                    px(im, x, y, [YELLOW, SKIN, WHITE][k])
        frames.append(im)
    return frames


def holy_circle():
    """Sanctuary: a ring of light on the ground with runes (2 shimmer frames, 48x48)."""
    frames = []
    size, c = 48, 23.5
    for f in range(2):
        motes = rng(f"holy_circle{f}")
        im = canvas(size, size)
        for y in range(size):
            for x in range(size):
                d = math.hypot(x - c, y - c)
                if 21.0 <= d <= 22.6:
                    px(im, x, y, YELLOW if (x + y + f) % 4 else WHITE)
                elif 18.6 <= d < 19.6 and (x + y) % 2 == 0:
                    px(im, x, y, SKIN)
                elif d < 18.6 and motes.random() < 0.035:
                    px(im, x, y, (238, 195, 154, 150))      # faint motes of light inside
        for k in range(8):                                  # runes around the ring
            ang = k * math.tau / 8 + f * 0.1
            rx, ry = round(c + math.cos(ang) * 20), round(c + math.sin(ang) * 20)
            rect(im, rx - 1, ry - 1, rx + 1, ry + 1, WHITE)
            px(im, rx, ry, YELLOW)
        frames.append(im)
    return frames


def holy_burst():
    """Halo Ward's block: the frost nova ring, redrawn in holy gold."""
    swap = {WHITE: WHITE, ICE: SKIN, CYAN: YELLOW}
    return [recolor(f, swap) for f in frost_nova()]


def spirit():
    """Guardian Angel: a little winged spirit, beating its wings (4 frames)."""
    frames = []
    for lift in (2, 0, -2, 0):                         # how far the wing tips are raised
        im = canvas()
        for side in (-1, 1):
            for t in range(1, 5):                      # wings, out from the shoulders
                x = 7.5 + side * (t + 1.5)
                y = 8 - lift * t / 4
                line(im, x, y - 1, x, y + 2 - t * 0.5, ICE)
                px(im, round(x), round(y - 1), WHITE)
        poly(im, [(5.5, 9), (9.5, 9), (8.5, 13), (6.5, 13)], WHITE)
        disc(im, 7.5, 7.0, 2.6, SKIN)
        px(im, 6, 7, K); px(im, 9, 7, K)
        outline(im)
        line(im, 6, 2, 9, 2, YELLOW)                   # halo
        px(im, 5, 3, YELLOW); px(im, 10, 3, YELLOW)
        frames.append(im)
    return frames


def light_arrow():
    """Guardian Angel: an arrow of light flying right (rotated in code to face its direction)."""
    im = canvas()
    rect(im, 3, 7, 11, 8, YELLOW)
    rect(im, 4, 7, 12, 7, WHITE)
    poly(im, [(10.5, 4.5), (14.5, 7.5), (10.5, 10.5)], WHITE)
    for (x, y) in ((1, 5), (2, 6), (1, 10), (2, 9), (3, 6), (3, 9)):   # fletching
        px(im, x, y, SKIN)
    return [outline(im)]


def light_hit():
    """Guardian Angel's arrow landing: the ice shatter, redrawn in holy gold."""
    return [recolor(f, {CYAN: YELLOW, ICE: SKIN}) for f in ice_hit()]


def boomerang():
    im = canvas()
    for o in (0, 1):
        line(im, 3 + o, 4, 7 + o, 11, TAN)
        line(im, 7, 11 - o, 12, 5 - o, TAN)
    line(im, 3, 4, 7, 11, SKIN)
    line(im, 7, 12, 12, 6, BROWN)
    return [outline(im)]


def sword():
    """A flying sword pointing right (rotated in code to face where it flies)."""
    im = canvas()
    rect(im, 5, 7, 14, 8, GREY_L)
    rect(im, 5, 7, 13, 7, WHITE)
    px(im, 15, 7, GREY_L)
    rect(im, 4, 5, 4, 10, YELLOW)                     # crossguard
    rect(im, 1, 7, 3, 8, BROWN)                       # grip
    px(im, 0, 7, YELLOW); px(im, 0, 8, YELLOW)        # pommel
    return [outline(im)]


def shuriken():
    """2 frames, 45 degrees apart, so a spin looks smooth."""
    frames = []
    for f in range(2):
        im = canvas()
        pts = []
        for k in range(8):
            ang = f * math.pi / 4 + k * math.pi / 4
            r = 5.6 if k % 2 == 0 else 2.5
            pts.append((7.5 + math.cos(ang) * r, 7.5 + math.sin(ang) * r))
        poly(im, pts, GREY_L)
        for k in range(0, 8, 2):
            ang = f * math.pi / 4 + k * math.pi / 4
            px(im, round(7.5 + math.cos(ang) * 3.5), round(7.5 + math.sin(ang) * 3.5), WHITE)
        px(im, 7, 7, K); px(im, 8, 7, K); px(im, 7, 8, K); px(im, 8, 8, K)
        frames.append(outline(im))
    return frames


# ---------------------------------------------------------------- Pro blessings (Phase 11)
def fore_wave():
    """Fore!: a shout rolling out of the left edge, 5 frames of 64x64 (the 60 degree cone, 4 tiles long)."""
    frames = []
    half = math.radians(30)
    for f in range(5):
        im = canvas(64, 64)
        front = 16 + f * 11.5
        for y in range(64):
            for x in range(64):
                d, ang = math.hypot(x + 0.5, y - 31.5), math.atan2(y - 31.5, x + 0.5)
                if abs(ang) > half or d < 6:
                    continue
                for k, c in enumerate((WHITE, YELLOW, LIME)):         # three arcs, the front one brightest
                    r = front - k * 9
                    thick = (3.0, 2.4, 1.6)[k] * (1.0 if f < 3 else 0.7)
                    if r > 6 and r - thick < d <= r:
                        # The arcs break up towards their ends, and more as the shout fades.
                        if f >= 3 and (int(math.degrees(ang) + 90) // 5 + k) % 3 == 0:
                            continue
                        px(im, x, y, (c[0], c[1], c[2], (235, 235, 215, 170, 95)[f]))
        frames.append(im)
    return frames


FORE_GLYPHS = {
    "F": ["XXXXX", "XX...", "XX...", "XXXX.", "XX...", "XX...", "XX..."],
    "O": [".XXX.", "XX.XX", "XX.XX", "XX.XX", "XX.XX", "XX.XX", ".XXX."],
    "R": ["XXXX.", "XX.XX", "XX.XX", "XXXX.", "XX.XX", "XX.XX", "XX.XX"],
    "E": ["XXXXX", "XX...", "XX...", "XXXX.", "XX...", "XX...", "XXXXX"],
    "!": ["XX", "XX", "XX", "XX", "XX", "..", "XX"],
    "C": [".XXXX", "XX...", "XX...", "XX...", "XX...", "XX...", ".XXXX"],
    "I": ["XX", "XX", "XX", "XX", "XX", "XX", "XX"],
    "T": ["XXXXXX", "..XX..", "..XX..", "..XX..", "..XX..", "..XX..", "..XX.."],
}


def shout(word, mid, low):
    """A word popping up over the action: 8 frames of 36x20, letters landing one after another."""
    frames = []
    for f in range(8):
        im = canvas(36, 20)
        x = 4
        for i, ch in enumerate(word):
            rows = FORE_GLYPHS[ch]
            age = f * 1.6 - i * 0.6
            if age >= 0:
                lift = (4, 1, -1, 0)[min(3, int(age))]        # drops in, overshoots, settles
                for gy, row in enumerate(rows):
                    for gx, c in enumerate(row):
                        if c == "X":
                            px(im, x + gx, 7 + gy - lift, WHITE if gy < 3 else (mid if gy < 6 else low))
            x += len(rows[0]) + 1
        im = outline(im, K, diagonal=True)
        if f >= 6:                                            # blinks out
            fade = 150 if f == 6 else 70
            for y in range(20):
                for x in range(36):
                    c = get(im, x, y)
                    if c[3]:
                        px(im, x, y, (c[0], c[1], c[2], fade))
        frames.append(im)
    return frames


def fore_shout():
    return shout("FORE!", LIME, GREEN)


# ---------------------------------------------------------------- relics (Phase 13)
def crit_spark():
    """A critical hit: a jagged star bursting out, 5 frames of 32x32."""
    frames = []
    for f in range(5):
        im = canvas(32, 32)
        reach = (7, 13, 15, 14, 0)[f]
        width = (3.4, 3.4, 2.2, 1.0, 0)[f]
        for k in range(8):
            ang = k * math.pi / 4 + 0.2
            tip = reach * (1.0 if k % 2 == 0 else 0.62)
            for y in range(32):
                for x in range(32):
                    dx, dy = x - 15.5, y - 15.5
                    along = dx * math.cos(ang) + dy * math.sin(ang)
                    across = abs(dy * math.cos(ang) - dx * math.sin(ang))
                    if tip and (0 if f < 3 else 7) <= along < tip and across < width * (1 - along / tip) + 0.35:
                        hot = across < width * 0.45 * (1 - along / tip) and f < 3
                        if get(im, x, y) != WHITE:
                            px(im, x, y, WHITE if hot else (YELLOW if along < tip * 0.6 else ORANGE))
        for k in range(8):                                    # sparks thrown outwards
            ang = k * math.tau / 8 + 0.55
            r = 7 + f * 2
            px(im, round(15.5 + math.cos(ang) * r), round(15.5 + math.sin(ang) * r), YELLOW if f < 3 else RED)
        frames.append(im)
    return frames


def practice_ball():
    """Range Bucket's ball: a small yellow range ball with a red stripe."""
    im = canvas(8, 8)
    disc(im, 3.5, 3.5, 2.95, YELLOW)
    line(im, 1, 4, 6, 4, RED)
    px(im, 2, 2, WHITE); px(im, 3, 2, WHITE)
    return [outline(im)]


def relic_icons():
    """12x12 relic icons (the card socket, the HUD row, the results screen). The names match the Relic enum."""
    out = []

    def add(name, im):
        out.append(("Icon_" + name, outline(im)))

    im = icon_canvas()                                # Solid Core: a ball cut open, steel in the middle
    disc(im, 5.5, 5.5, 4.7, WHITE)
    disc(im, 5.5, 5.5, 3.5, ORANGE)
    disc(im, 5.5, 5.5, 2.3, GREY)
    px(im, 5, 4, WHITE); px(im, 4, 5, GREY_L); px(im, 5, 5, GREY_L)
    add("SolidCore", im)

    im = icon_canvas()                                # Spring-Loaded Core: a ball on a coil spring
    for y, (x0, x1) in ((6, (3, 8)), (8, (3, 8)), (10, (3, 8))):
        line(im, x0, y, x1, y, SKY)
    px(im, 3, 7, BLUE); px(im, 8, 9, BLUE)
    line(im, 2, 11, 9, 11, GREY)
    mini_ball(im, 5.5, 2.5, 2.4)
    add("SpringLoadedCore", im)

    im = icon_canvas()                                # Bank Statement: a page of figures, going up
    rect(im, 2, 1, 9, 10, WHITE)
    line(im, 3, 2, 6, 2, GREY)
    line(im, 3, 4, 8, 4, GREY_L)
    line(im, 3, 9, 5, 7, GREEN); line(im, 5, 7, 6, 8, GREEN); line(im, 6, 8, 8, 6, GREEN)
    line(im, 2, 10, 9, 10, ICE)
    add("BankStatement", im)

    im = icon_canvas()                                # Follow Through: a club at the end of its swing
    for t in range(16):
        ang = math.pi * (0.45 + t * 0.075)
        px(im, round(6.5 + math.cos(ang) * 5), round(6 + math.sin(ang) * 5), YELLOW if t > 8 else ORANGE)
    line(im, 6, 8, 9, 2, GREY_L)
    rect(im, 9, 1, 11, 2, WHITE); px(im, 11, 3, GREY)
    mini_ball(im, 9.0, 9.0, 1.6)
    add("FollowThrough", im)

    im = icon_canvas()                                # Double Eagle: two birds, one above the other
    for oy, c, d in ((1, YELLOW, ORANGE), (6, WHITE, GREY_L)):
        line(im, 0, oy + 1, 3, oy, c); line(im, 11, oy + 1, 8, oy, c)
        line(im, 2, oy + 1, 5, oy + 3, c); line(im, 9, oy + 1, 6, oy + 3, c)
        line(im, 4, oy + 3, 7, oy + 3, d)
        px(im, 5, oy + 2, c); px(im, 6, oy + 2, c)
    add("DoubleEagle", im)

    im = icon_canvas()                                # Down the Middle: an arrow straight up the fairway
    rect(im, 1, 1, 10, 10, GREEN)
    rect(im, 1, 1, 2, 10, OLIVE); rect(im, 9, 1, 10, 10, OLIVE)
    rect(im, 5, 4, 6, 9, WHITE)
    line(im, 5, 2, 6, 2, WHITE); line(im, 4, 3, 7, 3, WHITE); line(im, 3, 4, 8, 4, WHITE)
    add("DownTheMiddle", im)

    im = icon_canvas()                                # Provisional Ball: a spare behind the one in play
    disc(im, 7.6, 3.6, 3.0, SKY); px(im, 8, 2, ICE); px(im, 9, 3, ICE)
    disc(im, 4.0, 7.2, 3.9, K)
    mini_ball(im, 4.0, 7.2, 3.1)
    line(im, 3, 7, 5, 7, RED); line(im, 4, 6, 4, 8, RED)
    add("ProvisionalBall", im)

    im = icon_canvas()                                # Lucky Ball Marker: a gold disc with a clover
    disc(im, 5.5, 5.5, 4.9, YELLOW)
    disc(im, 5.5, 5.5, 3.9, MUSTARD)
    for (lx, ly) in ((3, 2), (6, 2), (3, 5), (6, 5)):
        rect(im, lx, ly, lx + 1, ly + 1, LIME)
    rect(im, 5, 3, 5, 6, GREEN); rect(im, 3, 4, 7, 4, GREEN); px(im, 5, 7, GREEN); px(im, 6, 8, GREEN)
    add("LuckyBallMarker", im)

    im = icon_canvas()                                # Trick Shot Manual: a book with a bounce on its cover
    rect(im, 1, 1, 9, 10, BLUE)
    rect(im, 1, 1, 2, 10, INDIGO)
    line(im, 2, 10, 9, 10, WHITE); line(im, 10, 2, 10, 10, WHITE)
    line(im, 4, 3, 6, 7, YELLOW); line(im, 6, 7, 8, 3, YELLOW)
    px(im, 8, 2, WHITE)
    add("TrickShotManual", im)

    im = icon_canvas()                                # Cracked Driver: a big red club head, split
    line(im, 10, 0, 8, 5, GREY_L); line(im, 9, 0, 7, 5, GREY)
    ellipse(im, 5.0, 7.5, 4.6, 3.0, RED)
    ellipse(im, 4.5, 6.6, 3.2, 1.4, PINK)
    line(im, 4, 4, 5, 6, K); line(im, 5, 6, 3, 8, K); line(im, 3, 8, 5, 10, K)
    add("CrackedDriver", im)

    im = icon_canvas()                                # Homing Dimples: a ball in a crosshair
    mini_ball(im, 5.5, 5.5, 3.0)
    px(im, 5, 5, GREY_L); px(im, 7, 5, GREY_L); px(im, 6, 7, GREY_L)
    for a, b in ((0, 1), (10, 11)):
        line(im, a, 5, b, 5, RED); line(im, a, 6, b, 6, RED)
        line(im, 5, a, 5, b, RED); line(im, 6, a, 6, b, RED)
    for (x, y) in ((1, 2), (2, 1), (9, 1), (10, 2), (1, 9), (2, 10), (9, 10), (10, 9)):
        px(im, x, y, PINK)
    add("HomingDimples", im)

    im = icon_canvas()                                # Range Bucket: a wire bucket heaped with balls
    for x in (1, 5, 9):
        rect(im, x, 3, x + 1, 5, YELLOW); px(im, x, 3, WHITE)
    for x in (3, 7):
        rect(im, x, 1, x + 1, 3, YELLOW); px(im, x, 1, WHITE); px(im, x + 1, 3, MUSTARD)
    line(im, 1, 6, 10, 6, WHITE)
    poly(im, [(1.5, 6.5), (9.5, 6.5), (8.6, 11.5), (2.4, 11.5)], GREY)
    for x in (3, 5, 7):
        line(im, x, 7, x, 11, GREY_L)
    line(im, 2, 9, 9, 9, GREY_L)
    add("RangeBucket", im)

    im = icon_canvas()                                # Closing Putt: a putter behind a ball on the lip
    line(im, 2, 0, 2, 8, GREY_L)
    rect(im, 1, 8, 4, 9, GREY); line(im, 1, 8, 4, 8, WHITE)
    ellipse(im, 8.5, 9.0, 2.9, 1.8, BLACK)
    disc(im, 7.8, 6.6, 1.7, WHITE)
    px(im, 8, 7, BALL_D)
    add("ClosingPutt", im)

    im = icon_canvas()                                # Quick Draw: a stopwatch
    rect(im, 5, 0, 6, 1, GREY_L); px(im, 9, 2, GREY_L)
    disc(im, 5.5, 6.5, 4.3, GREY)
    disc(im, 5.5, 6.5, 3.3, WHITE)
    line(im, 5, 7, 5, 4, RED); line(im, 5, 7, 7, 7, K)
    add("QuickDraw", im)

    im = icon_canvas()                                # Bunker Buster: a ball blasting out of the sand
    ellipse(im, 5.5, 10.0, 5.6, 2.4, TAN)
    line(im, 2, 9, 5, 8, SKIN)
    for (x, y) in ((1, 5), (3, 3), (3, 6), (10, 6), (5, 5), (1, 7)):
        px(im, x, y, TAN)
    mini_ball(im, 7.5, 3.6, 2.4)
    add("BunkerBuster", im)

    im = icon_canvas()                                # Headcover: a knitted cover with a pompom
    disc(im, 5.5, 1.5, 1.5, WHITE)
    ellipse(im, 5.5, 5.6, 3.6, 3.2, RED)
    rect(im, 3, 7, 8, 11, RED)
    line(im, 2, 5, 9, 5, WHITE); line(im, 3, 8, 8, 8, WHITE); line(im, 3, 10, 8, 10, WHITE)
    px(im, 3, 4, PINK); px(im, 4, 3, PINK)
    add("Headcover", im)

    im = icon_canvas()                                # Coin-Op Ball: a ball with a slot and a coin going in
    mini_ball(im, 5.5, 7.4, 3.7)
    line(im, 3, 6, 8, 6, K)
    rect(im, 4, 1, 7, 5, YELLOW); line(im, 7, 1, 7, 5, MUSTARD); line(im, 5, 2, 5, 4, WHITE)
    add("CoinOpBall", im)

    im = icon_canvas()                                # Second Caddie: two capped heads, one behind the other
    for (x, y, cap, low) in ((8, 3, SKY, BLUE), (4, 5, GREEN, OLIVE)):
        rect(im, x - 3, y - 2, x + 3, y + 5, K if x == 4 else CLEAR)
        disc(im, x, y + 1.0, 2.4, SKIN)
        rect(im, x - 2, y - 1, x + 2, y, cap); line(im, x - 1, y - 2, x + 1, y - 2, cap)
        line(im, x - 3, y, x + 2, y, low)
        rect(im, x - 2, y + 4, x + 2, y + 5, WHITE)
        px(im, x - 1, y + 2, K); px(im, x + 1, y + 2, K)
    add("SecondCaddie", im)

    im = icon_canvas()                                # Ice Pick: a pick with a head of ice
    line(im, 3, 11, 8, 3, BROWN); line(im, 4, 11, 9, 4, TAN)
    for (x, y) in ((2, 3), (3, 2), (4, 1), (5, 1), (6, 1), (7, 2), (8, 2), (9, 3), (10, 5), (10, 4)):
        px(im, x, y, CYAN); px(im, x, y + 1, ICE)
    px(im, 5, 1, WHITE); px(im, 6, 1, WHITE)
    add("IcePick", im)

    im = icon_canvas()                                # Matchbook: a red book of matches, one lit
    rect(im, 1, 5, 7, 11, RED); line(im, 1, 9, 7, 9, MUSTARD); line(im, 1, 5, 7, 5, PINK)
    for x in (2, 4, 6):
        line(im, x, 3, x, 4, SKIN); px(im, x, 2, PINK)
    line(im, 7, 7, 9, 4, SKIN)
    disc(im, 9.5, 2.2, 1.9, ORANGE); px(im, 9, 2, YELLOW); px(im, 10, 2, YELLOW); px(im, 9, 3, WHITE); px(im, 10, 0, ORANGE)
    add("Matchbook", im)

    im = icon_canvas()                                # Jumper Cables: a red and a blue clamp, a spark between
    for x, c, d in ((0, RED, RED_D), (8, SKY, BLUE)):
        line(im, x, 1, x + 1, 4, c); line(im, x + 3, 1, x + 2, 4, c)
        rect(im, x, 4, x + 3, 6, c); line(im, x + 1, 6, x + 3, 6, d)
        line(im, x + 1, 7, x + 1, 9, d)
    line(im, 2, 10, 9, 10, GREY); px(im, 1, 10, RED_D); px(im, 9, 10, BLUE)
    for (x, y) in ((6, 1), (5, 2), (5, 3), (6, 3), (6, 4), (5, 5)):
        px(im, x, y, YELLOW)
    add("JumperCables", im)

    im = icon_canvas()                                # Prayer Beads: a loop of beads with a gold cross
    for k in range(9):
        ang = k * math.tau / 9 + 0.35
        x, y = 5.0 + math.cos(ang) * 3.8, 4.0 + math.sin(ang) * 3.4
        rect(im, round(x), round(y), round(x) + 1, round(y) + 1, SKIN); px(im, round(x) + 1, round(y) + 1, TAN)
    rect(im, 5, 7, 6, 11, YELLOW); line(im, 4, 9, 7, 9, YELLOW); px(im, 6, 11, MUSTARD)
    add("PrayerBeads", im)

    im = icon_canvas()                                # Whetstone: a blade drawn over a stone, sparks flying
    poly(im, [(0.5, 7.0), (9.0, 7.0), (11.0, 9.0), (11.0, 11.6), (2.5, 11.6), (0.5, 9.6)], GREY)
    poly(im, [(0.5, 7.0), (9.0, 7.0), (11.0, 9.0), (2.5, 9.0)], GREY_L)
    line(im, 2, 6, 8, 0, WHITE); line(im, 3, 6, 9, 0, ICE); line(im, 1, 7, 2, 7, BROWN)
    px(im, 9, 4, YELLOW); px(im, 10, 2, YELLOW); px(im, 10, 5, ORANGE); px(im, 7, 5, YELLOW)
    add("Whetstone", im)

    im = icon_canvas()                                # Loose Gravity: a ball afloat over a void ring
    ellipse(im, 5.5, 9.4, 5.2, 2.1, VIOLET_L)
    ellipse(im, 5.5, 9.4, 3.6, 1.1, PLUM)
    mini_ball(im, 5.5, 3.6, 3.0)
    for x in (1, 10):
        px(im, x, 6, VIOLET_L); px(im, x, 4, VIOLET_L)
    add("LooseGravity", im)

    im = icon_canvas()                                # Practice Swing: a club and the dotted arc of its swing
    for t in range(0, 11, 2):
        ang = math.pi * (0.95 + t * 0.09)
        px(im, round(5.5 + math.cos(ang) * 5), round(6.5 + math.sin(ang) * 5), YELLOW)
        px(im, round(5.5 + math.cos(ang) * 5), round(6.5 + math.sin(ang) * 5) + 1, ORANGE)
    line(im, 5, 5, 8, 9, GREY_L); rect(im, 8, 9, 11, 10, WHITE); line(im, 8, 10, 11, 10, GREY)
    line(im, 4, 4, 5, 5, BROWN)
    add("PracticeSwing", im)

    im = icon_canvas()                                # Matching Set: two of the same headcover
    for x, y in ((1, 1), (6, 3)):
        rect(im, x - 1, y - 1, x + 5, y + 8, K if x == 6 else CLEAR)
        rect(im, x + 1, y - 1, x + 3, y, WHITE)
        rect(im, x, y + 1, x + 4, y + 7, VIOLET_L)
        line(im, x, y + 3, x + 4, y + 3, YELLOW); line(im, x, y + 5, x + 4, y + 5, YELLOW)
    add("MatchingSet", im)
    return out


def sweet_strike():
    """Sweet Spot's hit: a four-point star flaring inside a green ring, 6 frames of 32x32."""
    frames = []
    for f in range(6):
        im = canvas(32, 32)
        ring = 4 + f * 2.2
        reach = (8, 14, 15, 12, 8, 0)[f]
        width = (3.0, 3.2, 2.4, 1.6, 0.9, 0)[f]
        for y in range(32):
            for x in range(32):
                dx, dy = x - 15.5, y - 15.5
                d = math.hypot(dx, dy)
                if ring - (2.2 if f < 3 else 1.2) < d <= ring and not (f >= 4 and (x + y) % 3 == 0):
                    px(im, x, y, LIME if f < 3 else GREEN)
                along, across = max(abs(dx), abs(dy)), min(abs(dx), abs(dy))
                if reach and along < reach and across < width * (1 - along / reach) + 0.4:
                    px(im, x, y, WHITE if across < width * 0.5 * (1 - along / reach) + 0.2 else YELLOW)
        for k in range(8):                                    # sparks thrown outwards
            ang = k * math.tau / 8 + math.pi / 8
            r = 6 + f * 2
            if f < 5:
                px(im, round(15.5 + math.cos(ang) * r), round(15.5 + math.sin(ang) * r), YELLOW if f < 3 else GREEN)
        frames.append(im)
    return frames


def sweet_aura(size=20, mid=YELLOW, base=LIME):
    """A ring round the ball (Sweet Spot's bonus is ready; Grace's shield; Block): 4 frames, a glint running round it."""
    frames = []
    c = size / 2 - 0.5
    for f in range(4):
        im = canvas(size, size)
        for y in range(size):
            for x in range(size):
                d = math.hypot(x - c, y - c)
                if c - 1.9 <= d <= c - 0.7:
                    ang = (math.degrees(math.atan2(y - c, x - c)) - f * 22.5) % 90
                    px(im, x, y, WHITE if ang < 18 else (mid if ang < 40 else base))
        frames.append(im)
    return frames


# ---------------------------------------------------------------- AoE projectile blessings
def fireball():
    """Fireball: a fireball flying right with a flickering tail (3 frames, rotated in code)."""
    frames = []
    for f in range(3):
        im = canvas()
        for t in range(8):                            # the tail: a tapering, wavering flame trailing left
            x = 7 - t
            half = 2.6 * (1.0 - t / 8.5)
            cy = 7.5 + math.sin(t * 1.1 + f * 2.1) * 0.5 * (t / 4)
            for y in range(16):
                d = abs(y - cy)
                if d <= half:
                    px(im, x, y, ORANGE if (d < half * 0.5 and t < 5) else RED)
        disc(im, 9.5, 7.5, 3.1, RED)
        disc(im, 9.8, 7.5, 2.3, ORANGE)
        disc(im, 10.1, 7.3, 1.3, YELLOW)
        px(im, 10 + (f % 2), 7, WHITE)
        outline(im, K)
        frames.append(im)
    return frames


def ice_shard():
    """Ice Shards: an icicle flying right (rotated in code to face its direction)."""
    im = canvas()
    poly(im, [(1.5, 5.0), (5.0, 4.5), (14.5, 7.5), (5.0, 10.5), (1.5, 10.0)], CYAN)
    poly(im, [(2.5, 5.6), (5.0, 5.4), (13.0, 7.4), (2.5, 7.4)], ICE)
    line(im, 4, 6, 11, 7, WHITE)
    rect(im, 2, 9, 4, 9, BLUE)
    return [outline(im)]


def icicle_drop():
    """Cold Snap: a shadow grows, an icicle drops onto it and shatters (9 frames, 16x40; it lands on frame 6)."""
    frames = []
    ground = 34                                        # the row it lands on (the sheet's pivot)
    for f in range(9):
        im = canvas(16, 40)
        if f < 7:
            half = [1.5, 2.2, 3.0, 3.6, 4.2, 4.8, 4.8][f]
            ellipse(im, 7.5, ground, half, half * 0.45, shadow())
        if 3 <= f <= 6:
            tip = [14, 21, 28, ground][f - 3]
            ice = canvas(16, 40)
            poly(ice, [(4.5, tip - 11), (10.5, tip - 11), (7.5, tip)], CYAN)
            poly(ice, [(5.5, tip - 11), (8.0, tip - 11), (7.2, tip - 2)], ICE)
            line(ice, 6, tip - 10, 7, tip - 5, WHITE)
            im.alpha_composite(outline(ice))
        if f >= 6:
            r0 = [3.0, 4.5, 6.0][f - 6]
            for a in range(8):                         # splinters flying off
                ang = a * math.tau / 8 + 0.3
                x, y = 7.5 + math.cos(ang) * r0, ground - 1 + math.sin(ang) * r0 * 0.6
                px(im, round(x), round(y), WHITE if a % 2 else CYAN)
                if f < 8:
                    px(im, round(x), round(y) - 1, ICE)
        if f == 7:
            ellipse(im, 7.5, ground - 1, 2.6, 1.6, ICE)
            px(im, 7, ground - 2, WHITE)
        frames.append(im)
    return frames


def snow_wave():
    """Avalanche: one tile of the rolling snow front, billowing up and settling (5 frames, 24x24)."""
    frames = []
    r = rng("snow_wave")
    puffs = [(r.uniform(-6, 6), r.uniform(-3, 4), r.uniform(2.6, 4.2)) for _ in range(8)]
    for f in range(5):
        im = canvas(24, 24)
        grow = [0.7, 1.0, 1.1, 1.0, 0.8][f]
        lift = [1, 3, 3, 1, 0][f]
        for (colour, dy, shrink) in ((CYAN, 1.5, 0.0), (ICE, 0.5, 0.4), (WHITE, -0.8, 1.3)):
            for (x, y, s) in puffs:
                if s * grow - shrink > 0.5:
                    disc(im, 11.5 + x, 12 + y - lift + dy, s * grow - shrink, colour)
        if f >= 3:                                     # break up as it settles
            for y in range(24):
                for x in range(24):
                    if ((x + y * 2) % 4 if f == 3 else (x + y) % 2) == 0:
                        px(im, x, y, CLEAR)
        frames.append(im)
    return frames


def ice_hit():
    """A small shatter of ice where a shard lands (4 frames)."""
    frames = []
    im = canvas()
    poly(im, [(7.5, 3.5), (10.5, 7.5), (7.5, 11.5), (4.5, 7.5)], ICE)
    poly(im, [(7.5, 5.5), (9.0, 7.5), (7.5, 9.5), (6.0, 7.5)], WHITE)
    frames.append(im)
    for f, (r0, r1) in enumerate(((2, 4), (4, 6), (5, 7))):
        im = canvas()
        for a in range(6):
            ang = a * math.tau / 6 + 0.35 + f * 0.15
            for t in range(r0, r1):
                c = WHITE if t == r0 and f == 0 else (ICE if t < r1 - 1 else CYAN)
                if f == 2 and t % 2:
                    continue
                px(im, round(7.5 + math.cos(ang) * t), round(7.5 + math.sin(ang) * t), c)
        if f == 0:
            disc(im, 7.5, 7.5, 1.0, WHITE)
        frames.append(im)
    return frames


def ball_lightning():
    """Ball Lightning: a crackling orb of lightning (4 frames)."""
    frames = []
    for f in range(4):
        im = canvas()
        r = rng(f"ball_lightning{f}")
        disc(im, 7.5, 7.5, 3.6, BLUE)
        disc(im, 7.5, 7.5, 2.8, CYAN)
        disc(im, 7.3, 7.3, 1.8, ICE)
        disc(im, 7.0, 7.0, 0.9, WHITE)
        for k in range(3):                            # little arcs crackling off the surface
            ang = r.uniform(0, math.tau)
            x, y = 7.5 + math.cos(ang) * 3.4, 7.5 + math.sin(ang) * 3.4
            for t in range(3):
                jog = 0.7 if (t + k) % 2 else -0.7
                x += math.cos(ang) * 1.0 - math.sin(ang) * jog
                y += math.sin(ang) * 1.0 + math.cos(ang) * jog
                px(im, round(x), round(y), WHITE if t == 0 else (YELLOW if t == 1 else CYAN))
        outline(im, K)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- counterpart blessings (families)
def fire_patch():
    """Fire Trail: little flames on the ground (3 frames, cycled in code so they flicker)."""
    frames = []
    for v in range(3):
        r = rng(f"fire_patch{v}")
        im = canvas()
        for _ in range(16):                            # scorched, glowing ground
            a = r.uniform(0, math.tau)
            d = r.uniform(0, 5.0) ** 0.9
            x, y = round(7.5 + math.cos(a) * d), round(9.0 + math.sin(a) * d * 0.6)
            px(im, x, y, RED_D if r.random() < 0.6 else RED)
        for k in range(3):                             # three tongues of flame, rising and leaning
            cx = 4.5 + k * 3.0 + r.uniform(-0.6, 0.6)
            h = r.uniform(4.0, 6.5)
            lean = r.uniform(-0.8, 0.8)
            for t in range(int(h)):
                y = 10 - t
                half = 1.6 * (1.0 - t / h)
                x0 = cx + lean * t / h
                for x in range(16):
                    if abs(x - x0) <= half + 0.2:
                        c = YELLOW if (t < h * 0.35 and abs(x - x0) < half * 0.5) else (ORANGE if t < h * 0.75 else RED)
                        px(im, x, y, c)
        frames.append(im)
    return frames


def static_patch():
    """Static Trail: scorched ground with sparks crackling over it (3 frames, cycled in code)."""
    frames = []
    for v in range(3):
        r = rng(f"static_patch{v}")
        im = canvas()
        for _ in range(14):
            a = r.uniform(0, math.tau)
            d = r.uniform(0, 5.0) ** 0.9
            x, y = round(7.5 + math.cos(a) * d), round(7.5 + math.sin(a) * d * 0.8)
            px(im, x, y, INDIGO if r.random() < 0.6 else BLUE_D)
        for k in range(2):                             # two little zig-zag sparks
            x, y = r.uniform(3, 12), r.uniform(4, 11)
            ang = r.uniform(0, math.tau)
            for t in range(5):
                jog = 0.8 if t % 2 else -0.8
                x += math.cos(ang) * 1.0 - math.sin(ang) * jog
                y += math.sin(ang) * 1.0 + math.cos(ang) * jog
                px(im, round(x), round(y), WHITE if t == 2 else (YELLOW if t % 2 else CYAN))
        frames.append(im)
    return frames


def stored_charge():
    """Overcharge: a spark held on the ball (3 frames)."""
    frames = []
    for (arm, diag) in ((2, 0), (1, 1), (3, 0)):
        im = canvas()
        for t in range(1, arm + 1):
            for (dx, dy) in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                px(im, 7 + dx * t, 7 + dy * t, YELLOW if t == 1 else CYAN)
        if diag:
            for (dx, dy) in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
                px(im, 7 + dx, 7 + dy, CYAN)
        px(im, 7, 7, WHITE)
        frames.append(im)
    return frames


def tesla_node():
    """Tesla Coil: a brass node the beam runs to, sparking (4 frames)."""
    frames = []
    for f in range(4):
        im = canvas()
        disc(im, 7.5, 7.5, 2.5, MUSTARD)
        disc(im, 7.2, 7.2, 1.7, YELLOW)
        px(im, 6, 6, WHITE); px(im, 7, 6, WHITE)
        outline(im)
        ang = f * math.tau / 4 + 0.5
        for (t, c) in ((4.5, WHITE), (5.5, CYAN)):    # a spark jumping round it
            px(im, round(7.5 + math.cos(ang) * t), round(7.5 + math.sin(ang) * t), c)
            px(im, round(7.5 - math.cos(ang) * t), round(7.5 - math.sin(ang) * t), c)
        frames.append(im)
    return frames


def frost_crystal():
    """Frost Orbit: a spinning ice crystal (4 frames)."""
    frames = []
    for f in range(4):
        im = canvas()
        w = [2.6, 1.6, 0.7, 1.6][f]                    # the diamond turns edge-on and back
        poly(im, [(7.5, 3.0), (7.5 + w, 7.5), (7.5, 12.0), (7.5 - w, 7.5)], CYAN)
        if w > 1.0:
            poly(im, [(7.5, 4.0), (7.5 + w * 0.5, 7.5), (7.5, 8.5), (7.5 - w * 0.6, 7.5)], ICE)
        px(im, 7, 5, WHITE)
        if f == 0:                                     # a glint
            px(im, 10, 4, WHITE); px(im, 11, 3, ICE)
        outline(im, K)
        frames.append(im)
    return frames


def orbit_blade():
    """Whirling Blades: a curved two-edged blade (spun in code; 1 frame)."""
    im = canvas()
    for t in range(-6, 7):                             # an S-curve of steel through the centre
        bend = math.sin(t / 6.0 * math.pi) * 1.6
        x, y = 7.5 + t * 0.85, 7.5 + bend
        disc(im, x, y, 1.15 if abs(t) < 5 else 0.7, GREY_L)
    for t in range(-5, 6):
        bend = math.sin(t / 6.0 * math.pi) * 1.6
        px(im, round(7.5 + t * 0.85), round(7.5 + bend - 0.6), WHITE)
    disc(im, 7.5, 7.5, 1.4, BROWN)
    px(im, 7, 7, YELLOW)
    return [outline(im)]


def caltrop():
    """Caltrops: a four-spiked steel star lying on the grass (2 ways up)."""
    frames = []
    for up in (True, False):
        im = canvas()
        tips = [(7.5, 2.5), (2.5, 11), (12.5, 11), (9, 12.5)] if up else [(3, 3.5), (12.5, 4), (7, 13), (11.5, 11)]
        for i, (x, y) in enumerate(tips):
            line(im, 7, 8, x, y, WHITE if i == 0 else GREY_L)
            line(im, 8, 8, x, y, GREY_L if i < 2 else GREY)
        rect(im, 7, 7, 8, 8, GREY)
        px(im, 7, 7, WHITE)
        frames.append(outline(im))
    return frames


def smite_beam():
    """Smite: a pillar of light standing on its target (5 frames, 16x64, pivot at the bottom)."""
    frames = []
    widths = [1.0, 3.6, 5.0, 3.4, 1.6]
    for f, half in enumerate(widths):
        im = canvas(16, 64)
        for y in range(64):
            taper = 1.0 if y > 8 else 0.6 + y / 20.0   # a little narrower at the top
            for x in range(16):
                d = abs(x - 7.5)
                if d <= half * taper:
                    core = d <= half * taper * 0.45
                    px(im, x, y, WHITE if core else (YELLOW if f < 3 else SKIN))
        for y in range(56, 64):                        # the splash of light at the base
            spread = (y - 55) * (0.6 + f * 0.25)
            for x in range(16):
                if abs(x - 7.5) <= half + spread and not get(im, x, y)[3]:
                    px(im, x, y, SKIN if (x + y + f) % 2 else YELLOW)
        if f >= 3:                                     # break up as it fades
            for y in range(64):
                for x in range(16):
                    if (x + y // 2 + f) % 3 == 0:
                        px(im, x, y, CLEAR)
        frames.append(im)
    return frames


def void_swirl(core=0.0):
    """Gravity Well: spiral arms winding in on the ground (4 frames, 48x48). With a core, Black Hole's vortex."""
    frames = []
    size, c = 48, 23.5
    for f in range(4):
        im = canvas(size, size)
        for y in range(size):
            for x in range(size):
                d = math.hypot(x - c, y - c)
                if d > 22.6:
                    continue
                arm = (math.atan2(y - c, x - c) / math.tau * 3 + d / 11.0 + f / 4.0) % 1.0   # 3 arms, turning
                if d <= core:
                    px(im, x, y, BLACK)
                elif d <= core + 1.6 and core:
                    px(im, x, y, WHITE if arm < 0.5 else EVO_PINK)
                elif arm < 0.2:
                    px(im, x, y, EVO_PINK if d < 12 else VIOLET_L)
                elif arm < 0.36:
                    px(im, x, y, VIOLET)
                elif d >= 21.2:
                    px(im, x, y, VIOLET)
                else:
                    px(im, x, y, NAVY[:3] + (150 if core else 100,))
        frames.append(im)
    return frames


def void_burst():
    """A well collapsing, a wormhole opening: the frost nova ring in violet."""
    return [recolor(f, {ICE: EVO_PINK, CYAN: VIOLET_L}) for f in frost_nova()]


def void_hit():
    """Void damage landing: the ice shatter in violet."""
    return [recolor(f, {CYAN: VIOLET_L, ICE: EVO_PINK}) for f in ice_hit()]


def mark_sigil():
    """Marked: an eye over the enemy's head (3 frames: open, open, glinting)."""
    frames = []
    for f in range(3):
        im = canvas()
        poly(im, [(2, 7.5), (7.5, 3.5), (13, 7.5), (7.5, 11.5)], EVO_PINK if f == 2 else VIOLET_L)
        disc(im, 7.5, 7.5, 2.4, WHITE)
        rect(im, 7, 6, 8, 9, VIOLET)
        frames.append(outline(im))
    return frames


def blizzard_circle():
    """Blizzard: a swirl of snow on the ground (3 frames, 48x48), the snow drifting round."""
    frames = []
    size, c = 48, 23.5
    r = rng("blizzard")
    flakes = [(r.uniform(0, math.tau), r.uniform(3, 19)) for _ in range(34)]
    for f in range(3):
        im = canvas(size, size)
        for y in range(size):
            for x in range(size):
                d = math.hypot(x - c, y - c)
                if 21.0 <= d <= 22.6:
                    a = math.atan2(y - c, x - c)
                    k = int((a + math.pi) / math.tau * 18 + f) % 3
                    px(im, x, y, [ICE, CYAN, WHITE][k])
                elif d < 21.0 and (x * 7 + y * 3) % 23 == 0:
                    px(im, x, y, (203, 219, 252, 110))  # faint frost inside
        for (a, d) in flakes:                          # flakes swirl round the centre
            ang = a + f * 0.35 * (22 - d) / 22
            x, y = round(c + math.cos(ang) * d), round(c + math.sin(ang) * d)
            px(im, x, y, WHITE)
            if d > 9:
                tail = ang - 0.18
                px(im, round(c + math.cos(tail) * d), round(c + math.sin(tail) * d), ICE)
        frames.append(im)
    return frames


# ---------------------------------------------------------------- pro shop stock
# Ball finishes. Per skin: highlight, body, dimpled body, shade, dimpled shade, then the sink
# animation's mid, deep and well colours. Classic reproduces the original ball exactly.
BALL_SKINS = [
    ("Classic",   (WHITE, ICE, BALL_D, BALL_C, GREY_L, GREY, GREY_DD, SLATE)),
    ("Neon",      (hexc("e2f9b8"), LIME, hexc("88d447"), GREEN, hexc("58a028"), OLIVE, hexc("3a4f26"), SLATE)),
    ("Bubblegum", (hexc("ffe0ee"), hexc("f4a7c8"), hexc("ea92b9"), hexc("d77bba"), hexc("bd65a2"), VIOLET, PLUM, hexc("2a1a28"))),
    ("Midnight",  (SKY, BLUE, hexc("4d5ecb"), INDIGO, hexc("34345f"), hexc("2c2c55"), NAVY, hexc("161421"))),
    ("Crystal",   (WHITE, hexc("b4eaf5"), hexc("97dcec"), CYAN, hexc("4aaed0"), BLUE_D, hexc("24486a"), NAVY)),
    ("Ember",     (YELLOW, ORANGE, hexc("cf6420"), RED, RED_D, hexc("7a2424"), hexc("4e1a1e"), hexc("2a1418"))),
    ("Gold",      (hexc("fffbd6"), YELLOW, hexc("efd636"), hexc("dfaa2e"), hexc("c08c28"), MUSTARD, OLIVE_D, hexc("2e2a18"))),
    ("Stopwatch", (WHITE, WHITE, WHITE, ICE, ICE, GREY_L, GREY_D, SLATE)),   # and a dial: stopwatch_frame
]


def skin_frame(p, dx=0, dy=0):
    hi, body, dbody, shade, dshade = p[:5]
    im = ascii_img(BALL_BASE, {"K": K, "H": hi, "B": body, "S": shade}, ox=4, oy=4)
    dimple = {hi: body, body: dbody, dbody: shade, shade: dshade}
    for (x, y) in DIMPLES:
        bx, by = (x + dx) % 8, (y + dy) % 8
        c = get(im, 4 + bx, 4 + by)
        if c in dimple:
            px(im, 4 + bx, 4 + by, dimple[c])
    return im


def stopwatch_frame(p, turn):
    """A white dial with four ticks; the red hand goes round a quarter per roll frame."""
    im = skin_frame(p)
    for (x, y) in [(7, 5), (8, 5), (7, 10), (8, 10), (5, 7), (5, 8), (10, 7), (10, 8)]:
        px(im, x, y, GREY_L)
    dx, dy = [(0, -1), (1, 0), (0, 1), (-1, 0)][turn % 4]
    cx, cy = 7 + (dx > 0), 7 + (dy > 0)
    line(im, cx, cy, cx + 2 * dx, cy + 2 * dy, RED)
    px(im, 7, 7, SLATE); px(im, 8, 8, SLATE)
    return im


def ball_skins():
    """Per skin, 12 frames: 4 roll-x, 4 roll-y, 4 sink (the same layout as the original sheets)."""
    names, frames = [], []
    for skin_id, p in BALL_SKINS:
        body, shade, mid, deep, well = p[1], p[3], p[5], p[6], p[7]
        if skin_id == "Stopwatch":
            frames += [stopwatch_frame(p, f) for f in (0, 1, 2, 3, 0, 1, 2, 3, 0)]
        else:
            frames += [skin_frame(p, dx=2 * f) for f in range(4)]
            frames += [skin_frame(p, dy=-2 * f) for f in range(4)]
            frames.append(skin_frame(p))
        for r, b, rim in [(2.6, shade, mid), (1.7, mid, deep), (0.8, deep, well)]:
            im = canvas()
            disc(im, 7.5, 7.5, r, b)
            disc(im, 7.0, 7.0, r * 0.5, rim if r < 1 else body)
            frames.append(outline(im))
        names += [f"Skin_{skin_id}_X{f}" for f in range(4)]
        names += [f"Skin_{skin_id}_Y{f}" for f in range(4)]
        names += [f"Skin_{skin_id}_Sink{f}" for f in range(4)]
    return names, frames


# Hats are 16x20: the bottom 16 rows line up with the ball's 16x16 frame (pivot 0.5, 0.4), so a
# hat is a child of the ball's sprite and rides its squash and stretch. The ball's top row is y 8.
HAT_W, HAT_H = 16, 20
HAT_PIVOT = (0.5, 8 / HAT_H)


def ball_pixels_in_hat_frame():
    im = canvas(HAT_W, HAT_H)
    im.paste(skin_frame(BALL_SKINS[0][1]), (0, 4))
    return {(x, y) for y in range(HAT_H) for x in range(HAT_W) if im.getpixel((x, y))[3]}


def hat_finish(im):
    """Outline the hat, except where the outline would land on the ball (its own outline shows)."""
    ball = ball_pixels_in_hat_frame()
    src = im.copy()
    outline(im)
    for (x, y) in ball:
        if src.getpixel((x, y))[3] == 0:
            px(im, x, y, CLEAR)
    return im


def hats():
    out = []

    im = canvas(HAT_W, HAT_H)                         # Cap: red, brim to the right
    rect(im, 6, 5, 9, 5, RED)
    rect(im, 5, 6, 10, 8, RED)
    px(im, 7, 5, PINK); px(im, 6, 6, PINK); px(im, 6, 7, PINK)
    rect(im, 10, 6, 10, 8, RED_D)
    rect(im, 5, 9, 13, 9, RED_D)
    px(im, 7, 4, WHITE)                               # button
    out.append(("Hat_Cap", hat_finish(im)))

    im = canvas(HAT_W, HAT_H)                         # Beanie: blue, ribbed cuff, pompom
    rect(im, 6, 5, 9, 5, BLUE)
    rect(im, 5, 6, 10, 7, BLUE)
    px(im, 7, 5, SKY); px(im, 6, 6, SKY)
    for x in range(5, 11):
        for y in (8, 9):
            px(im, x, y, SKY if x % 2 == 0 else BLUE)
    rect(im, 7, 3, 8, 4, WHITE)
    px(im, 8, 4, ICE)
    out.append(("Hat_Beanie", hat_finish(im)))

    im = canvas(HAT_W, HAT_H)                         # Party hat: striped cone, pompom
    poly(im, [(7.5, 1.6), (4.6, 9.8), (10.4, 9.8)], hexc("d77bba"))
    for y in range(HAT_H):
        for x in range(HAT_W):
            if get(im, x, y)[3] and (x + y) % 3 == 0:
                px(im, x, y, YELLOW)
    rect(im, 7, 0, 8, 1, CYAN)
    px(im, 7, 0, WHITE)
    out.append(("Hat_Party", hat_finish(im)))

    im = canvas(HAT_W, HAT_H)                         # Top hat: tall and black, red band
    rect(im, 5, 1, 10, 8, NAVY)
    rect(im, 6, 1, 6, 6, INDIGO)
    rect(im, 5, 7, 10, 7, RED)
    rect(im, 3, 9, 12, 9, NAVY)
    rect(im, 3, 8, 4, 8, NAVY); rect(im, 11, 8, 12, 8, NAVY)
    out.append(("Hat_TopHat", hat_finish(im)))

    im = canvas(HAT_W, HAT_H)                         # Crown: gold, three points, two gems
    for x in (5, 10):
        px(im, x, 4, YELLOW)
    rect(im, 7, 3, 8, 4, YELLOW)
    rect(im, 5, 5, 10, 8, YELLOW)
    rect(im, 5, 8, 10, 8, hexc("dfaa2e"))
    px(im, 6, 6, RED); px(im, 9, 6, SKY)
    px(im, 7, 3, WHITE); px(im, 5, 4, WHITE)
    out.append(("Hat_Crown", hat_finish(im)))

    im = canvas(HAT_W, HAT_H)                         # Goose: sat on the ball, looking right
    rect(im, 4, 6, 10, 8, BROWN)
    rect(im, 5, 9, 9, 9, BROWN)
    rect(im, 5, 6, 8, 7, BROWN_D)                     # folded wing
    rect(im, 9, 8, 10, 8, TAN)
    rect(im, 3, 5, 4, 6, WHITE); px(im, 2, 5, NAVY)   # rump and tail
    rect(im, 10, 3, 11, 7, NAVY)                      # neck and head
    rect(im, 10, 1, 12, 3, NAVY)
    px(im, 10, 3, WHITE); px(im, 11, 3, WHITE); px(im, 12, 1, WHITE)
    rect(im, 13, 2, 14, 2, ORANGE)
    out.append(("Hat_Goose", hat_finish(im)))
    return out


# Trails: 8x8 particles (centre pivot), drawn at the ball's 0.6 scale. Each trail has one or more
# colour variants of a 4-frame animation, named Trail_<Id>_<variant>_<frame>.
def trail_frames():
    trails = {}

    def frame():
        return canvas(8, 8)

    def star(size, core, arm, arm2=None):
        im = frame()
        px(im, 4, 4, core)
        for d in range(1, size + 1):
            c = arm if d == 1 or arm2 is None else arm2
            for (dx, dy) in ((d, 0), (-d, 0), (0, d), (0, -d)):
                px(im, 4 + dx, 4 + dy, c)
        return im

    sparkle = [star(2, WHITE, YELLOW, ORANGE), star(1, WHITE, YELLOW), star(0, YELLOW, YELLOW), frame()]
    px(sparkle[3], 4, 4, hexc("fbf236", 150))
    trails["Sparkle"] = [sparkle]

    def ring(r, c, glint):
        im = frame()
        for y in range(8):
            for x in range(8):
                if abs(math.hypot(x - 3.5, y - 3.5) - r) <= 0.5:
                    px(im, x, y, c)
        if glint:
            px(im, 2, 2, WHITE)
        return im

    pop1, pop2 = frame(), frame()
    for (dx, dy) in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        px(pop1, round(3.5 + dx * 2), round(3.5 + dy * 2), ICE)
        px(pop2, round(3.5 + dx * 3), round(3.5 + dy * 3), hexc("5fcde4", 150))
    trails["Bubbles"] = [[ring(1.6, CYAN, True), ring(2.2, CYAN, True), pop1, pop2]]

    f0 = frame(); disc(f0, 3.5, 4.5, 1.8, ORANGE); disc(f0, 3.5, 5.0, 0.9, YELLOW); px(f0, 3, 2, ORANGE)
    f1 = frame(); disc(f1, 3.5, 4.0, 1.4, ORANGE); px(f1, 3, 4, YELLOW); px(f1, 4, 4, YELLOW)
    f2 = frame(); disc(f2, 3.5, 3.5, 1.0, RED)
    f3 = frame(); rect(f3, 3, 2, 4, 3, hexc("696a6a", 160))
    trails["Flame"] = [[f0, f1, f2, f3]]

    confetti = []
    for c in (PINK, YELLOW, LIME, SKY, hexc("d77bba")):
        shapes = [((3, 3), (4, 3)), ((3, 3), (4, 4)), ((4, 3), (4, 4)), ((4, 3), (3, 4))]
        frames = []
        for f, pts in enumerate(shapes):
            im = frame()
            fall = (0, 1, 1, 2)[f]
            for (x, y) in pts:
                px(im, x, y + fall, c if f < 3 else (c[0], c[1], c[2], 150))
            frames.append(im)
        confetti.append(frames)
    trails["Confetti"] = confetti

    rainbow = []
    for c in (PINK, ORANGE, YELLOW, LIME, SKY, hexc("9a6ad6")):
        a = frame(); rect(a, 2, 2, 5, 5, c); [px(a, x, y, CLEAR) for x, y in ((2, 2), (5, 2), (2, 5), (5, 5))]
        b = frame(); rect(b, 3, 2, 3, 4, c); rect(b, 2, 3, 4, 3, c); rect(b, 3, 3, 4, 4, c)
        d = frame(); rect(d, 3, 3, 4, 4, c)
        e = frame(); px(e, 3, 3, (c[0], c[1], c[2], 160))
        rainbow.append([a, b, d, e])
    trails["Rainbow"] = rainbow
    return trails


TRAIL_ORDER = ["Sparkle", "Bubbles", "Flame", "Confetti", "Rainbow"]


def trails_sheet():
    trails = trail_frames()
    names, frames = [], []
    for trail_id in TRAIL_ORDER:
        for v, variant in enumerate(trails[trail_id]):
            for f, im in enumerate(variant):
                names.append(f"Trail_{trail_id}_{v}_{f}")
                frames.append(im)
    return names, frames


def trail_icons():
    """24x16 shop previews: the classic ball rolling right with its trail behind it."""
    trails = trail_frames()
    ball = skin_frame(BALL_SKINS[0][1])
    out = []
    for trail_id in TRAIL_ORDER:
        variants = trails[trail_id]
        im = canvas(24, 16)
        if trail_id == "Rainbow":                     # a continuous ribbon
            spots = [(8 - k * 2, 4, min(2, k // 3)) for k in range(7)]
        else:                                         # (x, y, frame): fading out behind the ball
            spots = [(7, 4, 0), (4, 2, 0), (2, 5, 1), (-1, 3, 2)]
        for k in range(len(spots) - 1, -1, -1):
            x, y, f = spots[k]
            im.alpha_composite(variants[k % len(variants)][f], (max(0, x), y))
        im.alpha_composite(ball, (8, 0))
        out.append((f"TrailIcon_{trail_id}", im))
    return out


# Shop slot: 30x32 card in the choice cards' style, with a preview well at the top (wide enough
# for a 24x16 trail preview). ShopScreen.cs places its text and previews on these numbers.
SLOT_W, SLOT_H = 30, 32
SLOT_WELL = (3, 3, 26, 19)        # inclusive x0, y0, x1, y1


def shop_slot_layers():
    mask = set()
    for y in range(1, SLOT_H - 1):
        for x in range(1, SLOT_W - 1):
            if min(x - 1, SLOT_W - 2 - x) + min(y - 1, SLOT_H - 2 - y) >= 2:
                mask.add((x, y))
    dist = card_rings(mask)
    base, rim, glow = canvas(SLOT_W, SLOT_H), canvas(SLOT_W, SLOT_H), canvas(SLOT_W, SLOT_H)
    for (x, y), d in dist.items():
        if d == 0:
            px(base, x, y, K)
        elif d == 1:
            px(rim, x, y, grey(0.95 if (y <= 2 or x <= 2) else 0.62))
        else:
            px(base, x, y, CARD_BODY)
    x0, y0, x1, y1 = SLOT_WELL
    rect(base, x0, y0, x1, y1, CARD_SOCKET)
    for x in range(x0, x1 + 1):
        px(base, x, y0, K)                            # dark lip along the top
        px(rim, x, y1 + 1, grey(0.75))                # lit ledge under the well
    for y in range(y0, y1 + 1):
        px(base, x0, y, K)
    px(base, x0 + 2, y0 + 2, hexc("2d2b45")); px(base, x0 + 3, y0 + 2, hexc("2d2b45")); px(base, x0 + 2, y0 + 3, hexc("2d2b45"))
    for y in range(SLOT_H):
        for x in range(SLOT_W):
            if (x, y) not in mask and any((x + dx, y + dy) in mask for dx in (-1, 0, 1) for dy in (-1, 0, 1)):
                px(glow, x, y, WHITE)
    return [base, rim, glow]


def shop_icons():
    """12x12 icons for the permanent upgrades."""
    out = []

    im = icon_canvas()                                # Conditioning: a heart with a plus
    heart = ascii_img([".RR.RR.", "RRRRRRR", "RRRRRRR", ".RRRRR.", "..RRR..", "...R..."],
                      {"R": RED}, w=12, h=12, ox=1, oy=3)
    im.alpha_composite(heart)
    px(im, 2, 4, PINK); px(im, 3, 4, PINK); px(im, 2, 5, PINK)
    rect(im, 9, 0, 9, 4, LIME); rect(im, 7, 2, 11, 2, LIME)
    out.append(("Icon_Conditioning", outline(im)))

    im = icon_canvas()                                # Range Practice: a bucket of balls
    mini_ball(im, 3.5, 4.0, 1.9); mini_ball(im, 8.0, 4.0, 1.9); mini_ball(im, 5.8, 2.6, 1.9)
    poly(im, [(1.0, 5.5), (11.0, 5.5), (9.6, 11.0), (2.4, 11.0)], GREY)
    rect(im, 2, 6, 9, 6, GREY_L)
    rect(im, 3, 8, 8, 8, ORANGE)
    out.append(("Icon_RangePractice", outline(im)))

    im = icon_canvas()                                # Caddie: a golf bag with clubs
    line(im, 4, 0, 4, 4, GREY_L); line(im, 6, 1, 6, 4, GREY_L); line(im, 8, 0, 8, 4, GREY_L)
    px(im, 3, 0, GREY_L); px(im, 9, 0, GREY_L); px(im, 5, 1, GREY_L)
    rect(im, 3, 4, 8, 11, RED)
    rect(im, 3, 4, 8, 4, RED_D)
    rect(im, 4, 5, 4, 10, PINK)
    rect(im, 3, 8, 8, 8, WHITE)
    rect(im, 9, 6, 9, 9, BROWN)                       # strap
    out.append(("Icon_Caddie", outline(im)))

    im = icon_canvas()                                # Mulligan: a ball inside a turning arrow
    for a in range(0, 300, 6):
        t = math.radians(a - 60)
        px(im, round(5.5 + math.cos(t) * 4.6), round(5.5 + math.sin(t) * 4.6), LIME)
    t = math.radians(-60)
    hx, hy = round(5.5 + math.cos(t) * 4.6), round(5.5 + math.sin(t) * 4.6)
    for (dx, dy) in ((-2, 0), (-1, 0), (0, 1), (0, 2), (-1, 1)):
        px(im, hx + dx, hy + dy, LIME)
    mini_ball(im, 5.5, 5.5, 2.4)
    out.append(("Icon_Mulligan", outline(im)))

    # Phase 7d upgrade board.
    im = icon_canvas()                                # Tough Love: a heart dropping into the cup
    rect(im, 1, 9, 10, 11, GRASS_M)
    rect(im, 0, 10, 11, 10, GRASS_M)
    rect(im, 1, 11, 10, 11, GRASS_D)
    rect(im, 3, 10, 8, 10, NAVY)
    rect(im, 4, 9, 7, 9, NAVY)
    heart = ascii_img([".RR.RR.", "RPRRRRR", "RRRRRRR", ".RRRRR.", "..RRR..", "...R..."],
                      {"R": PINK, "P": WHITE}, w=12, h=12, ox=2, oy=0)
    im.alpha_composite(heart)
    out.append(("Icon_ToughLove", outline(im)))

    im = icon_canvas()                                # Study Hall: an open book
    poly(im, [(0.5, 2.5), (5.5, 3.5), (5.5, 11.0), (0.5, 10.0)], BLUE)
    poly(im, [(6.0, 3.5), (11.0, 2.5), (11.0, 10.0), (6.0, 11.0)], BLUE)
    poly(im, [(1.5, 2.0), (5.5, 3.0), (5.5, 9.8), (1.5, 8.8)], ICE)
    poly(im, [(6.0, 3.0), (10.0, 2.0), (10.0, 8.8), (6.0, 9.8)], WHITE)
    for y in (4, 6):
        line(im, 2, y, 4, y + 1, GREY_L); line(im, 7, y + 1, 9, y, GREY_L)
    out.append(("Icon_StudyHall", outline(im)))

    im = icon_canvas()                                # Luck: a four-leaf clover
    line(im, 6, 6, 8, 11, OLIVE)
    for (cx, cy) in ((3.4, 2.9), (8.2, 2.9), (3.4, 7.5), (8.2, 7.5)):
        disc(im, cx, cy, 2.0, GREEN)
        px(im, round(cx - 1), round(cy - 1), LIME)
    rect(im, 5, 4, 6, 6, GREEN)
    out.append(("Icon_Luck", outline(im)))

    im = icon_canvas()                                # Starting Gold: a coin pouch
    poly(im, [(3.0, 4.0), (8.0, 4.0), (10.5, 8.0), (9.0, 11.0), (2.0, 11.0), (0.5, 8.0)], TAN)
    rect(im, 2, 9, 9, 10, BROWN)
    poly(im, [(3.5, 1.0), (7.5, 1.0), (6.5, 3.0), (4.5, 3.0)], TAN)
    rect(im, 4, 3, 7, 3, BROWN_D)
    disc(im, 8.6, 8.4, 2.4, YELLOW)
    px(im, 8, 7, WHITE); rect(im, 9, 8, 9, 9, MUSTARD)
    out.append(("Icon_StartingGold", outline(im)))

    im = icon_canvas()                                # Rerolls: a die with a turning arrow
    rect(im, 1, 4, 7, 10, WHITE)
    rect(im, 1, 10, 7, 10, GREY_L)
    for (x, y) in ((2, 5), (4, 7), (6, 9), (6, 5), (2, 9)):
        px(im, x, y, NAVY)
    for a in range(200, 360, 8):
        t = math.radians(a)
        px(im, round(7.0 + math.cos(t) * 3.4), round(4.5 + math.sin(t) * 3.4), CYAN)
    rect(im, 9, 4, 11, 4, CYAN); px(im, 10, 5, CYAN)
    out.append(("Icon_Rerolls", outline(im)))

    im = icon_canvas()                                # Banish: a card struck through
    rect(im, 2, 1, 8, 10, VIOLET)
    rect(im, 3, 2, 7, 9, PLUM)
    for i in range(8):
        px(im, 2 + i, 2 + i, PINK); px(im, 3 + i, 2 + i, PINK)
        px(im, 9 - i, 2 + i, PINK); px(im, 10 - i, 2 + i, PINK)
    out.append(("Icon_Banish", outline(im)))

    im = icon_canvas()                                # Head Start: a blessing card with an up arrow
    rect(im, 1, 2, 7, 11, VIOLET)
    rect(im, 2, 3, 6, 10, PLUM)
    for (x, y) in ((4, 4), (4, 5), (4, 7), (4, 8), (2, 6), (3, 6), (5, 6), (6, 6)):
        px(im, x, y, YELLOW)
    px(im, 4, 6, WHITE)
    poly(im, [(9.5, 0.5), (12.0, 3.5), (7.0, 3.5)], LIME)
    rect(im, 9, 3, 10, 7, LIME)
    out.append(("Icon_HeadStart", outline(im)))

    return out


# ---------------------------------------------------------------- run rewards (Phase 7b)
# Icons for doorway rewards and the Caddie Shack (12x12, like the card icons),
# elite trait markers (9x9, shown over an elite's head), and the world sprites: the chest an elite
# drops, the plate a room reward sits on, the sign by a rewarding room's doorway, and the Tee Bomb.
def reward_icons():
    out = []

    im = icon_canvas()                                # Gold: two stacks of coins
    for (cx, top, n) in ((3.0, 5.0, 3), (8.0, 3.0, 4)):
        for i in range(n):
            y = top + (n - 1 - i) * 2.0 + 2.0
            ellipse(im, cx, y + 0.6, 2.6, 1.3, MUSTARD)
            ellipse(im, cx, y - 0.2, 2.6, 1.1, YELLOW)
        px(im, round(cx - 1), round(top + 1.6), WHITE)
    out.append(("Reward_Gold", outline(im)))

    im = ascii_img([".RR.RR.", "RPRRRRR", "RPRRRRR", "RRRRRRR", ".RRRRR.", "..RRR..", "...R..."],
                   {"R": RED, "P": PINK}, w=12, h=12, ox=2, oy=2)      # Heal: a heart
    shade_bottom(im, RED_D)
    out.append(("Reward_Heal", outline(im)))

    im = ascii_img([".RR.RR.", "RPRRRRR", "RPRRRRR", "RRRRRRR", ".RRRRR.", "..RRR..", "...R..."],
                   {"R": RED, "P": PINK}, w=12, h=12, ox=0, oy=1)      # Full Heal: a heart and a big plus
    shade_bottom(im, RED_D)
    rect(im, 8, 5, 9, 11, LIME); rect(im, 6, 7, 11, 8, LIME)
    out.append(("Reward_FullHeal", outline(im)))

    im = icon_canvas()                                # Blessing hand: a card with a sparkle
    rect(im, 2, 1, 9, 10, VIOLET)
    rect(im, 3, 2, 8, 9, PLUM)
    for (x, y) in ((5, 3), (5, 4), (5, 6), (5, 7), (3, 5), (4, 5), (6, 5), (7, 5)):
        px(im, x, y, YELLOW)
    px(im, 5, 5, WHITE)
    px(im, 2, 1, hexc("a36bbd"))
    out.append(("Reward_Blessing", outline(im)))

    im = icon_canvas()                                # Favor hand: a rosette with ribbons
    poly(im, [(3.0, 6.0), (5.0, 6.0), (4.0, 11.5), (2.5, 10.0)], BLUE)
    poly(im, [(6.5, 6.0), (8.5, 6.0), (9.0, 10.0), (7.5, 11.5)], BLUE)
    disc(im, 5.8, 4.6, 4.0, SKY)
    disc(im, 5.8, 4.6, 2.6, YELLOW)
    px(im, 5, 3, WHITE)
    out.append(("Reward_Favor", outline(im)))

    im = icon_canvas()                                # Chest
    rect(im, 1, 5, 10, 10, BROWN)
    rect(im, 1, 2, 10, 4, TAN)
    rect(im, 2, 1, 9, 1, TAN)
    line(im, 1, 5, 10, 5, BROWN_D)
    rect(im, 1, 10, 10, 10, BROWN_D)
    for x in (1, 10):
        rect(im, x, 2, x, 10, YELLOW)
    rect(im, 5, 4, 6, 6, YELLOW); px(im, 5, 5, K)
    out.append(("Reward_Chest", outline(im)))

    im = icon_canvas()                                # Caddie Shack: a little hut with a striped awning
    rect(im, 2, 5, 9, 10, TAN)
    rect(im, 4, 7, 7, 10, BROWN_D)
    for x in range(1, 11):
        rect(im, x, 3, x, 5, RED if (x // 2) % 2 == 0 else WHITE)
    poly(im, [(0.5, 3.5), (5.5, -0.5), (11.5, 3.5)], BROWN)
    out.append(("Reward_Shack", outline(im)))

    return out


def elite_markers():
    """9x9 trait markers floating over an elite: shield, chevrons, split arrows, flame, drop."""
    out = []
    im = canvas(9, 9)                                 # Shielded
    poly(im, [(1.5, 1.5), (7.5, 1.5), (7.5, 4.5), (4.5, 8.0), (1.5, 4.5)], GREY_L)
    rect(im, 4, 2, 4, 6, WHITE)
    out.append(("Elite_Shielded", outline(im)))
    im = canvas(9, 9)                                 # Swift
    for ox in (1, 4):
        for i in range(3):
            px(im, ox + i, 1 + i, CYAN); px(im, ox + i, 7 - i, CYAN)
        px(im, ox + 3, 4, ICE)
    out.append(("Elite_Swift", outline(im)))
    im = canvas(9, 9)                                 # Splitter
    for i in range(4):
        px(im, 4 - i, 4 + i, LIME); px(im, 4 + i, 4 + i, LIME)
    rect(im, 4, 1, 4, 4, LIME)
    px(im, 1, 6, LIME); px(im, 7, 6, LIME)
    out.append(("Elite_Splitter", outline(im)))
    im = canvas(9, 9)                                 # Volatile
    poly(im, [(4.5, 0.5), (7.5, 5.0), (6.5, 7.8), (2.5, 7.8), (1.5, 5.0), (3.0, 3.5)], ORANGE)
    disc(im, 4.5, 5.8, 1.6, YELLOW)
    out.append(("Elite_Volatile", outline(im)))
    im = canvas(9, 9)                                 # Leech
    poly(im, [(4.5, 0.5), (7.0, 4.5), (2.0, 4.5)], RED)
    disc(im, 4.5, 5.2, 2.6, RED)
    px(im, 3, 4, PINK); px(im, 3, 5, PINK)
    out.append(("Elite_Leech", outline(im)))
    return out


def chest_frames():
    """16x16 chest an elite drops: Chest0 closed, Chest1 lid cracked with light, Chest2 open."""
    frames = []
    for lid in (0, 1, 2):
        im = canvas(16, 16)
        ellipse(im, 7.5, 13.6, 6.4, 1.4, shadow())
        b = canvas(16, 16)
        rect(b, 2, 8, 13, 13, BROWN)
        rect(b, 2, 13, 13, 13, BROWN_D)
        line(b, 2, 8, 13, 8, BROWN_D)
        for x in (2, 13):
            rect(b, x, 8, x, 13, YELLOW)
        if lid == 0:
            rect(b, 2, 4, 13, 7, TAN); rect(b, 3, 3, 12, 3, TAN)
            line(b, 3, 3, 12, 3, SKIN)
            rect(b, 2, 4, 2, 7, YELLOW); rect(b, 13, 4, 13, 7, YELLOW)
            rect(b, 7, 6, 8, 9, YELLOW); px(b, 7, 8, K)
        elif lid == 1:
            rect(b, 2, 3, 13, 6, TAN); rect(b, 3, 2, 12, 2, TAN)
            rect(b, 3, 7, 12, 7, YELLOW)
            rect(b, 2, 3, 2, 6, YELLOW); rect(b, 13, 3, 13, 6, YELLOW)
        else:
            rect(b, 3, 1, 12, 4, BROWN_D); rect(b, 3, 4, 12, 4, TAN)
            rect(b, 3, 5, 12, 7, YELLOW)
            px(b, 5, 6, WHITE); px(b, 10, 5, WHITE)
        outline(b)
        im.alpha_composite(b)
        if lid == 1:
            for (x, y) in ((4, 0), (8, 0), (11, 1)):
                px(im, x, y, WHITE)
        frames.append(im)
    return frames


def reward_plate():
    """16x16 glowing ring a room reward hovers over (RewardPlate0/1 pulse)."""
    frames = []
    for f in (0, 1):
        im = canvas(16, 16)
        ellipse(im, 7.5, 11.5, 6.5, 2.6, hexc("fbf236", 70 if f == 0 else 110))
        ellipse(im, 7.5, 11.5, 5.0, 1.8, hexc("fbf236", 40))
        for k in range(16):
            t = k * math.tau / 16
            x, y = 7.5 + math.cos(t) * 6.5, 11.5 + math.sin(t) * 2.6
            if (k + f) % 2 == 0:
                px(im, round(x), round(y), YELLOW if f else MUSTARD)
        frames.append(im)
    return frames


SIGN_W, SIGN_H = 16, 20


def reward_sign():
    """A board on a post standing on the wall beside a rewarding room's doorway (icon drawn on top)."""
    im = canvas(SIGN_W, SIGN_H)
    ellipse(im, 7.5, 18.6, 3.0, 0.9, shadow())
    b = canvas(SIGN_W, SIGN_H)
    rect(b, 7, 14, 8, 18, BROWN)
    px(b, 7, 14, TAN)
    rect(b, 1, 1, 14, 14, BROWN_D)
    rect(b, 2, 2, 13, 13, CARD_BODY)
    line(b, 1, 1, 14, 1, TAN)
    outline(b)
    im.alpha_composite(b)
    return [im]


def warn_ring():
    """24x24 red dashed ring under a Volatile elite before it blows (WarnRing0/1 alternate)."""
    frames = []
    for f in (0, 1):
        im = canvas(24, 24)
        for k in range(48):
            t = k * math.tau / 48
            if (k // 3 + f) % 2 == 0:
                px(im, round(11.5 + math.cos(t) * 10.8), round(11.5 + math.sin(t) * 10.8), PINK if f else RED)
        disc(im, 11.5, 11.5, 9.5, hexc("d95763", 40 if f else 25))
        frames.append(im)
    return frames


def map_reward_icons():
    """7x7 minimap marks for side-room rewards (5x5 inside an outline), like the 12x12 doorway icons."""
    marks = [
        ("Map_Reward_Gold", [".YYY.", "YWYYY", "YYYYY", "MYYYM", ".MMM."], {"Y": YELLOW, "W": WHITE, "M": MUSTARD}),
        ("Map_Reward_Heal", ["RR.RR", "RPRRR", "RRRRR", ".RRR.", "..R.."], {"R": RED, "P": PINK}),
        ("Map_Reward_Blessing", ["VVVVV", "VPYPV", "VYWYV", "VPYPV", "VVVVV"], {"V": VIOLET, "P": PLUM, "Y": YELLOW, "W": WHITE}),
        ("Map_Reward_Favor", [".SSS.", "SYWYS", "SYYYS", ".SSS.", "B...B"], {"S": SKY, "Y": YELLOW, "W": WHITE, "B": BLUE}),
        ("Map_Reward_Chest", ["TTTTT", "TTYTT", "BBYBB", "BBBBB", "DDDDD"], {"T": TAN, "Y": YELLOW, "B": BROWN, "D": BROWN_D}),
        ("Map_Reward_Shack", ["RWRWR", "RWRWR", "TTTTT", "TDDDT", "TDDDT"], {"R": RED, "W": WHITE, "T": TAN, "D": BROWN_D}),
    ]
    out = []
    for name, rows, mapping in marks:
        im = ascii_img(rows, mapping, w=7, h=7, ox=1, oy=1)
        out.append((name, outline(im)))
    return out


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
    columns : frames per row (default: all in one row)
    pivot   : (x, y) normalised custom pivot, default centre
    names   : optional sprite names (default <file>_<index>)
    tiles   : use FullRect meshes (tilemaps), and give every frame a 1px extruded border
              so neighbouring frames can't bleed into tile seams when the camera isn't
              at an exact pixel-perfect scale (odd window sizes)
    borders : optional {sprite name: (left, bottom, right, top)} 9-slice borders in pixels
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
def mushroom():
    """Bounce mushroom from the front: a red cap with white spots over a pale stem.
    Frames: idle, squash, rebound."""
    frames = []
    for cap_top, cap_h, half, stem_half in [(2, 8, 7.0, 2.6), (5, 6, 7.4, 3.4), (0, 9, 6.4, 2.2)]:
        im = canvas()
        ellipse(im, 8.5, 14, 6, 1.6, shadow())
        b = canvas()
        brim = cap_top + cap_h
        for y in range(brim - 1, 15):                        # stem, wider at the foot
            w = stem_half + (0.8 if y >= 13 else 0)
            for x in range(16):
                d = x - 7.5
                if abs(d) <= w:
                    px(b, x, y, TAN if d > w * 0.4 or y == brim else SKIN if d > -w * 0.4 else WHITE)
        outline(b)
        cap = canvas()
        for y in range(cap_top, brim):                       # dome
            k = (brim - 1 - y) / cap_h
            w = half * math.sqrt(max(0.0, 1 - k * k))
            for x in range(16):
                d = x - 7.5
                if abs(d) <= w:
                    px(cap, x, y, RED_D if y >= brim - 1 or d > w * 0.72 else PINK if d < -w * 0.45 and k > 0.35 else RED)
        for x in range(4, 12):                               # gills under the brim
            px(cap, x, brim - 1, SKIN if x % 2 else TAN)
        mid = cap_top + cap_h // 2
        rect(cap, 7, cap_top + 1, 9, mid - 1, WHITE)         # spots: one in the middle, one each side
        px(cap, 9, mid - 1, ICE)
        rect(cap, 3, mid, 4, mid + 1, WHITE)
        rect(cap, 11, mid, 12, mid + 1, WHITE)
        px(cap, 12, mid + 1, ICE)
        px(cap, 7, brim - 3, WHITE)
        outline(cap)
        b.alpha_composite(cap)
        im.alpha_composite(b)
        frames.append(im)
    return frames


def spores():
    """A puff of yellow-green spores spreading out and thinning."""
    frames = []
    r = rng("spores")
    dots = [(r.uniform(0, math.tau), r.uniform(0.5, 1.0)) for _ in range(14)]
    for f in range(4):
        im = canvas()
        spread = 2.0 + f * 1.8
        for i, (a, k) in enumerate(dots):
            if f == 3 and i % 2:
                continue
            x = 7.5 + math.cos(a) * spread * k
            y = 7.5 + math.sin(a) * spread * k
            colour = [YELLOW, LIME, hexc("d9e06a"), ICE][(i + f) % 4]
            px(im, round(x), round(y), colour)
            if f < 2:
                px(im, round(x) + 1, round(y), colour)
        frames.append(im)
    return frames


def log_body(im, x0, x1, y0, y1, seed):
    """A round log lying along x: bark lit along its upper side, moss hanging over the top."""
    r = rng(seed)
    shades = [BROWN, hexc("a9714b"), hexc("a9714b"), BROWN, BROWN, BROWN, hexc("7a4636"), hexc("7a4636"), BROWN_D, PLUM]
    h = y1 - y0
    for y in range(y0, y1 + 1):
        inset = 1 if y in (y0, y1) else 0                    # rounded ends
        rect(im, x0 + inset, y, x1 - inset, y, shades[min(9, (y - y0) * 10 // (h + 1))])
    for _ in range((x1 - x0) // 3):                          # bark grooves
        gx, gy = r.randrange(x0 + 5, x1 - 7), r.randrange(y0 + 2, y1 - 1)
        line(im, gx, gy, gx + r.choice([2, 3, 4]), gy, BROWN_D)
    for _ in range((x1 - x0) // 9):                          # moss
        mx, n = r.randrange(x0 + 6, x1 - 9), r.randrange(3, 6)
        for k in range(n):
            drop = 1 if k in (0, n - 1) else r.randrange(2, 4)
            rect(im, mx + k, y0, mx + k, y0 + drop, LEAF)
            px(im, mx + k, y0, LEAF_L)


def log_end(im, cx, y0, y1, hollow=False):
    """A sawn end, seen a little from the side: growth rings, or the way in to a hollow log."""
    cy, ry = (y0 + y1) / 2, (y1 - y0) / 2 + 0.3
    ellipse(im, cx, cy, 3.4, ry, BROWN_D)
    ellipse(im, cx, cy, 2.6, ry - 0.8, SKIN if not hollow else TAN)
    if hollow:
        ellipse(im, cx, cy, 1.9, ry - 1.9, K)
    else:
        ellipse(im, cx, cy, 1.7, ry - 2.0, TAN)
        ellipse(im, cx, cy, 0.8, ry - 3.4, BROWN)


def rotten_log():
    """48x16 rotten log: intact, cracked, broken (flat splinters and bark)."""
    frames = []
    for state in range(3):
        im = canvas(48, 16)
        if state < 2:
            ellipse(im, 25, 13.5, 22, 2.5, shadow())
            body = canvas(48, 16)
            log_body(body, 2, 43, 3, 12, "rotten_log")
            line(body, 12, 4, 10, 1, BROWN)                  # a broken branch
            line(body, 13, 4, 11, 1, BROWN_D)
            log_end(body, 42.5, 3, 12)
            # rot: grey-green patches and a toadstool
            for (x, y) in [(11, 7), (30, 9), (37, 5)]:
                rect(body, x, y, x + 2, y + 1, OLIVE_D)
            disc(body, 21, 4, 1.4, ORANGE)
            px(body, 21, 3, SKIN)
            if state == 1:
                pts = [(22, 3), (24, 6), (21, 8), (25, 10), (23, 12)]
                for a, b in zip(pts, pts[1:]):
                    line(body, a[0], a[1], b[0], b[1], K)
                for (x, y) in [(20, 5), (26, 8), (24, 11)]:
                    px(body, x, y, SKIN)
            outline(body)
            im.alpha_composite(body)
        else:
            r = rng("log_debris")
            for _ in range(9):
                x = r.randrange(3, 44)
                y = r.randrange(5, 12)
                w = r.randrange(2, 6)
                piece = canvas(48, 16)
                rect(piece, x, y, x + w, y + 1, r.choice([BROWN, BROWN_D, TAN]))
                px(piece, x + w, y, SKIN)
                outline(piece)
                im.alpha_composite(piece)
            for _ in range(10):
                px(im, r.randrange(2, 46), r.randrange(4, 13), r.choice([TAN, SKIN, MUSTARD]))
        frames.append(im)
    return frames


def splinters():
    frames = []
    r = rng("splinters")
    chips = [(r.uniform(0, math.tau), r.uniform(0.6, 1.0), r.choice([TAN, SKIN, BROWN])) for _ in range(8)]
    for f in range(3):
        im = canvas()
        for i, (a, k, c) in enumerate(chips):
            if f == 2 and i % 2:
                continue
            d = (2 + f * 2.6) * k
            x, y = 7.5 + math.cos(a) * d, 7.5 + math.sin(a) * d
            line(im, round(x), round(y), round(x + math.cos(a + 1.2)), round(y + math.sin(a + 1.2)), c)
        frames.append(im)
    return frames


def hollow_log():
    """64x16 hollow log, drawn over the ball: a dark opening at each end."""
    im = canvas(64, 16)
    ellipse(im, 33, 14, 30, 2.0, shadow())
    body = canvas(64, 16)
    log_body(body, 4, 59, 1, 14, "hollow_log")
    log_end(body, 4.5, 1, 14, hollow=True)
    log_end(body, 58.5, 1, 14, hollow=True)
    outline(body)
    im.alpha_composite(body)
    return [im]


def creek_bed():
    """Shallow, clear stream bed: lighter than pond water, pebbles showing through."""
    im = Image.new("RGBA", (16, 16), CYAN)
    r = rng("creek_bed")
    for _ in range(12):
        px(im, r.randrange(16), r.randrange(16), SKY)
    for _ in range(5):
        x, y = r.randrange(16), r.randrange(16)
        px(im, x, y, GREY_L)
        px(im, (x + 1) % 16, y, r.choice([TAN, GREY_L]))
    return im


def creek_flow():
    """Ripple streaks drawn flowing up (+y), moving 4 px a frame (the tiles are turned downstream)."""
    frames = []
    streaks = [(2, 1), (10, 5), (6, 9), (13, 12), (4, 14)]
    for f in range(4):
        im = canvas()
        for (x, y) in streaks:
            yy = (y - f * 4) % 16
            for t in range(3):
                px(im, x, (yy + t) % 16, (*ICE[:3], 200 if t == 0 else 120))
            px(im, x + 1, (yy + 1) % 16, (*WHITE[:3], 90))
        frames.append(im)
    return frames


def plank():
    """Footbridge tile, walkway running up: boards across, rails down both sides."""
    im = canvas()
    rect(im, 1, 0, 14, 15, TAN)
    for y in range(0, 16, 4):
        rect(im, 1, y + 3, 14, y + 3, BROWN)
        px(im, 4 + (y % 8), y + 1, SKIN)
    rect(im, 0, 0, 1, 15, BROWN_D)
    rect(im, 14, 0, 15, 15, BROWN_D)
    for y in (2, 10):
        px(im, 0, y, MUSTARD)
        px(im, 15, y, MUSTARD)
    return im


def grate():
    """Where a creek without a pond ends (flowing up): a drain grate across the top half."""
    im = canvas()
    rect(im, 0, 1, 15, 8, GREY_DD)
    for x in range(1, 16, 3):
        rect(im, x, 2, x + 1, 7, K)
    rect(im, 0, 1, 15, 1, GREY_L)
    rect(im, 0, 8, 15, 8, GREY_D)
    return im


def beehive_tree(empty=False):
    """The tree with a striped hive hanging under its canopy (empty: just a broken stalk)."""
    im = tree()[0]
    hive = canvas(32, 32)
    if empty:
        line(hive, 23, 12, 23, 15, BROWN_D)
        px(hive, 24, 15, BROWN)
    else:
        line(hive, 23, 11, 23, 13, BROWN_D)
        ellipse(hive, 23, 18, 3.6, 4.6, YELLOW)
        for y in (15, 18, 21):
            line(hive, 20, y, 26, y, MUSTARD)
        px(hive, 22, 16, WHITE)
        disc(hive, 23, 20, 1.0, K)
        outline(hive)
    im.alpha_composite(hive)
    return im


def bees():
    frames = []
    r = rng("bees")
    swarm = [(r.uniform(-4.5, 4.5), r.uniform(-4.5, 4.5)) for _ in range(6)]
    for f in range(4):
        im = canvas()
        for i, (x, y) in enumerate(swarm):
            a = f * math.pi / 2 + i
            bx = round(7.5 + x + math.cos(a) * 1.2)
            by = round(7.5 + y + math.sin(a) * 1.2)
            px(im, bx, by, YELLOW)
            px(im, bx + 1, by, K)
            px(im, bx, by - 1, WHITE if (f + i) % 2 else ICE)
        frames.append(im)
    return frames


def burrow():
    """A rabbit burrow: a dark hole in a ring of dug earth."""
    im = canvas()
    ellipse(im, 7.5, 8.0, 6.2, 4.6, BROWN_D)
    ellipse(im, 7.5, 7.6, 5.6, 4.0, BROWN)
    ellipse(im, 7.5, 8.2, 3.6, 2.6, K)
    ellipse(im, 7.5, 9.0, 2.6, 1.4, NAVY)
    for (x, y) in [(3, 5), (11, 4), (12, 9), (2, 9)]:
        px(im, x, y, TAN)
    for (x, y) in [(1, 7), (14, 6)]:
        px(im, x, y, GREEN)
        px(im, x, y - 1, LIME)
    return im


def bench():
    im = canvas()
    ellipse(im, 8, 13.5, 7, 1.6, shadow())
    b = canvas()
    rect(b, 1, 3, 14, 5, BROWN)          # back rest
    rect(b, 1, 3, 14, 3, TAN)
    rect(b, 1, 7, 14, 10, TAN)           # seat slats
    rect(b, 1, 8, 14, 8, BROWN)
    rect(b, 2, 11, 3, 13, GREY_DD)       # iron legs
    rect(b, 12, 11, 13, 13, GREY_DD)
    rect(b, 2, 5, 2, 7, GREY_DD)
    rect(b, 13, 5, 13, 7, GREY_DD)
    outline(b)
    im.alpha_composite(b)
    return im


def ball_washer():
    """A ball washer: a red box on a post with a ball in its window, a plunger on top and a towel."""
    im = canvas()
    ellipse(im, 8, 14.2, 4.5, 1.4, shadow())
    b = canvas()
    rect(b, 7, 10, 8, 14, GREY_D)          # post
    rect(b, 7, 10, 7, 14, GREY_L)
    rect(b, 7, 1, 8, 3, GREY_L)            # plunger and its knob
    rect(b, 6, 0, 9, 1, YELLOW)
    rect(b, 3, 4, 11, 10, RED)             # box
    rect(b, 3, 4, 11, 4, PINK)
    rect(b, 3, 10, 11, 10, RED_D)
    rect(b, 5, 5, 9, 9, NAVY)              # window with the ball inside
    disc(b, 7, 7, 1.6, WHITE)
    rect(b, 12, 6, 13, 11, WHITE)          # towel on the side
    rect(b, 13, 6, 13, 11, ICE)
    outline(b)
    im.alpha_composite(b)
    return im


def yardage_post():
    im = canvas()
    ellipse(im, 8, 14, 3, 1.2, shadow())
    b = canvas()
    rect(b, 7, 5, 8, 14, BROWN)
    rect(b, 7, 5, 7, 14, TAN)
    disc(b, 7.5, 4.5, 2.6, WHITE)
    px(b, 7, 4, RED)
    px(b, 8, 4, RED)
    outline(b)
    im.alpha_composite(b)
    return im


def bin_prop():
    im = canvas()
    ellipse(im, 8, 14, 4.5, 1.4, shadow())
    b = canvas()
    rect(b, 4, 5, 11, 13, OLIVE)
    for x in (5, 8, 10):
        rect(b, x, 6, x, 12, TEAL)
    ellipse(b, 7.5, 4.5, 4.4, 1.8, GREY_D)
    ellipse(b, 7.5, 4.2, 3.2, 1.0, GREY_L)
    outline(b)
    im.alpha_composite(b)
    return im


HOLE_SIGN_W, HOLE_SIGN_H = 32, 28


def hole_sign():
    """Wooden sign on two posts; the generator writes the hole's name on the board (rows 2-15)."""
    im = canvas(HOLE_SIGN_W, HOLE_SIGN_H)
    ellipse(im, 16, 26.5, 11, 1.4, shadow())
    b = canvas(HOLE_SIGN_W, HOLE_SIGN_H)
    for x in (7, 23):
        rect(b, x, 14, x + 1, 26, BROWN_D)
        px(b, x, 14, BROWN)
    rect(b, 1, 2, 30, 15, BROWN)
    rect(b, 2, 3, 29, 14, TAN)
    rect(b, 2, 3, 29, 3, SKIN)
    rect(b, 1, 15, 30, 15, BROWN_D)
    for (x, y) in [(2, 3), (29, 3), (2, 14), (29, 14)]:
        px(b, x, y, MUSTARD)
    outline(b)
    im.alpha_composite(b)
    return im


def edge_tiles(paint_side):
    """16 overlays indexed by the sides facing dry ground (N=1, E=2, S=4, W=8)."""
    tiles = []
    for mask in range(16):
        im = canvas()
        for bit, side in enumerate("NESW"):
            if mask & (1 << bit):
                paint_side(im, side)
        tiles.append(im)
    return tiles


def _side_rows(side, depth):
    """Pixels (x, y) of the band `depth` pixels in from one side."""
    for t in range(16):
        if side == "N": yield t, depth
        elif side == "S": yield t, 15 - depth
        elif side == "W": yield depth, t
        else: yield 15 - depth, t


def bank_side(im, side):
    for x, y in _side_rows(side, 0):
        px(im, x, y, BROWN)
    for x, y in _side_rows(side, 1):
        px(im, x, y, TAN if (x + y) % 3 else BROWN)
    for x, y in _side_rows(side, 2):
        if (x + y) % 2 == 0:
            px(im, x, y, (*ICE[:3], 190))


def sand_lip_side(im, side):
    for x, y in _side_rows(side, 0):
        px(im, x, y, ROUGH if (x * 7 + y) % 4 else ROUGH_SHADE)
    for x, y in _side_rows(side, 1):
        px(im, x, y, MUSTARD if (x + y) % 2 else TAN)


def wall_shadow():
    im = canvas()
    for y, a in enumerate((90, 60, 34, 14)):
        for x in range(16):
            px(im, x, y, shadow(a))
    return im


def decals():
    """Things lying on the turf. Each is placed off-centre so a field of them doesn't look gridded."""
    out = []

    def flowers(petal, centre, spots, name):
        im = canvas()
        for (x, y) in spots:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                px(im, x + dx, y + dy, petal)
            px(im, x, y, centre)
            px(im, x, y + 2, OLIVE)
        out.append(im)

    flowers(WHITE, YELLOW, [(4, 5), (11, 9), (6, 12)], "daisies")
    flowers(YELLOW, ORANGE, [(10, 4), (4, 10)], "buttercups")
    flowers(PINK, WHITE, [(7, 7), (12, 12)], "pinks")
    im = canvas()                                     # clover patch
    for (x, y) in [(5, 6), (8, 5), (6, 9), (10, 8), (9, 11)]:
        for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)):
            px(im, x + dx, y + dy, TEAL if (dx + dy) % 2 else GREEN)
    out.append(im)
    for seed in ("leaves_a", "leaves_b"):            # fallen leaves
        im = canvas()
        r = rng(seed)
        for _ in range(4):
            x, y = r.randrange(2, 13), r.randrange(2, 13)
            c = r.choice([ORANGE, MUSTARD, BROWN, RED])
            rect(im, x, y, x + 1, y, c)
            px(im, x, y + 1, c)
            px(im, x + 2, y - 1, BROWN_D)
        out.append(im)
    im = canvas()                                     # pebbles
    for (x, y, c) in [(4, 4, GREY_L), (5, 4, GREY), (9, 10, GREY_L), (10, 10, GREY_D), (12, 6, GREY), (7, 13, GREY_L)]:
        px(im, x, y, c)
        px(im, x, y + 1, GREY_DD)
    out.append(im)
    im = canvas()                                     # fern tuft
    for a in (-0.9, -0.4, 0.1, 0.6, 1.0):
        line(im, 8, 12, round(8 + math.sin(a) * 6), round(12 - math.cos(a) * 6), TEAL)
        px(im, round(8 + math.sin(a) * 6), round(12 - math.cos(a) * 6), LIME)
    px(im, 8, 12, OLIVE)
    out.append(im)
    im = canvas()                                     # tiny toadstools
    for (x, y) in [(5, 9), (8, 11), (11, 8)]:
        px(im, x, y + 1, SKIN)
        rect(im, x - 1, y, x + 1, y, BROWN)
        px(im, x, y - 1, TAN)
    out.append(im)
    im = canvas()                                     # twig
    line(im, 3, 11, 12, 6, BROWN)
    line(im, 8, 8, 10, 11, BROWN)
    px(im, 12, 5, BROWN_D)
    out.append(im)
    lost_ball = canvas()
    disc(lost_ball, 9.5, 9.5, 2.2, WHITE)
    px(lost_ball, 9, 9, BALL_C)
    for (x, y) in [(7, 11), (8, 12), (11, 12), (12, 11)]:
        px(lost_ball, x, y, GREEN)
        px(lost_ball, x, y - 1, LIME)
    outline(lost_ball)
    broken_tee = canvas()
    line(broken_tee, 4, 7, 8, 7, WHITE)
    px(broken_tee, 3, 6, WHITE)
    px(broken_tee, 3, 8, WHITE)
    line(broken_tee, 10, 9, 12, 9, ICE)
    outline(broken_tee)
    return out, lost_ball, broken_tee


def course_art():
    """Every sprite in Resources/CourseArt, as (sheet path, frames, names, extra write_sheet args)."""
    decal_list, lost_ball, broken_tee = decals()
    return [
        ("Obstacles/Mushroom-Sheet.png", mushroom(), [f"Mushroom{i}" for i in range(3)], {}),
        ("FX/Spores-Sheet.png", spores(), [f"Spores{i}" for i in range(4)], {}),
        ("Obstacles/RottenLog-Sheet.png", rotten_log(), [f"RottenLog{i}" for i in range(3)], {}),
        ("FX/Splinters-Sheet.png", splinters(), [f"Splinters{i}" for i in range(3)], {}),
        ("Obstacles/HollowLog.png", hollow_log(), ["HollowLog"], {}),
        ("Tilemaps/Creek-Sheet.png", [creek_bed(), plank(), grate()] + creek_flow(),
         ["CreekBed", "Plank", "Grate"] + [f"CreekFlow{i}" for i in range(4)], {"tiles": True}),
        ("Obstacles/BeehiveTree.png", [beehive_tree(), beehive_tree(empty=True)], ["BeehiveTree", "BeehiveTreeEmpty"],
         {"pivot": (0.5, 0.3)}),
        ("FX/Bees-Sheet.png", bees(), [f"Bees{i}" for i in range(4)], {}),
        ("Obstacles/Burrow.png", [burrow()], ["Burrow"], {}),
        ("Obstacles/Furniture-Sheet.png", [bench(), ball_washer(), yardage_post(), bin_prop()],
         ["Bench", "BallWasher", "YardagePost", "Bin"], {}),
        ("Obstacles/HoleSign.png", [hole_sign()], ["HoleSign"], {"pivot": (0.5, 1.5 / HOLE_SIGN_H)}),
        ("Tilemaps/Banks-Sheet.png", edge_tiles(bank_side), [f"Bank{i}" for i in range(16)], {"tiles": True, "columns": 8}),
        ("Tilemaps/SandLips-Sheet.png", edge_tiles(sand_lip_side), [f"SandLip{i}" for i in range(16)],
         {"tiles": True, "columns": 8}),
        ("Tilemaps/WallShadow.png", [wall_shadow()], ["WallShadow"], {"tiles": True}),
        # (No lost-ball decal: in play it read as the real ball.)
        ("Tilemaps/Decals-Sheet.png", decal_list + [broken_tee],
         [f"Decal{i}" for i in range(len(decal_list))] + ["DecalTee"], {"tiles": True, "columns": 6}),
    ]


# ---------------------------------------------------------------- Glacier Links (Phase 15a)
# Snow stays a step below white, so the white ball and its outline read on it.
SNOW, SNOW_D, SNOW_DD = hexc("dbe7f5"), hexc("a9bddb"), hexc("7f97bd")
ICE_M, ICE_L, ICE_D = hexc("86cbe8"), hexc("b4e4f5"), hexc("62aed6")
PINE_D, PINE, PINE_L = hexc("1d343c"), hexc("28505a"), hexc("3d727a")
SNOW_CAP = {CAP[0]: WHITE, CAP[1]: SNOW, CAP[2]: SNOW_D, GREY: SNOW_D}


def snow_on(im, depth=2):
    """Snow lying on whatever the sprite shows from above: the top pixels under its outline, column by column."""
    out = im.copy()
    for x in range(im.width):
        for y in range(im.height - depth):
            if get(im, x, y) == K and get(im, x, y + 1)[3] == 255 and get(im, x, y + 1) != K:
                for d in range(depth):
                    if get(im, x, y + 1 + d) != K:
                        px(out, x, y + 1 + d, WHITE if d < depth - 1 or depth == 1 else SNOW)
                break
    return out


def glacier_terrain():
    drift = Image.new("RGBA", (16, 16), hexc("eef4fc"))
    for cx, cy, w in [(4, 4, 4), (12, 8, 3), (5, 13, 3)]:          # soft humps, shaded underneath
        for dx in range(-w, w + 1):
            drop = round((dx / w) ** 2 * 2)
            px(drift, (cx + dx) % 16, (cy - 2 + drop) % 16, WHITE)
            px(drift, (cx + dx) % 16, (cy + drop) % 16, SNOW_D)
            px(drift, (cx + dx) % 16, (cy + 1 + drop) % 16, SNOW)
    return [
        turf(hexc("d3e0f1"), hexc("c5d5ea"), hexc("e6eff9"), "snow_light", 0, 8),
        turf(hexc("c2d3ea"), hexc("b3c7e2"), hexc("d6e3f3"), "snow_dark", 0, 8),
        turf(hexc("9fb5d6"), hexc("8aa3c9"), hexc("bccde5"), "snow_rough", 4, 7),
        mown(hexc("9fc6a4"), hexc("93bb9b"), hexc("dcebe6"), "frost_green", 4),
        drift,
        mown(hexc("7aa58b"), hexc("6e9a82"), hexc("c3d9d2"), "frost_tee", 8),
    ]


def glacier_water():
    return [recolor(im, {SKY: hexc("3f74b8"), BLUE: hexc("315c9c"), CYAN: hexc("6fa8dc")}) for im in water()]


def pine_fill():
    """Out of bounds: the hedge's clumps as dark pine tops, snow lying on some (tiles seamlessly)."""
    im = recolor(hedge(), {HEDGE_D: PINE_D, HEDGE: hexc("223f49"), HEDGE_M: PINE, HEDGE_L: PINE_L})
    for x, y in [(2, 2), (10, 9)]:
        for dx, dy, c in [(0, 0, SNOW_DD), (1, 0, SNOW_DD), (-1, 1, PINE_L), (0, 1, PINE_L)]:
            px(im, (x + dx) % 16, (y + dy) % 16, c)
    return im


def ice_face(im):
    """The front of a snowbank: blue ice with icicles hanging from the cap."""
    top = 16 - WALL_FACE
    rect(im, 0, top, 15, 15, hexc("5b9bcb"))
    rect(im, 0, 15, 15, 15, hexc("2f5583"))
    for x in range(16):
        if x % 5 == 2:
            line(im, x, top + 1, x - 1, 14, hexc("3f78ae"))        # cracks between facets
        if x % 5 == 4:
            line(im, x, top + 1, x, top + 4, ICE_L)
        for y in range([2, 1, 3, 1, 2, 1, 1, 2][x % 8]):
            px(im, x, top + y, WHITE if y < 2 else ICE_L)


def snowy_pine():
    im = canvas(32, 32)
    ellipse(im, 18.5, 24, 12, 5.5, shadow())
    blob = canvas(32, 32)
    rect(blob, 14, 24, 17, 28, BROWN_D)
    for top, bottom, half in ((13, 26, 11.5), (7, 19, 9), (2, 12, 6)):   # tiers, the lowest first
        tier = canvas(32, 32)
        for y in range(top, bottom + 1):
            w = half * (y - top + 1) / (bottom - top + 1)
            for x in range(32):
                d = x - 15.5
                if abs(d) <= w and not (y == bottom and x % 4 == 1):
                    px(tier, x, y, PINE_L if d < -w * 0.2 else PINE)
        for y in range(top, bottom - 2):                                 # snow lies on the upper left
            w = half * (y - top + 1) / (bottom - top + 1)
            for x in range(32):
                d = x - 15.5
                if -w <= d <= w * 0.35 - (y - top) * 0.25 and (x * 3 + y * 5) % 7 > (y - top) // 3:
                    px(tier, x, y, WHITE if d < 0 else SNOW)
        outline(tier)
        blob.alpha_composite(tier)
    outline(blob)
    im.alpha_composite(blob)
    return [im]


def frozen_shrub():
    """The bush under snow, its berries still showing."""
    return [recolor(bush()[0], {LEAF_DD: PINE_D, LEAF_D: PINE, LEAF: PINE_L, LEAF_L: SNOW, LEAF_HI: WHITE})]


def crystal_bumper():
    """The bumper in blue ice, with a white star."""
    return bumper(BLUE, hexc("3f4fb0"), ICE_L, WHITE, ICE_L, ICE_L, ICE_M)


def snowy_windmill():
    base, blades = windmill()
    return [snow_on(base, 3), blades]


def ski_arrows():
    return [recolor(im, {(255, 255, 255, 110): (*BLUE_D[:3], 170)}) for im in slope_arrows()]


def ice_tiles():
    """Ice sheet ground: flat blue with diagonal glints and the odd hairline scratch (2 variants)."""
    frames = []
    for v, glints in enumerate((((2, 6, 4), (10, 13, 3), (13, 4, 2)), ((5, 12, 3), (11, 7, 4)))):
        im = Image.new("RGBA", (16, 16), ICE_M)
        for x, y, n in glints:
            for t in range(n):
                px(im, (x + t) % 16, (y - t) % 16, WHITE)
                px(im, (x + t + 1) % 16, (y - t) % 16, ICE_L)
        for x, y, n in (((8, 3, 4),) if v == 0 else ((1, 4, 3), (12, 13, 3))):
            for t in range(n):
                px(im, (x + t) % 16, (y + t // 2) % 16, ICE_D)
        frames.append(im)
    return frames


def ice_lip_side(im, side):
    """Snow drifted over the edge of the ice."""
    for x, y in _side_rows(side, 0):
        px(im, x, y, WHITE)
    for x, y in _side_rows(side, 1):
        px(im, x, y, SNOW if (x * 5 + y * 3) % 7 < 4 else ICE_D)
    for x, y in _side_rows(side, 2):
        if (x * 5 + y * 3) % 7 < 4:
            px(im, x, y, ICE_D)


def drift_lip_side(im, side):
    for x, y in _side_rows(side, 0):
        px(im, x, y, SNOW_DD if (x * 7 + y) % 4 else SNOW_D)
    for x, y in _side_rows(side, 1):
        px(im, x, y, SNOW_D if (x + y) % 2 else SNOW)


def ice_block_frames():
    """Solid ice block: whole, cracked, and the flat shards it leaves."""
    frames = []
    for state in range(2):
        im = canvas()
        ellipse(im, 8.5, 14, 7, 1.6, shadow())
        b = canvas()
        rect(b, 1, 6, 14, 14, ICE_D)                        # front
        rect(b, 1, 1, 14, 5, ICE_L)                         # top
        rect(b, 1, 1, 14, 1, WHITE)
        rect(b, 1, 6, 14, 6, WHITE)
        rect(b, 1, 7, 1, 14, ICE_M)
        line(b, 4, 12, 8, 8, ICE_L); line(b, 9, 13, 12, 10, ICE_M)
        if state == 1:
            for a, c in zip([(7, 1), (9, 5), (6, 8), (9, 11)], [(9, 5), (6, 8), (9, 11), (7, 14)]):
                line(b, *a, *c, NAVY)
            line(b, 6, 8, 2, 10, NAVY); line(b, 9, 5, 13, 7, NAVY)
        outline(b)
        im.alpha_composite(b)
        frames.append(im)
    im = canvas()
    r = rng("ice_shards")
    for _ in range(8):
        x, y = r.randrange(2, 13), r.randrange(4, 13)
        px(im, x, y, WHITE); px(im, x + 1, y, ICE_M); px(im, x, y + 1, ICE_D)
    frames.append(im)
    return frames


def glacier_decals():
    """Things lying on the snow, then the rare one (a mitten). No round white ones: they'd read as the ball."""
    out = []
    im = canvas()                                           # ice crystals
    for x, y, h in [(5, 11, 5), (8, 12, 7), (11, 11, 4)]:
        line(im, x, y, x, y - h, ICE_M); line(im, x + 1, y, x + 1, y - h + 2, ICE_D); px(im, x, y - h, WHITE)
    out.append(im)
    im = canvas()                                           # rocks with snow on
    for x, y in [(4, 8), (10, 11)]:
        rect(im, x, y, x + 3, y + 2, GREY_D); rect(im, x, y, x + 2, y, SNOW); px(im, x + 3, y + 2, GREY_DD)
    out.append(im)
    im = canvas()                                           # hare tracks
    for x, y in [(4, 12), (6, 8), (9, 5), (12, 1)]:
        px(im, x, y, SNOW_DD); px(im, x + 1, y + 1, SNOW_DD); px(im, x - 1, y + 2, SNOW_DD)
    out.append(im)
    im = canvas()                                           # grass poking through
    for a in (-0.7, -0.2, 0.4):
        line(im, 8, 11, round(8 + math.sin(a) * 5), round(11 - math.cos(a) * 5), TEAL)
    rect(im, 6, 11, 10, 11, WHITE)
    out.append(im)
    out.append(shift(decals()[0][-1], 0, 0))                # twig
    im = canvas()                                           # wind ripples
    for x, y, n in [(2, 5, 6), (6, 9, 7), (3, 13, 5)]:
        line(im, x, y, x + n, y, SNOW_DD); px(im, x + n + 1, y - 1, SNOW_DD)
    out.append(im)
    im = canvas()                                           # a lost mitten
    rect(im, 6, 6, 9, 11, RED); rect(im, 4, 8, 5, 9, RED); rect(im, 6, 11, 9, 12, SNOW)
    mitten = outline(im)
    im = canvas()                                           # a ski pole
    line(im, 3, 12, 12, 4, GREY_D); line(im, 11, 3, 13, 5, RED); line(im, 4, 9, 6, 12, K)
    return out * 2 + [im], mitten                           # doubled, so the pole turns up half as often


def frozen_in(frames, content):
    """Ice block frames with something showing through the front (the shards are left as they are)."""
    out = []
    for im in frames[:2]:
        shown = im.copy()
        small = content.crop(content.getbbox())
        small.putalpha(small.getchannel("A").point(lambda a: 205 if a else 0))   # behind a skin of ice
        shown.alpha_composite(small, ((16 - small.width) // 2, 14 - small.height))
        line(shown, 3, 11, 6, 8, ICE_L)
        out.append(shown)
    return out + [frames[2]]


def thin_ice():
    """Thin ice with 0-3 cracks: darker than an ice sheet, as the water shows through."""
    frames = []
    cracks = [[(3, 13, 6, 9), (6, 9, 6, 6)], [(6, 9, 11, 7), (11, 7, 14, 9), (6, 6, 3, 3)],
              [(11, 7, 12, 2), (6, 9, 9, 14), (0, 10, 3, 13)], [(3, 3, 8, 1), (9, 14, 14, 13), (12, 2, 15, 4), (3, 3, 0, 6)]]
    for n in range(4):
        im = Image.new("RGBA", (16, 16), hexc("6aa9d2"))
        for x, y, r in ((4, 5, 2.6), (12, 11, 3.0), (12, 3, 1.6)):               # dark water underneath
            ellipse(im, x, y, r + 0.6, r, hexc("558fc0"))
        for x, y in ((1, 9), (9, 5), (14, 7), (7, 12)):
            px(im, x, y, ICE_L)
        for i in range(n + 1):
            for a in cracks[i]:
                line(im, *a, WHITE if n == 0 or i < n else NAVY)
        if n == 3:
            for i in range(3):
                for x0, y0, x1, y1 in cracks[i]:
                    line(im, x0, y0 + 1, x1, y1 + 1, NAVY)
        frames.append(im)
    return frames


def chasm():
    im = Image.new("RGBA", (16, 16), hexc("141b33"))
    r = rng("chasm")
    for _ in range(9):
        px(im, r.randrange(16), r.randrange(16), hexc("1d2947"))
    return im


def chasm_side(im, side):
    """The crevasse's rim: an ice cliff below the north side, a lip of snow on the others."""
    if side == "N":
        for x in range(16):
            deep = 6 + [0, 1, 2, 1, 0, 2, 1, 0][x % 8]
            for y in range(deep):
                px(im, x, y, WHITE if y == 0 else ICE_M if y < 3 else ICE_D if y < 5 else hexc("2f5583"))
            if x % 5 == 3:
                line(im, x, 1, x, 4, ICE_L)
        return
    for x, y in _side_rows(side, 0):
        px(im, x, y, WHITE)
    for x, y in _side_rows(side, 1):
        px(im, x, y, ICE_D if (x * 5 + y * 3) % 7 < 5 else hexc("2f5583"))


def ice_bridge():
    """A slab of ice, walkway running up."""
    im = canvas()
    rect(im, 1, 0, 14, 15, ICE_M)
    rect(im, 1, 0, 1, 15, WHITE); rect(im, 14, 0, 14, 15, WHITE)
    rect(im, 0, 0, 0, 15, ICE_D); rect(im, 15, 0, 15, 15, ICE_D)
    for x, y in ((4, 5), (9, 12)):
        for t in range(3):
            px(im, x + t, y - t, WHITE)
    line(im, 7, 1, 11, 3, ICE_L)
    return im


def icicle_row():
    """Icicles hanging from a snowbank's face, then the stubs left once they've dropped. The first 16 rows are the wall's tile."""
    frames = []
    for lengths in ((9, 6, 11, 7), (2, 1, 2, 1)):
        im = canvas(16, 22)
        for i, n in enumerate(lengths):
            x = 1 + i * 4
            for y in range(n):
                w = 2 if y < n * 0.35 else 1 if y < n * 0.75 else 0
                rect(im, x, 10 + y, x + w, 10 + y, ICE_L)
                px(im, x, 10 + y, WHITE)
                if w:
                    px(im, x + w, 10 + y, ICE_D)
        frames.append(outline(im, hexc("2f5583")))
    return frames


def icicle_shadow():
    im = canvas()
    for x, y, r in ((3, 7, 2.4), (8, 10, 2.8), (12.5, 6, 2.2)):
        ellipse(im, x, y, r, r * 0.6, shadow(130))
    return im


def ski_ramp():
    """A ramp of packed snow between two rails, rising towards the top edge (the lip)."""
    im = canvas(32, 32)
    steps = [SNOW_DD, SNOW_D, hexc("c1d2ea"), SNOW, hexc("eef4fc"), WHITE]
    for y in range(32):
        rect(im, 3, y, 28, y, steps[min(5, (31 - y) * 6 // 32)])
    for base in (26, 18, 10):                               # red chevrons, the way to go
        for t in range(6):
            for d in (0, 1, 2):
                px(im, 15 - t, base + t // 2 + d - 1, PINK if d else RED)
                px(im, 16 + t, base + t // 2 + d - 1, PINK if d else RED)
    for x in (1, 29):
        rect(im, x, 0, x + 1, 31, BLUE_D)
        rect(im, x, 0, x, 31, SKY)
    rect(im, 1, 0, 30, 1, ORANGE)                           # the lip
    rect(im, 1, 2, 30, 2, SNOW_DD)
    return outline_inside(im)


def outline_inside(im):
    """A dark edge on the sprite's own border pixels (it fills its tiles, so there's no room outside)."""
    for x in range(im.width):
        for y in range(im.height):
            if (x in (0, im.width - 1) or y in (0, im.height - 1)):
                px(im, x, y, K)
    return im


def hot_spring():
    im = canvas(32, 32)
    ellipse(im, 15.5, 16.5, 15, 13.5, SNOW_DD)
    r = rng("spring_rocks")
    rocks = canvas(32, 32)
    for i in range(16):                                     # a ring of rocks, snow on their heads
        a = i / 16 * math.tau
        x, y, s = 15.5 + math.cos(a) * 12.6, 15.5 + math.sin(a) * 11.4, 2.4 + r.random()
        ellipse(rocks, x, y, s, s * 0.85, GREY_D)
        ellipse(rocks, x - 0.4, y - 0.7, s * 0.75, s * 0.5, SNOW if i % 3 else GREY_L)
    outline(rocks)
    im.alpha_composite(rocks)
    ellipse(im, 15.5, 16, 10.6, 9.2, BLUE_D)
    ellipse(im, 15.5, 16.6, 10, 8.4, hexc("37a3a6"))
    ellipse(im, 15.5, 17.2, 7.6, 6, hexc("5fcfc6"))
    ellipse(im, 14.5, 17, 4.2, 3.2, hexc("9be8d8"))
    for x, y in ((9, 13), (20, 12), (22, 19), (12, 22)):    # bubbles
        px(im, x, y, WHITE); px(im, x + 1, y, hexc("c9f5ec"))
    return im


def steam():
    """Wisps curling up off the pool (loops)."""
    frames = []
    for f in range(4):
        im = canvas(32, 32)
        for x0, phase in ((8, 0), (16, 2), (23, 1)):
            up = (f + phase) % 4
            for t in range(9):
                y = 26 - up * 5 - t
                x = round(x0 + math.sin((t + up * 3) * 0.7) * 2)
                a = max(0, 150 - up * 32 - abs(t - 4) * 14)
                px(im, x, y, (255, 255, 255, a)); px(im, x + 1, y, (255, 255, 255, a // 2 + 10))
        frames.append(im)
    return frames


def snowball():
    """A tile-wide snowball, its lumps rolling round (4 frames)."""
    frames = []
    for f in range(4):
        im = canvas()
        disc(im, 7.5, 7.5, 6.8, SNOW_D)
        disc(im, 6.9, 6.7, 5.7, SNOW)
        disc(im, 5.8, 5.4, 3.0, WHITE)
        for i in range(5):
            a = (f / 4 + i / 5) * math.tau
            x, y = round(7.5 + math.cos(a) * 4), round(7.5 + math.sin(a) * 4)
            px(im, x, y, SNOW_DD); px(im, x + 1, y, SNOW_DD); px(im, x, y - 1, WHITE)
        frames.append(outline(im))
    return frames


def snow_cannon():
    """A snow-making machine: a fat orange drum on a sled, facing right, down, left, up."""
    frames = []
    for dx, dy in [(1, 0), (0, 1), (-1, 0), (0, -1)]:
        im = canvas()
        ellipse(im, 8.5, 12, 6.4, 3, shadow())
        b = canvas()
        rect(b, 2, 11, 13, 12, GREY_DD)                     # sled
        rect(b, 6, 9, 9, 11, GREY_D)
        for t in range(-4, 6):
            half = 2 if t < -1 else 3 if t < 4 else 4
            c = GREY_D if t < -2 else YELLOW if t == 0 else ORANGE
            for s in range(-half, half + 1):
                x, y = (7 + dx * t, 6 + s) if dx else (7 + s, 6 + dy * t)
                px(b, x, y, NAVY if t == 5 and abs(s) < half else TAN if s == -half + 1 and c == ORANGE else c)
        outline(b)
        im.alpha_composite(b)
        frames.append(im)
    return frames


def frozen_fence():
    im = canvas()
    ellipse(im, 8, 14, 7, 1.4, shadow())
    b = canvas()
    for y in (6, 10):
        rect(b, 0, y, 15, y + 1, BROWN); rect(b, 0, y, 15, y, SNOW)
    for x in (2, 7, 12):
        rect(b, x, 4, x + 2, 13, BROWN); rect(b, x, 4, x, 13, TAN)
        rect(b, x, 3, x + 2, 4, WHITE)
        px(b, x + 1, 8, ICE_L); px(b, x + 1, 9, ICE_M)
    for x in (5, 10):                                       # icicles off the rails
        px(b, x, 8, ICE_L); px(b, x, 12, ICE_L); px(b, x, 13, ICE_M)
    outline(b)
    im.alpha_composite(b)
    return im


def warming_hut():
    """A little log hut with a snowy roof, a lit window and a smoking chimney."""
    im = canvas(32, 32)
    ellipse(im, 16, 28.5, 14.5, 3, shadow())
    b = canvas(32, 32)
    for y in range(15, 29):                                 # logs
        rect(b, 4, y, 27, y, [TAN, BROWN, BROWN_D][(y - 15) % 3])
    for x in (4, 27):
        rect(b, x, 15, x, 28, BROWN_D)
    rect(b, 7, 18, 12, 28, BROWN_D); rect(b, 8, 19, 11, 28, PLUM); px(b, 11, 24, YELLOW)   # door
    rect(b, 16, 18, 24, 24, BROWN_D); rect(b, 17, 19, 23, 23, YELLOW)                      # window
    rect(b, 17, 19, 23, 19, WHITE); line(b, 20, 19, 20, 23, BROWN_D); line(b, 17, 21, 23, 21, BROWN_D)
    rect(b, 22, 2, 25, 8, GREY_D); rect(b, 22, 2, 22, 8, GREY_L); rect(b, 21, 1, 26, 2, WHITE)
    for y in range(4, 16):                                  # snow on the roof
        half = min(15, 6 + (y - 4))
        rect(b, 16 - half, y, 15 + half, y, WHITE if y < 10 else SNOW if y < 14 else SNOW_D)
    for x in range(2, 30, 3):
        rect(b, x, 16, x, 16 + x % 2 + 1, ICE_L)
    outline(b)
    im.alpha_composite(b)
    return im


def gold_pop():
    """A coin hopping up out of a broken block."""
    return [shift(coin()[f % 4], 0, y) for f, y in enumerate((4, 1, -1, -2))]


def gust_streaks():
    """The Windsock's wind curls, dark enough to read on snow."""
    return [recolor(im, {WHITE: hexc("4f74ad"), ICE: hexc("7f97bd")}) for im in wind_streak()]


def glacier_art():
    """Every sprite in Resources/GlacierArt: the names CourseGenerator looks up, as course_art()."""
    decal_list, mitten = glacier_decals()
    chips = {TAN: ICE_M, SKIN: WHITE, BROWN: ICE_D}
    return [
        ("Tilemaps/GlacierIce-Sheet.png", ice_tiles(), ["Ice0", "Ice1"], {"tiles": True}),
        ("Tilemaps/GlacierIceLips-Sheet.png", edge_tiles(ice_lip_side), [f"IceLip{i}" for i in range(16)],
         {"tiles": True, "columns": 8}),
        ("Tilemaps/GlacierDriftLips-Sheet.png", edge_tiles(drift_lip_side), [f"SandLip{i}" for i in range(16)],
         {"tiles": True, "columns": 8}),
        ("Tilemaps/GlacierBanks-Sheet.png", [recolor(im, {BROWN: SNOW_D, TAN: WHITE}) for im in edge_tiles(bank_side)],
         [f"Bank{i}" for i in range(16)], {"tiles": True, "columns": 8}),
        ("Tilemaps/GlacierWallShadow.png", [wall_shadow()], ["WallShadow"], {"tiles": True}),
        ("Tilemaps/GlacierDecals-Sheet.png", decal_list + [mitten],
         [f"Decal{i}" for i in range(len(decal_list))] + ["DecalTee"], {"tiles": True, "columns": 7}),
        ("Obstacles/GlacierIceBlock-Sheet.png", ice_block_frames(), [f"IceBlock{i}" for i in range(3)], {}),
        ("Obstacles/GlacierIceBlockGold-Sheet.png", frozen_in(ice_block_frames(), coin()[0]), [f"IceBlockGold{i}" for i in range(3)], {}),
        ("Obstacles/GlacierIceBlockChest-Sheet.png", frozen_in(ice_block_frames(), chest_frames()[0].resize((11, 11), Image.NEAREST)),
         [f"IceBlockChest{i}" for i in range(3)], {}),
        ("Tilemaps/GlacierThinIce-Sheet.png", thin_ice(), [f"ThinIce{i}" for i in range(4)], {"tiles": True}),
        ("Tilemaps/GlacierChasm-Sheet.png", [chasm(), ice_bridge()], ["Chasm", "IceBridge"], {"tiles": True}),
        ("Tilemaps/GlacierChasmEdges-Sheet.png", edge_tiles(chasm_side), [f"ChasmEdge{i}" for i in range(16)],
         {"tiles": True, "columns": 8}),
        ("Obstacles/GlacierIcicles-Sheet.png", icicle_row(), ["IcicleRow0", "IcicleRow1"], {"pivot": (0.5, 14 / 22)}),
        ("Obstacles/GlacierIcicleShadow.png", [icicle_shadow()], ["IcicleShadow"], {}),
        ("Obstacles/GlacierSkiRamp.png", [ski_ramp()], ["SkiRamp"], {}),
        ("Obstacles/GlacierHotSpring.png", [hot_spring()], ["HotSpring"], {}),
        ("FX/Steam-Sheet.png", steam(), [f"Steam{i}" for i in range(4)], {}),
        ("Obstacles/GlacierSnowChute.png", [recolor(burrow(), {BROWN_D: SNOW_DD, BROWN: SNOW, TAN: WHITE, GREEN: SNOW_D, LIME: WHITE})],
         ["SnowChute"], {}),
        ("Obstacles/GlacierSnowball-Sheet.png", snowball(), [f"Snowball{i}" for i in range(4)], {}),
        ("Obstacles/GlacierSnowCannon-Sheet.png", snow_cannon(), [f"SnowCannon{i}" for i in range(4)], {}),
        ("FX/SnowSpray-Sheet.png", [recolor(im, {CYAN: SNOW_D, SKY: SNOW_DD}) for im in spray()], [f"SnowSpray{i}" for i in range(4)], {}),
        ("FX/GustStreak-Sheet.png", gust_streaks(), [f"GustStreak{i}" for i in range(3)], {}),
        ("FX/GoldPop-Sheet.png", gold_pop(), [f"GoldPop{i}" for i in range(4)], {}),
        ("Obstacles/GlacierFence.png", [frozen_fence()], ["FrozenFence"], {}),
        ("Obstacles/GlacierHut.png", [warming_hut()], ["WarmingHut"], {}),
        ("FX/IceChips-Sheet.png", [recolor(im, chips) for im in splinters()], [f"IceChips{i}" for i in range(3)], {}),
        ("Obstacles/GlacierFurniture-Sheet.png", [snow_on(im) for im in (bench(), ball_washer(), yardage_post(), bin_prop())],
         ["Bench", "BallWasher", "YardagePost", "Bin"], {}),
        ("Obstacles/GlacierHoleSign.png", [snow_on(hole_sign())], ["HoleSign"], {"pivot": (0.5, 1.5 / HOLE_SIGN_H)}),
    ]


def write_glacier():
    """The Glacier's tiles, reskins and art bank. Call after CourseArt is written: they share sprite names."""
    write_sheet("Tilemaps/GlacierTerrain-Sheet.png", glacier_terrain(), columns=3, tiles=True,
                names=["Snow_Light", "Snow_Dark", "Snow_Rough", "Snow_Green", "Snowdrift", "Snow_TeeBox"])
    write_sheet("Tilemaps/GlacierWater-Sheet.png", glacier_water(), tiles=True)
    write_sheet("Tilemaps/GlacierWalls-Sheet.png", [recolor(im, SNOW_CAP) for im in course_wall_edges(pine_fill, ice_face)],
                columns=8, tiles=True)
    write_sheet("Tilemaps/GlacierWallCorners-Sheet.png", [recolor(im, SNOW_CAP) for im in course_wall_corners()],
                columns=8, tiles=True)
    write_sheet("Obstacles/GlacierSkiArrows-Sheet.png", ski_arrows(), tiles=True)
    write_sheet("Obstacles/GlacierPine.png", snowy_pine(), pivot=(0.5, 0.3))
    write_sheet("Obstacles/GlacierShrub.png", frozen_shrub())
    write_sheet("Obstacles/GlacierBumper-Sheet.png", crystal_bumper())
    write_sheet("Obstacles/GlacierWindmill.png", snowy_windmill(), names=["GlacierWindmill_Base", "GlacierWindmill_Blades"])
    names = []
    for rel, frames, sprite_names, kw in glacier_art():
        write_sheet(rel, frames, names=sprite_names, **kw)
        names += sprite_names
    write_sprite_bank("Resources/GlacierArt.asset", COURSE_ART_SCRIPT_GUID, names + [f"Dust-Sheet_{i}" for i in range(5)])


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
    # Phase 9b: the Forest's newer obstacles, wall furniture, the tee sign, decals and bank edges.
    # CourseArt (Resources) lists them so CourseGenerator finds them by name.
    course_names = []
    for rel, frames, names, kw in course_art():
        write_sheet(rel, frames, names=names, **kw)
        course_names += names
    write_sprite_bank("Resources/CourseArt.asset", COURSE_ART_SCRIPT_GUID,
                      course_names + [f"Dust-Sheet_{i}" for i in range(5)])
    write_glacier()
    write_sheet("Clubhouse/ProShop.png", pro_shop(), pivot=(0.5, (SHOP_H - SHOP_BASE) / SHOP_H))
    write_sheet("Clubhouse/CourseSign.png", course_sign(), pivot=(0.5, 2 / 32))
    write_sheet("Clubhouse/Scoreboard.png", scoreboard(), pivot=(0.5, (BOARD_H - BOARD_BASE) / BOARD_H),
                names=["Scoreboard"])
    write_sheet("Clubhouse/TrophyCase.png", trophy_case(), pivot=(0.5, (BOARD_H - BOARD_BASE) / BOARD_H),
                names=["TrophyCase"])
    write_sheet("Tee/Tee-Sheet.png", tee(),
                names=["Tee_Idle0", "Tee_Idle1", "Tee_Windup0", "Tee_Windup1", "Tee_Dash",
                       "Tee_Hurt", "Tee_Death0", "Tee_Death1", "Tee_Blink"])
    flag_pivot = ((FLAG_PAD + FLAG_POLE_X + 1) / FLAG_W, 2.5 / FLAG_H)
    write_sheet("Enemies/WindFlag-Sheet.png", wind_flag(), columns=4, pivot=flag_pivot,
                names=["WindFlag_" + n for n in FLAG_NAMES])
    write_sheet("Enemies/LaserFlag-Sheet.png", laser_flag(), columns=4, pivot=flag_pivot,
                names=["LaserFlag_" + n for n in FLAG_NAMES])
    write_sheet("FX/WindStreak-Sheet.png", wind_streak())
    write_sheet("FX/LaserBeam-Sheet.png", laser_beam(), pivot=(0.0, 0.5),
                names=["LaserBeam_0", "LaserBeam_1", "LaserBeam_2", "LaserAim"])
    write_sheet("FX/LaserHit-Sheet.png", laser_hit())
    write_sheet("Enemies/Gopher-Sheet.png", gopher(), columns=5, pivot=(0.5, 3.5 / 16),
                names=["Gopher_" + n for n in GOPHER_NAMES])
    write_sheet("Enemies/BallMachine-Sheet.png",
                ball_machine() + ball_machine_aim("up") + ball_machine_aim("down"), columns=7,
                pivot=(0.5, 2.5 / MACHINE_W),
                names=["BallMachine_" + n for n in MACHINE_NAMES]
                + ["BallMachine_Up" + n for n in MACHINE_AIM_NAMES]
                + ["BallMachine_Down" + n for n in MACHINE_AIM_NAMES])
    write_sheet("Enemies/RangeBall-Sheet.png", range_ball())
    cart_names, cart_frames = golf_cart()
    write_sheet("Enemies/GolfCart-Sheet.png", cart_frames, columns=6, pivot=CART_PIVOT, names=cart_names)
    caddie_names, caddie_frames = caddie()
    write_sheet("Enemies/Caddie-Sheet.png", caddie_frames, pivot=CADDIE_PIVOT, names=caddie_names)
    umbrella_names, umbrella_frames = umbrella_caddie()
    write_sheet("Enemies/UmbrellaCaddie-Sheet.png", umbrella_frames, pivot=UMBRELLA_PIVOT, names=umbrella_names)
    write_sheet("Enemies/Goose-Sheet.png", goose(), columns=6, pivot=GOOSE_PIVOT, names=["Goose_" + n for n in GOOSE_NAMES])
    write_sheet("Enemies/Marshal-Sheet.png", [marshal_frame(n[:-1], int(n[-1])) for n in MARSHAL_NAMES],
                pivot=MARSHAL_PIVOT, names=["Marshal_" + n for n in MARSHAL_NAMES])
    write_sheet("Enemies/RakeKnight-Sheet.png", [knight_frame(n[:-1], int(n[-1])) for n in KNIGHT_NAMES],
                pivot=KNIGHT_PIVOT, names=["RakeKnight_" + n for n in KNIGHT_NAMES])
    write_sheet("Enemies/RakeKnightRake.png", [knight_rake()], pivot=(4 / 18, 0.5), names=["RakeKnightRake"])
    write_sheet("FX/RakeKnightCone.png", [knight_cone()], names=["RakeKnightCone"])
    write_sheet("Enemies/Magpie-Sheet.png", [magpie_frame(n[:-1], int(n[-1])) for n in MAGPIE_NAMES],
                names=["Magpie_" + n for n in MAGPIE_NAMES])
    write_sheet("Enemies/RoboMower-Sheet.png", [robo_mower_frame(n[:-1], int(n[-1])) for n in ROBO_MOWER_NAMES],
                pivot=(8 / 22, 0.5), names=["RoboMower_" + n for n in ROBO_MOWER_NAMES])
    write_sheet("FX/MownGrass.png", [mown_grass()], names=["MownGrass"])
    write_sheet("FX/MagpieShadow.png", [magpie_shadow()], names=["MagpieShadow"])
    write_sheet("FX/MarshalRing-Sheet.png", marshal_ring(), columns=8, names=[f"MarshalRing{i}" for i in range(24)])
    write_sheet("FX/UmbrellaDome-Sheet.png", umbrella_dome(), names=["UmbrellaDome0", "UmbrellaDome1"])
    write_sheet("Enemies/CartMine-Sheet.png", cart_mine(), pivot=(0.5, 4.5 / 10), names=["Mine0", "Mine1", "Mine2"])
    write_sheet("FX/DizzyStars-Sheet.png", dizzy_stars(), names=[f"Stars{i}" for i in range(4)])
    write_sheet("FX/CartLane.png", [cart_lane()], pivot=(0.0, 0.5), names=["CartLane"])
    trex_names, trex_frames = tee_rex()
    write_sheet("Enemies/TeeRex-Sheet.png", trex_frames, columns=11, pivot=TREX_PIVOT, names=trex_names)
    write_sheet("Enemies/TeeRexCrown.png", [teerex_crown()], names=["TeeRex_Crown0"])
    write_sheet("FX/LandingShadow-Sheet.png", teerex_landing(), names=["Landing0", "Landing1"])
    write_sheet("FX/Shockwave-Sheet.png", shockwave(), names=[f"Shockwave{i}" for i in range(6)])
    write_sheet("FX/Divot-Sheet.png", divots(), names=["Divot0", "Divot1"])
    trex_bank = (trex_names + ["TeeRex_Crown0", "Landing0", "Landing1"] + [f"Shockwave{i}" for i in range(6)]
                 + ["Divot0", "Divot1"])
    queen_names, queen_frames = gopher_queen()
    write_sheet("Enemies/GopherQueen-Sheet.png", queen_frames, columns=7, pivot=QUEEN_PIVOT, names=queen_names)
    write_sheet("Enemies/GopherQueenTiara.png", [queen_tiara_prop()], names=["GopherQueen_Tiara0"])
    write_sheet("FX/BigMound-Sheet.png", big_mound(), names=["BigMound0", "BigMound1"])
    write_sheet("FX/DirtBurst-Sheet.png", dirt_burst(), names=[f"DirtBurst{i}" for i in range(5)])
    write_sheet("FX/DirtTrail-Sheet.png", dirt_trail(), names=[f"DirtTrail{i}" for i in range(4)])
    write_sheet("FX/DirtClod-Sheet.png", dirt_clod(), names=["Clod0", "Clod1"])
    write_sheet("FX/Crumble-Sheet.png", crumble(), names=["Crumble0", "Crumble1"])
    queen_bank = (queen_names + ["GopherQueen_Tiara0", "BigMound0", "BigMound1"]
                  + [f"DirtBurst{i}" for i in range(5)] + [f"DirtTrail{i}" for i in range(4)]
                  + ["Clod0", "Clod1", "Crumble0", "Crumble1"])
    sock_names, sock_frames = windsock()
    write_sheet("Enemies/Windsock-Sheet.png", sock_frames, columns=7, pivot=SOCK_PIVOT, names=sock_names)
    write_sheet("Enemies/WindsockPole.png", [windsock_pole(), windsock_pole(bare=True)], pivot=POLE_PIVOT,
                names=["Windsock_Pole0", "Windsock_PoleBare0"])
    write_sheet("FX/Tornado-Sheet.png", tornado(), pivot=(0.5, 2 / 28), names=[f"Tornado{i}" for i in range(4)])
    write_sheet("FX/HurricaneDebris.png", hurricane_debris(), names=["Debris_Branch0", "Debris_Tee0"])
    write_sheet("FX/WindArrow.png", [wind_arrow()], names=["WindArrow0"])
    sock_bank = (sock_names + ["Windsock_Pole0", "Windsock_PoleBare0"] + [f"Tornado{i}" for i in range(4)]
                 + ["Debris_Branch0", "Debris_Tee0", "WindArrow0"] + [f"WindStreak-Sheet_{i}" for i in range(3)])
    light_names, light_frames = lighthouse()
    write_sheet("Enemies/Lighthouse-Sheet.png", light_frames, columns=9, pivot=LIGHT_PIVOT, names=light_names)
    write_sheet("Enemies/LighthouseTop.png", [lighthouse_top()], names=["Lighthouse_Top0"])
    write_sheet("Obstacles/Pillar-Sheet.png", [pillar(i) for i in range(4)], pivot=PILLAR_PIVOT,
                names=[f"Pillar{i}" for i in range(4)])
    # The beams reuse the laser flag's cross-sections, impact and hit sparks.
    light_bank = (light_names + ["Lighthouse_Top0"] + [f"Pillar{i}" for i in range(4)]
                  + ["LaserBeam_0", "LaserBeam_1", "LaserBeam_2", "LaserAim"]
                  + [f"LaserHit-Sheet_{i}" for i in range(3)] + [f"HitSpark-Sheet_{i}" for i in range(4)])
    boom = fire_explosion()
    write_sheet("FX/CartBoom-Sheet.png", boom, names=[f"Boom{i}" for i in range(len(boom))])
    write_sheet("UI/BossBar.png", list(boss_bar_layers()), names=["BossBar_Back", "BossBar_Fill", "BossBar_Shell"])
    # BossArt (Resources) lists the boss sprites so GolfCart, Caddie and BossBar find them by name.
    write_sprite_bank("Resources/BossArt.asset", BOSS_ART_SCRIPT_GUID,
                      cart_names + caddie_names + ["Mine0", "Mine1", "Mine2"] + [f"Stars{i}" for i in range(4)]
                      + ["CartLane"] + [f"Boom{i}" for i in range(len(boom))]
                      + ["BossBar_Back", "BossBar_Fill", "BossBar_Shell"] + [f"Dust-Sheet_{i}" for i in range(5)]
                      + trex_bank + queen_bank + sock_bank + light_bank,
                      extra=["  flashMaterial: {fileID: 2100000, guid: 4b8e2d1c9a7f4e3db6c5a4f3e2d1c0b9, type: 2}"])
    # Minimap; HudArt (Resources) lists the sprites so the Minimap finds them by name.
    b = MAP_FRAME_BORDER
    write_sheet("UI/Minimap/MapFrame.png", [map_frame()], names=["Map_Frame"], borders={"Map_Frame": (b, b, b, b)})
    map_icon_names = ["Map_Flag", "Map_Skull", "Map_Unknown"]
    write_sheet("UI/Minimap/MapIcons.png", map_icons(), names=map_icon_names)
    # Run summary (Phase 7a): choice-screen buttons, scorecard marks.
    bb = BTN_BORDER
    write_sheet("UI/RunSummary/ChoiceButton.png", choice_buttons(), names=["Btn_Base", "Btn_Rim"],
                borders={"Btn_Base": (bb, bb, bb, bb), "Btn_Rim": (bb, bb, bb, bb)})
    action_names = ["Act_Reroll", "Act_Banish", "Act_Skip"]
    write_sheet("UI/RunSummary/ChoiceActions.png", choice_action_icons(), names=action_names)
    mark_names = ["Score_Circle", "Score_DoubleCircle", "Score_Square", "Score_DoubleSquare"]
    write_sheet("UI/RunSummary/ScoreMarks.png", score_marks(), names=mark_names)
    # Run rewards (Phase 7b): doorway rewards, chests, elites, the Caddie Shack.
    reward_icon_list = reward_icons()
    reward_icon_names = [n for n, _ in reward_icon_list]
    write_sheet("UI/Rewards/RewardIcons.png", [im for _, im in reward_icon_list], columns=8, names=reward_icon_names)
    elite_list = elite_markers()
    elite_names = [n for n, _ in elite_list]
    write_sheet("UI/Rewards/EliteMarkers.png", [im for _, im in elite_list], names=elite_names)
    write_sheet("Obstacles/Chest-Sheet.png", chest_frames(), pivot=(0.5, 3.5 / 16), names=["Chest0", "Chest1", "Chest2"])
    write_sheet("FX/RewardPlate-Sheet.png", reward_plate(), pivot=(0.5, 11.5 / 16), names=["RewardPlate0", "RewardPlate1"])
    write_sheet("Obstacles/RewardSign.png", reward_sign(), pivot=(0.5, 2 / SIGN_H), names=["RewardSign"])
    write_sheet("FX/WarnRing-Sheet.png", warn_ring(), names=["WarnRing0", "WarnRing1"])
    reward_bank = (reward_icon_names + elite_names + ["Chest0", "Chest1", "Chest2", "RewardPlate0", "RewardPlate1",
                   "RewardSign", "WarnRing0", "WarnRing1"])
    map_reward_list = map_reward_icons()
    map_reward_names = [n for n, _ in map_reward_list]
    write_sheet("UI/Minimap/MapRewardIcons.png", [im for _, im in map_reward_list], names=map_reward_names)
    reward_bank += map_reward_names
    # Achievements (Phase 7d): the trophy case's cup and padlock.
    trophy_list = trophy_icons()
    trophy_names = [n for n, _ in trophy_list]
    write_sheet("UI/Trophies/TrophyIcons.png", [im for _, im in trophy_list], names=trophy_names)
    # The Space items (Bump / Stop) and the clubhouse stand where you pick one.
    space_list = space_item_icons()
    space_names = [n for n, _ in space_list]
    write_sheet("UI/Icons/SpaceItems.png", [im for _, im in space_list], names=space_names)
    write_sheet("Clubhouse/SpaceStand.png", space_stand(), pivot=(0.5, (BOARD_H - BOARD_BASE) / BOARD_H),
                names=["SpaceStand"])
    # The clubs (Phase 14), their rack, and the Wedge's lob.
    club_list = club_icons()
    club_names = [n for n, _ in club_list]
    write_sheet("UI/Icons/Clubs.png", [im for _, im in club_list], names=club_names)
    write_sheet("Clubhouse/ClubRack.png", club_rack(), pivot=(0.5, (BOARD_H - BOARD_BASE) / BOARD_H), names=["ClubRack"])
    write_sheet("FX/LobShadow.png", lob_shadow(), names=["LobShadow"])
    write_sheet("FX/LobRing.png", lob_ring(), names=["LobRing"])
    write_sheet("FX/LobLand-Sheet.png", lob_land(), names=[f"LobLand{i}" for i in range(5)])
    club_bank = club_names + ["ClubRack", "LobShadow", "LobRing"] + [f"LobLand{i}" for i in range(5)]
    write_sheet("UI/Icons/Coin-Sheet.png", coin())
    write_sheet("UI/Icons/Icons.png", icons(), names=["Icon_Stroke", "Icon_Par", "Icon_Heart"])
    write_sheet("Tilemaps/CourseWalls-Sheet.png", course_wall_edges(), columns=8, tiles=True)
    write_sheet("Tilemaps/CourseWallCorners-Sheet.png", course_wall_corners(), columns=8, tiles=True)
    write_sheet("Abilites/Fire/Ember-Sheet.png", ember())
    write_sheet("Abilites/Winter/FrostNova-Sheet.png", frost_nova())
    write_sheet("Abilites/Winter/FrostPatch-Sheet.png", frost_patch())
    write_sheet("Abilites/Lightning/Zap-Sheet.png", zap())
    write_sheet("Abilites/Holy/Halo-Sheet.png", halo())
    write_sheet("Abilites/Holy/HolyCircle-Sheet.png", holy_circle())
    write_sheet("Abilites/Holy/HolyBurst-Sheet.png", holy_burst())
    write_sheet("Abilites/Holy/Spirit-Sheet.png", spirit())
    write_sheet("Abilites/Holy/LightArrow.png", light_arrow())
    write_sheet("Abilites/Holy/LightHit-Sheet.png", light_hit())
    write_sheet("Abilites/Weapon/Boomerang.png", boomerang())
    write_sheet("Abilites/Weapon/Sword.png", sword())
    write_sheet("Abilites/Weapon/Shuriken-Sheet.png", shuriken())
    write_sheet("Abilites/Fire/Fireball-Sheet.png", fireball())
    write_sheet("Abilites/Winter/IceShard.png", ice_shard())
    write_sheet("Abilites/Winter/IceHit-Sheet.png", ice_hit())
    write_sheet("Abilites/Lightning/BallLightning-Sheet.png", ball_lightning())
    write_sheet("Abilites/Fire/FirePatch-Sheet.png", fire_patch())
    write_sheet("Abilites/Lightning/StaticPatch-Sheet.png", static_patch())
    write_sheet("Abilites/Winter/FrostCrystal-Sheet.png", frost_crystal())
    write_sheet("Abilites/Lightning/TeslaNode-Sheet.png", tesla_node())
    write_sheet("Abilites/Lightning/StoredCharge-Sheet.png", stored_charge())
    write_sheet("Abilites/Weapon/OrbitBlade.png", orbit_blade())
    write_sheet("Abilites/Weapon/Caltrop-Sheet.png", caltrop())
    write_sheet("Abilites/Holy/SmiteBeam-Sheet.png", smite_beam(), pivot=(0.5, 3 / 64))
    write_sheet("Abilites/Winter/Blizzard-Sheet.png", blizzard_circle())
    write_sheet("Abilites/Winter/Icicle-Sheet.png", icicle_drop(), pivot=(0.5, 5.5 / 40))
    write_sheet("Abilites/Winter/SnowWave-Sheet.png", snow_wave())
    write_sheet("Abilites/Void/VoidSwirl-Sheet.png", void_swirl())
    write_sheet("Abilites/Void/BlackHole-Sheet.png", void_swirl(core=8.0))
    write_sheet("Abilites/Void/VoidBurst-Sheet.png", void_burst())
    write_sheet("Abilites/Void/VoidHit-Sheet.png", void_hit())
    write_sheet("Abilites/Void/MarkSigil-Sheet.png", mark_sigil())
    write_sheet("Abilites/Fire/PowderPatch-Sheet.png", powder_patch())
    write_sheet("Abilites/Fire/HotWall-Sheet.png", hot_wall())
    write_sheet("Abilites/Winter/BlackIce-Sheet.png", black_ice())
    write_sheet("Abilites/Winter/IceBlock.png", ice_block())
    write_sheet("Abilites/Holy/MirrorHalo-Sheet.png", mirror_halo())
    write_sheet("Abilites/Holy/Gavel-Sheet.png", gavel_slam(), pivot=(0.5, 1 - (GAVEL_Y + 0.5) / GAVEL_H))
    write_sheet("Abilites/Pro/ForeWave-Sheet.png", fore_wave(), pivot=(0.0, 0.5))
    write_sheet("Abilites/Pro/ForeShout-Sheet.png", fore_shout())
    write_sheet("Abilites/Pro/SweetStrike-Sheet.png", sweet_strike())
    write_sheet("Abilites/Pro/SweetAura-Sheet.png", sweet_aura())
    write_sheet("UI/Cards/Card.png", list(card_layers()), names=["Card_Base", "Card_Accent", "Card_Header", "Card_Glow"])
    write_sheet("UI/Cards/CardPips.png", card_pips(), names=["Pip_Empty", "Pip_Full"])
    write_sheet("UI/Cards/BadgeNew.png", badge_new(), names=["Badge_New"])
    write_sheet("UI/Cards/CardRims.png", card_rims(), names=["Card_RimRare", "Card_RimEpic"])
    write_sheet("UI/Cards/CardShine.png", card_shine(), columns=6,
                names=[f"Card_Shine_{i}" for i in range(CARD_SHINE_FRAMES)])
    write_sheet("UI/Cards/BadgeRarity.png", rarity_badges(), names=["Badge_Rare", "Badge_Epic"])
    icon_names, icon_frames = icons_cards()
    write_sheet("UI/Cards/CardIcons.png", icon_frames, columns=8, names=icon_names)
    # Relics (Phase 13): their icons, crits and Range Bucket's ball. Fore!, Eagle Eye and Sweet Spot reuse the Pro art.
    relic_list = relic_icons()
    relic_names = [n for n, _ in relic_list]
    write_sheet("UI/Icons/Relics.png", [im for _, im in relic_list], columns=6, names=relic_names)
    write_sheet("FX/CritSpark-Sheet.png", crit_spark(), names=[f"CritSpark{i}" for i in range(5)])
    write_sheet("FX/CritPop-Sheet.png", shout("CRIT!", YELLOW, ORANGE), names=[f"CritPop{i}" for i in range(8)])
    write_sheet("FX/PracticeBall.png", practice_ball(), names=["PracticeBall0"])
    # Legendary blessings, club upgrades and the rings of Grace and Block (Phase 14b).
    write_sheet("UI/Cards/CardRimLegendary.png", [card_rim_legendary()], names=["Card_RimLegendary"])
    write_sheet("UI/Cards/BadgeLegendary.png", [badge_legendary()], names=["Badge_Legendary"])
    legend_list = legendary_icons()
    write_sheet("UI/Icons/Legendaries.png", [im for _, im in legend_list], names=[n for n, _ in legend_list])
    upgrade_list = club_upgrade_icons()
    write_sheet("UI/Icons/ClubUpgrades.png", [im for _, im in upgrade_list], columns=6, names=[n for n, _ in upgrade_list])
    write_sheet("Abilites/Holy/GraceAura-Sheet.png", sweet_aura(24, YELLOW, SKIN))
    write_sheet("Abilites/Pro/BlockAura-Sheet.png", sweet_aura(22, ICE, SKY))
    growth_bank = (["Card_RimLegendary", "Badge_Legendary"] + [n for n, _ in legend_list] + [n for n, _ in upgrade_list]
                   + ["LightArrow_0"] + [f"LightHit-Sheet_{i}" for i in range(4)]
                   + [f"GraceAura-Sheet_{i}" for i in range(4)] + [f"BlockAura-Sheet_{i}" for i in range(4)])
    relic_bank = (relic_names + ["Icon_Fore", "Icon_EagleEye", "Icon_SweetSpot"]
                  + [f"CritSpark{i}" for i in range(5)] + [f"CritPop{i}" for i in range(8)] + ["PracticeBall0"]
                  + [f"ForeWave-Sheet_{i}" for i in range(5)] + [f"ForeShout-Sheet_{i}" for i in range(8)]
                  + [f"SweetStrike-Sheet_{i}" for i in range(6)] + [f"SweetAura-Sheet_{i}" for i in range(4)]
                  + [f"HitSpark-Sheet_{i}" for i in range(4)])
    write_sprite_bank("Resources/HudArt.asset", HUD_ART_SCRIPT_GUID,
                      ["Map_Frame"] + map_icon_names + ["Btn_Base", "Btn_Rim"] + action_names + mark_names
                      + ["Scoreboard", "TrophyCase"] + reward_bank + trophy_names + space_names + ["SpaceStand"]
                      + relic_bank + club_bank + growth_bank)
    write_sheet("UI/Cards/CardRimEvolved.png", [card_rim_evolved()], names=["Card_RimEvolved"])
    write_sheet("UI/Cards/BadgeEvolved.png", [badge_evolved()], names=["Badge_Evolved"])
    evo_icons = evolved_icons(icon_names, icon_frames)
    write_sheet("UI/Cards/EvolvedIcons.png", [im for _, im in evo_icons], columns=8, names=[n for n, _ in evo_icons])

    # Pro shop stock; ShopArt (Resources) lists every sprite so the shop code finds them by name.
    skin_names, skin_frames = ball_skins()
    write_sheet("Shop/BallSkins.png", skin_frames, columns=12, names=skin_names)
    hat_list = hats()
    write_sheet("Shop/Hats.png", [im for _, im in hat_list], names=[n for n, _ in hat_list], pivot=HAT_PIVOT)
    trail_names, trail_list = trails_sheet()
    write_sheet("Shop/Trails.png", trail_list, columns=12, names=trail_names)
    trail_icon_list = trail_icons()
    write_sheet("Shop/TrailIcons.png", [im for _, im in trail_icon_list], names=[n for n, _ in trail_icon_list])
    write_sheet("Shop/ShopSlot.png", shop_slot_layers(), names=["Slot_Base", "Slot_Rim", "Slot_Glow"])
    shop_icon_list = shop_icons()
    write_sheet("Shop/ShopIcons.png", [im for _, im in shop_icon_list], names=[n for n, _ in shop_icon_list])
    write_sprite_bank("Resources/ShopArt.asset", SHOP_ART_SCRIPT_GUID,
                      skin_names + [n for n, _ in hat_list] + trail_names + [n for n, _ in trail_icon_list]
                      + ["Slot_Base", "Slot_Rim", "Slot_Glow"] + [n for n, _ in shop_icon_list] + ["Coin-Sheet_0"])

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
