"""ART-03: Disciple locomotion sheets (Idle, Run, Jump rise / apex / fall, Land).

Source of these PNGs in Assets/_Project/Art/Characters/Disciple/ (art bible §8: the
PNG is an export of this script, do not hand-edit it):

    chr_disciple_idle_loop.png  6 frames   8 fps  (frame 0 == approved v8 idle frame)
    chr_disciple_run.png        8 frames  12 fps
    chr_disciple_jump_rise.png  2 frames  10 fps
    chr_disciple_jump_apex.png  1 frame
    chr_disciple_jump_fall.png  2 frames  10 fps
    chr_disciple_land.png       2 frames  12 fps

Every sheet is a horizontal strip of 64x64 cells, no padding, feet on the bottom row
(pivot Bottom). Frame counts follow the tech doc §5.2.

The body is the v8 idle drawing of tools/art/draw_disciple_idle.py rebuilt as a
small rig: every part of v8 goes through a transform (torso lean / breathing,
rigid head and arms, cloth rotation + wave for flaps, panels and ponytail), and the
legs are drawn by two-bone IK when a pose needs them to move. With all transforms at
rest the rig reproduces v8 pixel for pixel; the script asserts this against the
approved chr_disciple_idle.png, so the character cannot drift from the approved frame.

Usage: python tools/art/draw_disciple_locomotion.py [art_out_dir] [contact_sheet_path]
Defaults: Assets/_Project/Art/Characters/Disciple and
production/qa/evidence/art-03-locomotion-contact.png.
"""
import math
import sys
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
ART_DIR = ROOT / "Assets/_Project/Art/Characters/Disciple"
APPROVED_IDLE = ART_DIR / "chr_disciple_idle.png"
PALETTE = ROOT / "Assets/_Project/Art/palette.png"
CONTACT = ROOT / "production/qa/evidence/art-03-locomotion-contact.png"

HEX = {
    "Void": "0b0a12", "Shadow": "2c2b3a", "Ink": "424556",
    "DeepV": "63507e", "Violet": "81709a", "Lilac": "a096d2", "PaleL": "cbc3ea",
    "White": "f4f2fa", "SkinS": "a8807e", "Skin": "c9a3a0", "Rust": "8a3a3a",
}
C = {k: tuple(int(v[i:i + 2], 16) for i in (0, 2, 4)) + (255,) for k, v in HEX.items()}
W = H = 64
GROUND = 63


def rnd(v):
    return int(math.floor(v + 0.5))


def add(a, b):
    return (a[0] + b[0], a[1] + b[1])


# ============================================================ v8 rest geometry
TAIL_ROWS = [(26, 19, 3), (25, 20, 4), (24, 21, 4), (23, 22, 4), (22, 23, 3),
             (21, 24, 3), (20, 25, 3), (20, 26, 2), (19, 27, 2), (19, 28, 2), (20, 29, 1)]
TAIL_PIVOT = (27.5, 19.5)
FARSLEEVE = [(34, 24), (36, 25), (37, 29), (38, 33), (39, 36), (39, 37), (37, 37), (36, 33), (35, 29)]
FLAP2 = [(26, 41), (23, 45), (20, 49), (17, 53), (15, 56), (17, 57), (20, 56), (23, 53), (26, 49), (27, 45)]
FLAP = [(25, 33), (24, 38), (22, 42), (19, 46), (16, 50), (15, 52), (16, 54), (19, 53), (22, 50),
        (25, 46), (27, 41), (27, 35)]
FLAP_PIVOT = (26.5, 36.0)
FLAP2_PIVOT = (26.5, 42.0)
LEG_FAR = [(32, 39), (36, 39), (39, 43), (41, 47), (40, 50), (39, 52), (39, 57), (36, 57), (36, 52),
           (36, 49), (34, 45), (32, 43)]
LEG_NEAR = [(28, 39), (32, 39), (31, 44), (29, 49), (28, 53), (27, 57), (24, 57), (24, 53), (25, 49),
            (26, 44)]
COAT = [(28, 23), (26, 24), (26, 29), (27, 34), (27, 38), (36, 38), (36, 34), (36, 28), (35, 24), (34, 23)]
SHIRT = [(32, 24), (35, 24), (34, 29)]
PANEL_NEAR = [(25, 39), (24, 44), (24, 48), (25, 51), (28, 51), (30, 47), (31, 42), (31, 39)]
PANEL_FAR = [(34, 39), (37, 39), (38, 42), (37, 45), (35, 46), (34, 43)]
PANEL_NEAR_TOP = [(25, 39), (24, 44), (24, 48), (25, 51), (27, 51), (28, 47), (29, 42), (29, 39)]
NEARSLEEVE = [(29, 23), (26, 23), (24, 25), (23, 28), (22, 32), (21, 35), (20, 37), (22, 37), (23, 34),
              (24, 31), (25, 28), (27, 26)]
HAIR = [(30, 13), (28, 14), (27, 16), (27, 19), (28, 21), (30, 22), (33, 22), (35, 21), (36, 18), (35, 14),
        (33, 13)]
FACE = [(32, 18), (36, 18), (36, 21), (35, 22), (32, 22)]


def blade_points():
    pts, x, y = [], 22, 40
    while y <= 56:
        pts.append((x, y))
        if (y - 40) % 4 != 3:
            x += 1
        y += 1
    return pts


BLADE = blade_points()

# ============================================================ shading tables (v8)
BASE = {"tail": "Ink", "hair": "Ink", "legNear": "Ink", "legFar": "Ink",
        "bootNear": "Ink", "bootFar": "Ink", "wrapNear": "DeepV", "wrapFar": "DeepV",
        "shirt": "Ink", "coat": "Violet", "flap": "Violet", "flap2": "DeepV",
        "nearsleeve": "Violet", "farsleeve": "DeepV", "skin": "Skin", "skins": "SkinS",
        "sole": "Shadow", "sash": "Shadow", "hilt": "Ink", "guard": "Ink",
        "tassel": "Rust", "blade": "White", "bladeedge": "PaleL"}
LIGHT = {"Ink": "DeepV", "Violet": "Lilac", "DeepV": "Violet"}
DARK = {"Violet": "DeepV"}
SELF_LIT = {"legNear", "bootNear", "nearsleeve", "flap", "coat"}
IGNORE = {"skin", "skins", "hilt", "tassel", "guard", "blade", "bladeedge", "sash", "shirt"}


class Canvas:
    def __init__(self):
        self.R = [[None] * W for _ in range(H)]

    def mask(self, pts):
        m = Image.new("1", (W, H), 0)
        ImageDraw.Draw(m).polygon([(rnd(x), rnd(y)) for x, y in pts], fill=1, outline=1)
        return m

    def poly(self, name, pts):
        m = self.mask(pts)
        for y in range(H):
            for x in range(W):
                if m.getpixel((x, y)):
                    self.R[y][x] = name

    def px(self, name, pts):
        for x, y in pts:
            x, y = rnd(x), rnd(y)
            if 0 <= x < W and 0 <= y < H:
                self.R[y][x] = name

    def rect(self, name, x0, y0, x1, y1):
        self.px(name, [(x, y) for y in range(rnd(y0), rnd(y1) + 1) for x in range(rnd(x0), rnd(x1) + 1)])

    def at(self, x, y):
        return self.R[y][x] if 0 <= x < W and 0 <= y < H else None


# ============================================================ transforms
def torso_offset(y, sh, hp):
    """Lean / breathing: hips (y >= 39) move by hp, shoulders (y <= 23) by sh, linear between."""
    t = min(1.0, max(0.0, (39 - y) / 16.0))
    return (hp[0] + t * (sh[0] - hp[0]), hp[1] + t * (sh[1] - hp[1]))


def torso(pts, sh, hp):
    out = []
    for x, y in pts:
        o = torso_offset(y, sh, hp)
        out.append((x + o[0], y + o[1]))
    return out


def shift(pts, o):
    return [(x + o[0], y + o[1]) for x, y in pts]


def cloth(pts, pivot, angle, wave=0.0, phase=0.0, wavelength=10.0, reach=18.0):
    """Rotates cloth around its attach point (positive angle lifts a tail hanging down-left
    toward the horizontal) and adds a travelling wave that grows toward the tip."""
    a = math.radians(angle)
    c, s = math.cos(a), math.sin(a)
    out = []
    for x, y in pts:
        vx, vy = x - pivot[0], y - pivot[1]
        d = math.hypot(vx, vy)
        rx, ry = vx * c - vy * s, vx * s + vy * c
        if wave and d > 0:
            k = min(1.0, d / reach) * wave * math.sin(phase + d / wavelength * 2 * math.pi)
            nx, ny = -ry / d, rx / d
            rx, ry = rx + nx * k, ry + ny * k
        out.append((pivot[0] + rx, pivot[1] + ry))
    return out


def panel(pts, sway, lift):
    """Lower coat panels hang from y=39; the hem swings back (sway < 0) or rises (lift < 0)."""
    out = []
    for x, y in pts:
        t = max(0.0, (y - 39) / 12.0)
        out.append((x + sway * t, y + lift * t))
    return out


def tail_outline():
    left = [(x, y) for x, y, t in TAIL_ROWS]
    right = [(x + t - 1, y) for x, y, t in reversed(TAIL_ROWS)]
    return left + right


# ============================================================ legs (two-bone IK)
L_THIGH, L_SHIN = 9.0, 9.0
FOOT_SIDE = {"wrap": [(0, 0), (3, 0), (3, 1), (0, 1)],
             "boot": [(0, 2), (3, 2), (4, 3), (6, 4), (6, 5), (-1, 5), (-1, 3)],
             "sole": [(-1, 6), (6, 6)]}
FOOT_FRONT = {"wrap": [(0, 0), (3, 0), (3, 1), (0, 1)],
              "boot": [(0, 2), (3, 2), (4, 3), (4, 5), (-1, 5), (-1, 3)],
              "sole": [(-1, 6), (4, 6)]}
ANKLE_LOCAL = (1.5, 0.0)


def knee_ik(hip, ankle):
    dx, dy = ankle[0] - hip[0], ankle[1] - hip[1]
    d = math.hypot(dx, dy)
    d = min(max(d, abs(L_THIGH - L_SHIN) + 0.5), L_THIGH + L_SHIN - 0.01)
    ux, uy = dx / max(1e-6, math.hypot(dx, dy)), dy / max(1e-6, math.hypot(dx, dy))
    a = (L_THIGH ** 2 - L_SHIN ** 2 + d * d) / (2 * d)
    h = math.sqrt(max(0.0, L_THIGH ** 2 - a * a))
    px, py = hip[0] + ux * a, hip[1] + uy * a
    k1 = (px - uy * h, py + ux * h)
    k2 = (px + uy * h, py - ux * h)
    knee = k1 if k1[0] >= k2[0] else k2          # knees always bend toward the facing side
    end = (hip[0] + ux * d, hip[1] + uy * d)     # ankle actually reached
    return knee, end


def segment(p0, p1, w0, w1):
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    d = max(1e-6, math.hypot(dx, dy))
    nx, ny = -dy / d, dx / d
    return [(p0[0] + nx * w0 / 2, p0[1] + ny * w0 / 2), (p1[0] + nx * w1 / 2, p1[1] + ny * w1 / 2),
            (p1[0] - nx * w1 / 2, p1[1] - ny * w1 / 2), (p0[0] - nx * w0 / 2, p0[1] - ny * w0 / 2)]


def foot_points(tpl, ankle, angle):
    a = math.radians(angle)
    c, s = math.cos(a), math.sin(a)
    out = {}
    for k, pts in tpl.items():
        q = []
        for x, y in pts:
            vx, vy = x - ANKLE_LOCAL[0], y - ANKLE_LOCAL[1]
            q.append((ankle[0] + vx * c - vy * s, ankle[1] + vx * s + vy * c))
        out[k] = q
    return out


def foot_bottom(tpl, ankle, angle):
    pts = foot_points(tpl, ankle, angle)
    keys = ["boot", "sole"] if abs(angle) < 8 else ["boot"]
    return max(rnd(y) for k in keys for _, y in pts[k])


def draw_leg(cv, side, hip, ankle, angle=0.0, grounded=False, front=False):
    """side: 'Near' or 'Far'. ankle = centre of the ankle wrap's top edge."""
    tpl = FOOT_FRONT if front else FOOT_SIDE
    if grounded:                                   # sole on the bottom row
        ankle = (ankle[0], ankle[1] + GROUND - foot_bottom(tpl, ankle, angle))
    knee, end = knee_ik(hip, ankle)
    if grounded and math.hypot(end[0] - ankle[0], end[1] - ankle[1]) > 0.75:
        raise ValueError(f"{side} leg cannot reach the ground: hip {hip} ankle {ankle}")
    ankle = end
    leg = "leg" + side
    cv.rect(leg, hip[0] - 2, hip[1] - 2, hip[0] + 2, hip[1])       # tuck under the sash
    cv.poly(leg, segment(hip, knee, 5, 4))
    cv.poly(leg, segment(knee, ankle, 4, 4))
    cv.poly(leg, [(knee[0] - 2, knee[1] - 1), (knee[0] + 2, knee[1] - 1),
                  (knee[0] + 2, knee[1] + 1), (knee[0] - 2, knee[1] + 1)])
    fp = foot_points(tpl, ankle, angle)
    cv.poly("wrap" + side, fp["wrap"])
    cv.poly("boot" + side, fp["boot"])
    if abs(angle) < 8:
        cv.poly("sole", [fp["sole"][0], fp["sole"][1], fp["sole"][1], fp["sole"][0]])


# ============================================================ frame
REST = {}


def draw(p=REST):
    cv = Canvas()
    sh = p.get("sh", (0, 0))
    hp = p.get("hp", (0, 0))
    hd = add(sh, p.get("hd", (0, 0)))
    arm = add(sh, p.get("arm", (0, 0)))
    farm = add(sh, p.get("farm", (0, 0)))
    waist = torso_offset(36, sh, hp)
    legs = p.get("legs")
    sway, lift = p.get("panel", (0, 0))

    # ---- far side
    tail = p.get("tail")
    if tail is None:
        tsway = p.get("tail_sway", 0)
        for x, y, t in TAIL_ROWS:
            dx = rnd(tsway * (y - 19) / 10.0)
            cv.px("tail", [(x + dx + i + hd[0], y + hd[1]) for i in range(t)])
    else:
        ang, wave, ph = tail
        cv.poly("tail", shift(cloth(tail_outline(), TAIL_PIVOT, ang, wave, ph, 8.0, 10.0), hd))

    cv.poly("farsleeve", shift(FARSLEEVE, farm))
    cv.rect("skins", 38 + farm[0], 38 + farm[1], 39 + farm[0], 39 + farm[1])

    f2 = p.get("flap2", (0, 0, 0))
    f1 = p.get("flap", (0, 0, 0))
    cv.poly("flap2", shift(cloth(FLAP2, FLAP2_PIVOT, *f2), waist))
    cv.poly("flap", shift(cloth(FLAP, FLAP_PIVOT, *f1), waist))

    if legs is None:
        cv.poly("legFar", shift(LEG_FAR, hp))
        cv.rect("wrapFar", 36 + hp[0], 57 + hp[1], 39 + hp[0], 58 + hp[1])
        cv.poly("bootFar", shift([(36, 59), (39, 59), (40, 60), (42, 61), (42, 62), (35, 62), (35, 60)], hp))
        cv.rect("sole", 35 + hp[0], 63 + hp[1], 42 + hp[0], 63 + hp[1])
    else:
        draw_leg(cv, "Far", (34 + hp[0], 40 + hp[1]), *legs["far"])

    # ---- body
    cv.poly("coat", torso(COAT, sh, hp))
    cv.poly("shirt", torso(SHIRT, sh, hp))
    cv.px("sash", torso([(x, y) for y in (37, 38) for x in range(27, 37)], sh, hp))
    cv.px("sash", torso([(24, 39), (23, 40)], sh, hp))
    cv.poly("coat", shift(panel(PANEL_NEAR, sway, lift), hp))
    cv.poly("coat", shift(panel(PANEL_FAR, sway, lift), hp))

    if legs is None:
        cv.poly("legNear", shift(LEG_NEAR, hp))
        cv.rect("wrapNear", 24 + hp[0], 57 + hp[1], 27 + hp[0], 58 + hp[1])
        cv.poly("bootNear", shift([(24, 59), (27, 59), (28, 60), (28, 62), (23, 62), (23, 60)], hp))
        cv.rect("sole", 23 + hp[0], 63 + hp[1], 28 + hp[0], 63 + hp[1])
    else:
        draw_leg(cv, "Near", (30 + hp[0], 40 + hp[1]), *legs["near"])
    cv.poly("coat", shift(panel(PANEL_NEAR_TOP, sway, lift), hp))

    # ---- near arm + sword
    cv.poly("nearsleeve", shift(NEARSLEEVE, arm))
    cv.rect("skin", 20 + arm[0], 38 + arm[1], 21 + arm[0], 39 + arm[1])
    cv.px("hilt", shift([(19, 37), (18, 36)], arm))
    cv.px("tassel", shift([(18, 37), (18, 38), (19, 39)], arm))
    cv.px("guard", shift([(22, 39), (21, 40)], arm))
    cv.px("blade", shift(BLADE, arm))
    cv.px("bladeedge", shift([(bx, by - 1) for bx, by in BLADE[2:-2]], arm))

    # ---- head
    cv.poly("hair", shift(HAIR, hd))
    cv.poly("skin", shift(FACE, hd))
    cv.rect("skins", 31 + hd[0], 22 + hd[1], 33 + hd[0], 23 + hd[1])
    cv.px("hair", shift([(32, 18), (33, 18), (31, 19), (32, 19), (31, 20), (36, 17)], hd))
    cv.px("skins", shift([(34, 19), (35, 19)], hd))
    cv.px("skins", shift([(32, 21), (32, 22), (33, 22)], hd))

    img = shade(cv, sh)

    # ---- folds (>= 2 px Deep violet blocks), carried by the same transforms
    def fold(region, cols, transform):
        m = Image.new("1", (W, H), 0)
        d = ImageDraw.Draw(m)
        for col in cols:
            pts = [(rnd(x), rnd(y)) for x, y in transform(col)]
            if len(pts) > 1:
                d.line(pts, fill=1, width=1)
            else:
                d.point(pts, fill=1)
        for y in range(H):
            for x in range(W):
                if m.getpixel((x, y)) and cv.R[y][x] == region:
                    img.putpixel((x, y), C["DeepV"])

    fold("coat", [[(x, y) for y in range(25, 37)] for x in (35, 36)], lambda q: torso(q, sh, hp))
    fold("coat", [[(x, y) for y in range(28, 36)] for x in (29, 30)], lambda q: torso(q, sh, hp))
    fold("coat", [[(x, y) for y in range(41, 50)] for x in (26, 27)], lambda q: shift(panel(q, sway, lift), hp))
    fold("flap", [[(20 + (52 - y) // 3 + i, y) for y in range(38, 52)] for i in (0, 1)],
         lambda q: shift(cloth(q, FLAP_PIVOT, *f1), waist))
    return img


def shade(cv, sh):
    R = cv.R

    def other(x, y, r):
        o = cv.at(x, y)
        if o is None:
            return True
        return r in SELF_LIT and o != r and o not in IGNORE and not (r == "coat" and o == "coat")

    def empty(x, y):
        return cv.at(x, y) is None

    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    for y in range(H):
        for x in range(W):
            r = R[y][x]
            if r is None:
                continue
            col = BASE[r]
            lit = other(x, y - 1, r) if r == "tail" else (other(x - 1, y, r) or other(x, y - 1, r))
            shd = empty(x + 1, y) or empty(x, y + 1)
            if lit and col in LIGHT:
                col = LIGHT[col]
                if col == "Lilac" and y < 30 + sh[1] and empty(x - 1, y) and empty(x, y - 1):
                    col = "PaleL"
            elif shd and col in DARK:
                col = DARK[col]
            img.putpixel((x, y), C[col])
    return img


# ============================================================ poses
def idle_frames():
    # 6 frames at 8 fps: feet still; breathing 1 px; cloth and ponytail sway.
    breath = [0, 0, 1, 1, 1, 0]
    cloth_a = [0, 2, 4, 5, 3, 1]
    tail_s = [0, 0, -1, -1, 0, 0]
    panel_s = [0, 0, -1, -1, -1, 0]
    frames = []
    for i in range(6):
        if i == 0:
            frames.append(draw(REST))
            continue
        frames.append(draw({"sh": (0, breath[i]), "tail_sway": tail_s[i], "panel": (panel_s[i], 0),
                            "flap": (cloth_a[i], 0, 0), "flap2": (cloth_a[(i + 5) % 6], 0, 0)}))
    return frames


# Run leg cycle, one entry per phase: (ankle dx from hip, ankle y, foot angle, grounded).
RUN_LEG = [(7, 57, -10, True), (3, 57, 0, True), (-1, 57, 0, True), (-6, 57, 35, True),
           (-10, 52, 60, False), (-9, 47, 80, False), (-2, 49, 45, False), (6, 51, 5, False)]
RUN_BOB = [1, 2, 1, 0, 1, 2, 1, 0]


def run_frames():
    frames = []
    for i in range(8):
        bob = RUN_BOB[i]
        hp = (1, bob)
        sh = (3, bob)

        def leg(phase, hipx):
            dx, ay, ang, g = RUN_LEG[phase]
            return ((hipx + hp[0] + dx, ay + (0 if g else bob)), ang, g)

        swing = [1, 1, 0, -1, -1, -1, 0, 1][i]
        ph = i * math.pi / 2
        frames.append(draw({
            "sh": sh, "hp": hp, "hd": (0, 0),
            "arm": (-swing, 0), "farm": (swing, 0),
            "legs": {"near": leg(i, 30), "far": leg((i + 4) % 8, 34)},
            "panel": (-4 + (i % 2), -1),
            "flap": (34, 0.8, ph), "flap2": (20, 0.8, ph + 1.5),
            "tail": (38, 0.4, ph),
        }))
    return frames


def jump_rise_frames():
    out = []
    for i in range(2):
        out.append(draw({
            "sh": (1, 0), "hp": (0, 0), "arm": (0, 1),
            "legs": {"near": ((32 + i * 0, 50 - i), 25, False), "far": ((29, 56 - i), 45, False)},
            "panel": (-1, 0),
            "flap": (-8 + 3 * i, 0.8, i * math.pi), "flap2": (-6 + 3 * i, 0.8, i * math.pi + 1),
            "tail": (-12 + 4 * i, 0.5, i * math.pi),
        }))
    return out


def jump_apex_frames():
    return [draw({
        "sh": (1, 0), "hp": (0, 0), "arm": (0, -1), "farm": (0, -1),
        "legs": {"near": ((34, 50), 20, False), "far": ((31, 53), 35, False)},
        "panel": (-2, -2),
        "flap": (24, 0.6, 0.5), "flap2": (16, 0.6, 1.8),
        "tail": (25, 0.3, 0.5),
    })]


def jump_fall_frames():
    out = []
    for i in range(2):
        out.append(draw({
            "sh": (1, 0), "hp": (0, 0), "arm": (0, -1), "farm": (0, -2),
            "legs": {"near": ((34, 56 - i), 25, False), "far": ((28, 52), 50, False)},
            "panel": (-2, -3),
            "flap": (55 + 5 * i, 0.6, i * math.pi), "flap2": (42 + 5 * i, 0.6, i * math.pi + 1.4),
            "tail": (58 + 6 * i, 0.3, i * math.pi),
        }))
    return out


def land_frames():
    out = []
    for i, (hy, sy) in enumerate([(4, 5), (2, 2)]):
        out.append(draw({
            "sh": (1, sy), "hp": (0, hy), "arm": (0, 0),
            "legs": {"near": ((25.5, 57), 0, True, True), "far": ((37.5, 57), 0, True)},
            "panel": (0, 0),
            "flap": (-4 + 3 * i, 0.5, 0), "flap2": (-3 + 2 * i, 0.5, 1),
            "tail": (-8 + 6 * i, 0.4, 0),
        }))
    return out


ANIMS = [
    ("chr_disciple_idle_loop", idle_frames, True),
    ("chr_disciple_run", run_frames, True),
    ("chr_disciple_jump_rise", jump_rise_frames, False),
    ("chr_disciple_jump_apex", jump_apex_frames, False),
    ("chr_disciple_jump_fall", jump_fall_frames, False),
    ("chr_disciple_land", land_frames, True),
]


# ============================================================ checks + export
def palette_set():
    im = Image.open(PALETTE).convert("RGBA")
    b = im.tobytes()
    return {tuple(b[i:i + 3]) for i in range(0, len(b), 4) if b[i + 3] == 255}


def check(name, frames, grounded, pal):
    for i, f in enumerate(frames):
        b = f.tobytes()
        for j in range(0, len(b), 4):
            r, g, bl, a = b[j:j + 4]
            assert a in (0, 255), f"{name}[{i}]: semi-transparent pixel"
            assert a == 0 or (r, g, bl) in pal, f"{name}[{i}]: colour #{r:02x}{g:02x}{bl:02x} not in palette"
        bbox = f.getbbox()
        top = bbox[1]
        if grounded:
            assert bbox[3] == H, f"{name}[{i}]: feet not on the bottom row (bbox {bbox})"
        assert top >= 10, f"{name}[{i}]: head clipped/too high (top {top})"
        print(f"  {name}[{i}] bbox={bbox} height={H - top}")


def sheet(frames):
    s = Image.new("RGBA", (W * len(frames), H), (0, 0, 0, 0))
    for i, f in enumerate(frames):
        s.paste(f, (i * W, 0))
    return s


def contact(all_frames, path):
    k, gap, label_h = 4, 8, 0
    cols = max(len(f) for _, f in all_frames)
    cw, ch = W * k, H * k
    rows = len(all_frames) * 2
    out = Image.new("RGBA", (gap + cols * (cw + gap), gap + rows * (ch + gap)), (40, 40, 40, 255))
    d = ImageDraw.Draw(out)
    for r, (name, frames) in enumerate(all_frames):
        for c, f in enumerate(frames):
            for sub, bg in enumerate(((0xc5, 0xc9, 0xdb, 255), C["Void"])):
                cell = Image.new("RGBA", (W, H), bg)
                cell.alpha_composite(f)
                x0 = gap + c * (cw + gap)
                y0 = gap + (2 * r + sub) * (ch + gap)
                out.paste(cell.resize((cw, ch), Image.NEAREST), (x0, y0))
                # baseline marker: under the bottom pixel row
                d.line([(x0, y0 + ch), (x0 + cw - 1, y0 + ch)], fill=(224, 85, 74, 255), width=2)
    path.parent.mkdir(parents=True, exist_ok=True)
    out.save(path)


def main():
    out_dir = Path(sys.argv[1]) if len(sys.argv) > 1 else ART_DIR
    contact_path = Path(sys.argv[2]) if len(sys.argv) > 2 else CONTACT

    rest = draw(REST)
    approved = Image.open(APPROVED_IDLE).convert("RGBA")
    assert rest.tobytes() == approved.tobytes(), "rig at rest differs from approved v8 idle"
    print("rig at rest == approved v8 idle")

    pal = palette_set()
    all_frames = []
    out_dir.mkdir(parents=True, exist_ok=True)
    for name, fn, grounded in ANIMS:
        frames = fn()
        check(name, frames, grounded, pal)
        sheet(frames).save(out_dir / f"{name}.png")
        all_frames.append((name, frames))
    contact(all_frames, contact_path)
    print("ok")


if __name__ == "__main__":
    main()
