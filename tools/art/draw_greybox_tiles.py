"""ART-04: greybox tileset, 16 tiles of 32x32, for the movement test room.

Writes Assets/_Project/Art/Tiles/tile_greybox_autotile.png (128x128, 4x4 cells, no
padding) and a preview room built with the same neighbour rules as the Rule Tiles
made by Assets/_Project/Scripts/Editor/GreyboxRuleTileBuilder.cs:
production/qa/evidence/art-04-greybox-room.png.

Art bible §6/§8: flat tonal blocks, max 3 tones per tile, no dither, no outline;
walkable tops carry a 2 px band one step lighter. Tones: Shadow < Ink slate < Ash.
Light from top-left: top and left faces Ash, right and bottom faces Shadow.

Cell index (row-major from the top-left; Unity sprite name tile_greybox_autotile_<i>):
  0 outer TL    1 top         2 outer TR    3 inner TL (empty NW diagonal)
  4 left        5 fill        6 right       7 inner TR (empty NE)
  8 outer BL    9 bottom     10 outer BR   11 inner BL (empty SW)
 12 one-way L  13 one-way M  14 one-way R  15 inner BR (empty SE)
Cells 12-14 are a one-way plank (top 8 px only) for a separate tilemap with a
PlatformEffector2D (DEV-03 drop-through); they are not part of the solid Rule Tile.

Usage: python tools/art/draw_greybox_tiles.py [out_png] [preview_png]
"""
import sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/_Project/Art/Tiles/tile_greybox_autotile.png"
PREVIEW = ROOT / "production/qa/evidence/art-04-greybox-room.png"
PALETTE = ROOT / "Assets/_Project/Art/palette.png"

T = 32
B = 2  # band thickness
COL = {"Shadow": (0x2c, 0x2b, 0x3a, 255), "Ink": (0x42, 0x45, 0x56, 255), "Ash": (0x6b, 0x64, 0x70, 255)}
VOID = (0x0b, 0x0a, 0x12, 255)


def tile(top=False, bottom=False, left=False, right=False, corner=None):
    """Bands: top/left Ash, bottom/right Shadow. Horizontal bands win at outer corners;
    an inner corner is a 2x2 block coloured like the vertical face it continues."""
    im = Image.new("RGBA", (T, T), COL["Ink"])
    for y in range(T):
        for x in range(T):
            c = None
            if left and x < B:
                c = "Ash"
            if right and x >= T - B:
                c = "Shadow"
            if top and y < B:
                c = "Ash"
            if bottom and y >= T - B:
                c = "Shadow"
            if c:
                im.putpixel((x, y), COL[c])
    if corner:
        cx = 0 if "W" in corner else T - B
        cy = 0 if "N" in corner else T - B
        c = "Ash" if "W" in corner else "Shadow"
        for y in range(cy, cy + B):
            for x in range(cx, cx + B):
                im.putpixel((x, y), COL[c])
    return im


def plank(left=False, right=False):
    im = Image.new("RGBA", (T, T), (0, 0, 0, 0))
    for y in range(8):
        for x in range(T):
            c = "Ink"
            if left and x < B:
                c = "Ash"
            if right and x >= T - B:
                c = "Shadow"
            if y < B:
                c = "Ash"
            elif y >= 8 - B:
                c = "Shadow"
            im.putpixel((x, y), COL[c])
    return im


def tiles():
    return [
        tile(top=True, left=True), tile(top=True), tile(top=True, right=True), tile(corner="NW"),
        tile(left=True), tile(), tile(right=True), tile(corner="NE"),
        tile(bottom=True, left=True), tile(bottom=True), tile(bottom=True, right=True), tile(corner="SW"),
        plank(left=True), plank(), plank(right=True), tile(corner="SE"),
    ]


# Same rule order as GreyboxRuleTileBuilder.SOLID_RULES (first match wins).
# Each: (cell, {neighbour: must_be_solid}) with neighbours N E S W NE NW SE SW.
SOLID_RULES = [
    (0, {"N": False, "W": False}), (2, {"N": False, "E": False}), (1, {"N": False}),
    (8, {"S": False, "W": False}), (10, {"S": False, "E": False}), (9, {"S": False}),
    (4, {"W": False}), (6, {"E": False}),
    (3, {"NW": False}), (7, {"NE": False}), (11, {"SW": False}), (15, {"SE": False}),
]
DIRS = {"N": (0, -1), "S": (0, 1), "E": (1, 0), "W": (-1, 0),
        "NE": (1, -1), "NW": (-1, -1), "SE": (1, 1), "SW": (-1, 1)}

ROOM = [
    "####################",
    "#..................#",
    "#..................#",
    "#..................#",
    "#.......---........#",
    "#..............###.#",
    "#..............###.#",
    "#....###...........#",
    "#....###...........#",
    "#......#...........#",
    "###....#......------",
    "###................#",
    "####################",
    "####################",
]


def pick(grid, x, y):
    def solid(dx, dy):
        yy, xx = y + dy, x + dx
        if not (0 <= yy < len(grid) and 0 <= xx < len(grid[0])):
            return True  # outside the map counts as solid, like a closed room
        return grid[yy][xx] == "#"
    for cell, need in SOLID_RULES:
        if all(solid(*DIRS[d]) == v for d, v in need.items()):
            return cell
    return 5


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    prev = Path(sys.argv[2]) if len(sys.argv) > 2 else PREVIEW
    ts = tiles()
    pal = Image.open(PALETTE).convert("RGBA").tobytes()
    pal = {tuple(pal[i:i + 3]) for i in range(0, len(pal), 4) if pal[i + 3] == 255}
    sheet = Image.new("RGBA", (4 * T, 4 * T), (0, 0, 0, 0))
    for i, t in enumerate(ts):
        b = t.tobytes()
        tones = {b[j:j + 4] for j in range(0, len(b), 4) if b[j + 3] == 255}
        assert len(tones) <= 3, f"tile {i} uses {len(tones)} tones"
        assert all(tuple(c[:3]) in pal for c in tones), f"tile {i} colour not in palette"
        sheet.paste(t, ((i % 4) * T, (i // 4) * T))
    out.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out)

    gw, gh = len(ROOM[0]), len(ROOM)
    room = Image.new("RGBA", (gw * T, gh * T), VOID)
    for y in range(gh):
        for x in range(gw):
            ch = ROOM[y][x]
            if ch == "#":
                room.alpha_composite(ts[pick(ROOM, x, y)], (x * T, y * T))
            elif ch == "-":
                l = x == 0 or ROOM[y][x - 1] != "-"
                r = x == gw - 1 or ROOM[y][x + 1] != "-"
                room.alpha_composite(ts[12 if l else 14 if r else 13], (x * T, y * T))
    k = 2
    canvas = Image.new("RGBA", (room.width * k + sheet.width * 3 + 3 * 16 + 18, max(room.height * k, sheet.height * 3 + 18) + 32),
                       (40, 40, 40, 255))
    canvas.paste(room.resize((room.width * k, room.height * k), Image.NEAREST), (16, 16))
    s, g = 3, 6  # sheet cells on Void with gaps, so each tile's bands are visible
    for i, t in enumerate(ts):
        cell = Image.new("RGBA", (T, T), VOID)
        cell.alpha_composite(t)
        canvas.paste(cell.resize((T * s, T * s), Image.NEAREST),
                     (room.width * k + 32 + (i % 4) * (T * s + g), 16 + (i // 4) * (T * s + g)))
    prev.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(prev)
    print("ok")


if __name__ == "__main__":
    main()
