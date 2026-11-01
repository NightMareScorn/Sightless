"""ART-02: Disciple idle sample frame (64x64), drawn against design/art/art-bible.md §5.

Source of Assets/_Project/Art/Characters/Disciple/chr_disciple_idle.png (approved v8,
2026-11-01). The PNG is an export of this script; do not hand-edit the PNG (art bible §8).

Pose: facing right, torso turned ~35-40 deg toward the viewer (Dead Cells idle
reference). The sword is in the Disciple's RIGHT hand, the near arm on the
screen-left side; blade held low, pointing down and forward across the body.
The left arm hangs on the far side, mostly behind the torso. Near leg almost
straight with the foot seen front-on; far leg L-shaped (thigh down-forward, shin
vertical, foot pointing forward). Trousers slightly baggy, bound at the ankles.
Colours come only from Assets/_Project/Art/palette.png.

Usage: python tools/art/draw_disciple_idle.py <out_dir>
Writes chr_disciple_idle.png and disciple_idle_v8_preview.png into <out_dir>.
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw

HEX = {
    "Void": "0b0a12", "Shadow": "2c2b3a", "Ink": "424556",
    "DeepV": "63507e", "Violet": "81709a", "Lilac": "a096d2", "PaleL": "cbc3ea",
    "White": "f4f2fa", "SkinS": "a8807e", "Skin": "c9a3a0", "Rust": "8a3a3a",
}
C = {k: tuple(int(v[i:i + 2], 16) for i in (0, 2, 4)) + (255,) for k, v in HEX.items()}
W = H = 64
R = [[None] * W for _ in range(H)]


def poly(name, pts):
    m = Image.new("1", (W, H), 0)
    ImageDraw.Draw(m).polygon(pts, fill=1, outline=1)
    for y in range(H):
        for x in range(W):
            if m.getpixel((x, y)):
                R[y][x] = name


def px(name, pts):
    for x, y in pts:
        if 0 <= x < W and 0 <= y < H:
            R[y][x] = name


def rect(name, x0, y0, x1, y1):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            R[y][x] = name


# ============================================================ far side (back)
# Ponytail from the back of the head, thick root, curling down-left.
for x, y, t in [(26, 19, 3), (25, 20, 4), (24, 21, 4), (23, 22, 4), (22, 23, 3),
                (21, 24, 3), (20, 25, 3), (20, 26, 2), (19, 27, 2), (19, 28, 2), (20, 29, 1)]:
    for dx in range(t):
        R[y][x + dx] = "tail"

# Far (left) arm: hangs on the screen-right side, partly behind the torso.
poly("farsleeve", [(34, 24), (36, 25), (37, 29), (38, 33), (39, 36), (39, 37), (37, 37), (36, 33), (35, 29)])
rect("skins", 38, 38, 39, 39)                      # far hand, in shade

# Back cloth layers flowing to the left behind the near leg.
poly("flap2", [(26, 41), (23, 45), (20, 49), (17, 53), (15, 56), (17, 57), (20, 56),
               (23, 53), (26, 49), (27, 45)])
poly("flap", [(25, 33), (24, 38), (22, 42), (19, 46), (16, 50), (15, 52), (16, 54),
              (19, 53), (22, 50), (25, 46), (27, 41), (27, 35)])

# Far leg (left leg, screen-right): L shape. Thigh down-forward, shin vertical,
# foot pointing forward (right).
poly("legFar", [(32, 39), (36, 39), (39, 43), (41, 47), (40, 50), (39, 52), (39, 57),
                (36, 57), (36, 52), (36, 49), (34, 45), (32, 43)])
rect("wrapFar", 36, 57, 39, 58)                    # ankle binding
poly("bootFar", [(36, 59), (39, 59), (40, 60), (42, 61), (42, 62), (35, 62), (35, 60)])
rect("sole", 35, 63, 42, 63)

# ============================================================ body
# Coat body: shoulders to the sash, then two panels open over the trousers.
poly("coat", [(28, 23), (26, 24), (26, 29), (27, 34), (27, 38), (36, 38), (36, 34),
              (36, 28), (35, 24), (34, 23)])
poly("shirt", [(32, 24), (35, 24), (34, 29)])                  # V-neck, shifted toward the facing side
rect("sash", 27, 37, 36, 38)
px("sash", [(24, 39), (23, 40)])                               # sash tail trailing back
# Lower coat panels (knee length on the near side, shorter on the far side).
poly("coat", [(25, 39), (24, 44), (24, 48), (25, 51), (28, 51), (30, 47), (31, 42), (31, 39)])
poly("coat", [(34, 39), (37, 39), (38, 42), (37, 45), (35, 46), (34, 43)])

# Near leg (right leg, screen-left): straight, splayed out to the left.
# Near leg (right leg, screen-left): almost straight, only slightly out.
poly("legNear", [(28, 39), (32, 39), (31, 44), (29, 49), (28, 53), (27, 57), (24, 57),
                 (24, 53), (25, 49), (26, 44)])
rect("wrapNear", 24, 57, 27, 58)
# Near foot seen front-on: toe toward the viewer, short and symmetric.
poly("bootNear", [(24, 59), (27, 59), (28, 60), (28, 62), (23, 62), (23, 60)])
rect("sole", 23, 63, 28, 63)
# The near coat panel overlaps the top of the near thigh.
poly("coat", [(25, 39), (24, 44), (24, 48), (25, 51), (27, 51), (28, 47), (29, 42), (29, 39)])

# ============================================================ near arm + sword
# Near (right) arm on the screen-left side, hanging away from the body.
poly("nearsleeve", [(29, 23), (26, 23), (24, 25), (23, 28), (22, 32), (21, 35), (20, 37),
                    (22, 37), (23, 34), (24, 31), (25, 28), (27, 26)])
rect("skin", 20, 38, 21, 39)                       # right hand gripping the hilt
px("hilt", [(19, 37), (18, 36)])                   # grip rises up-left behind the fist
px("tassel", [(18, 37), (18, 38), (19, 39)])       # Rust tassel from the pommel, touching the hand
px("guard", [(22, 39), (21, 40)])
blade = []
x, y = 22, 40
while y <= 56:
    blade.append((x, y))
    if (y - 40) % 4 != 3:                          # low, down and forward across the body
        x += 1
    y += 1
px("blade", blade)
px("bladeedge", [(bx, by - 1) for bx, by in blade[2:-2]])

# ============================================================ head
poly("hair", [(30, 13), (28, 14), (27, 16), (27, 19), (28, 21), (30, 22), (33, 22),
              (35, 21), (36, 18), (35, 14), (33, 13)])
poly("skin", [(32, 18), (36, 18), (36, 21), (35, 22), (32, 22)])
rect("skins", 31, 22, 33, 23)                      # neck
px("hair", [(32, 18), (33, 18), (31, 19), (32, 19), (31, 20), (36, 17)])  # bangs over the far eye
px("skins", [(34, 19), (35, 19)])                  # closed eye
px("skins", [(32, 21), (32, 22), (33, 22)])        # jaw shade

# ============================================================ shading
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


def other(x, y, r):
    if not (0 <= x < W and 0 <= y < H):
        return True
    o = R[y][x]
    if o is None:
        return True
    return r in SELF_LIT and o != r and o not in IGNORE and not (r == "coat" and o == "coat")


def empty(x, y):
    return not (0 <= x < W and 0 <= y < H) or R[y][x] is None


img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
for y in range(H):
    for x in range(W):
        r = R[y][x]
        if r is None:
            continue
        col = BASE[r]
        lit = other(x, y - 1, r) if r == "tail" else (other(x - 1, y, r) or other(x, y - 1, r))
        shade = empty(x + 1, y) or empty(x, y + 1)
        if lit and col in LIGHT:
            col = LIGHT[col]
            if col == "Lilac" and y < 30 and empty(x - 1, y) and empty(x, y - 1):
                col = "PaleL"
        elif shade and col in DARK:
            col = DARK[col]
        img.putpixel((x, y), C[col])

# Folds (>= 2 px wide Deep violet blocks): chest, near panel, main flap.
for y in range(25, 37):
    for x in (35, 36):
        if R[y][x] == "coat":
            img.putpixel((x, y), C["DeepV"])
for y in range(28, 36):
    for x in (29, 30):                             # fold under the near shoulder
        if R[y][x] == "coat":
            img.putpixel((x, y), C["DeepV"])
for y in range(41, 50):
    for x in (26, 27):
        if R[y][x] == "coat":
            img.putpixel((x, y), C["DeepV"])
for y in range(38, 52):
    for x in (20 + (52 - y) // 3, 21 + (52 - y) // 3):
        if R[y][x] == "flap":
            img.putpixel((x, y), C["DeepV"])

out = Path(sys.argv[1])
out.mkdir(parents=True, exist_ok=True)
img.save(out / "chr_disciple_idle.png")

s, gap = 10, 20
panels = []
for bg in ((0xc5, 0xc9, 0xdb, 255), C["Void"]):
    p = Image.new("RGBA", (W, H), bg)
    p.alpha_composite(img)
    panels.append(p.resize((W * s, H * s), Image.NEAREST))
# silhouette check (art bible §8 "3 mức đọc": solid fill)
sil = Image.new("RGBA", (W, H), C["Void"])
mask = img.split()[3]
sil.paste(Image.new("RGBA", (W, H), C["White"]), (0, 0), mask)
panels.append(sil.resize((W * s, H * s), Image.NEAREST))
prev = Image.new("RGBA", (3 * W * s + 4 * gap, H * s + 2 * gap), (40, 40, 40, 255))
for i, p in enumerate(panels):
    prev.paste(p, (gap + i * (W * s + gap), gap))
prev.save(out / "disciple_idle_v8_preview.png")
print("ok")
