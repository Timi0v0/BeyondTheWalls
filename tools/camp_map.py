"""Build the playable spring camp from independent PNG tilesheets."""
from argparse import ArgumentParser
from random import Random
from xml.etree import ElementTree as ET

from PIL import Image

from camp_art import ASSETS


W, H, TILE = 36, 24, 16
BOARD = (22, 15, 4, 3)
WEST_BOARD = (12, 15, 4, 3)
TABLE = (11, 15, 6, 3)
KITCHEN = (21, 14, 6, 4)
MAP = ASSETS / "camp.tmx"


def blocked(x, y):
    if 4 <= x <= 5 and 12 <= y <= 14:
        return False
    bx, by, bw, bh = BOARD
    return (x < 6 or x >= 30 or y < 7 or (y >= 20 and not 17 <= x <= 19)
            or (y <= 10 and (x <= 16 or x >= 20))  # supply stacks and tents
            or (15 <= y <= 17 and 11 <= x <= 16)
            or (14 <= y <= 15 and 17 <= x <= 19)
            or (16 <= y <= 17 and (x <= 8 or x >= 27))  # boulders
            or (bx <= x < bx+bw and by <= y < by+bh))


def grass(x, y):
    return not (((x-18)/14)**2 + ((y-12.5)/4.7)**2 < 1
                or (y >= 13 and 17 <= x <= 20))


def build():
    doc = ET.Element("map", version="1.4", orientation="orthogonal", renderorder="right-down",
                     width=str(W), height=str(H), tilewidth="16", tileheight="16")
    props = ET.SubElement(doc, "properties")
    ET.SubElement(props, "property", name="Outdoors", value="T")
    ET.SubElement(props, "property", name="Warp",
                  value=" ".join(f"{x} 22 Mountain 25 30" for x in range(17, 20)))
    for key, bounds in (("Board",BOARD), ("WestBoard",WEST_BOARD), ("Table",TABLE),
                        ("Kitchen",KITCHEN), ("Guest",(25,12)), ("WestGuest",(11,12))):
        ET.SubElement(props, "property", name="BTW"+key, value=" ".join(map(str, bounds)))

    sheets = {}
    gid = 1
    for folder in ("Tilesheets", "Buildings", "Decorations"):
        for path in sorted((ASSETS / folder).glob("*.png")):
            with Image.open(path) as image:
                width, height = image.size
                if width % TILE or height % TILE:
                    raise ValueError(f"Not a 16px tilesheet: {path}")
                if path.stem == "Tent" and image.crop((0, 0, TILE, TILE)).getbbox():
                    raise ValueError("Reserve the empty upper-left tent tile for boundary collision")
            cols, rows = width//TILE, height//TILE
            sheet = ET.SubElement(doc, "tileset", firstgid=str(gid), name=path.stem,
                                  tilewidth="16", tileheight="16", tilecount=str(cols*rows),
                                  columns=str(cols))
            ET.SubElement(sheet, "image", source=path.relative_to(ASSETS).as_posix(),
                          width=str(width), height=str(height))
            if path.stem == "Campfire":
                # Each tile of the 3x2 fire advances through the same four frames.
                for base in (0, 1, 2, cols, cols+1, cols+2):
                    animation = ET.SubElement(ET.SubElement(sheet, "tile", id=str(base)), "animation")
                    for frame in range(4):
                        ET.SubElement(animation, "frame", tileid=str(base+3*frame), duration="160")
            sheets[path.stem] = (gid, cols, rows)
            gid += cols*rows

    # Multiple Back layers preserve transparent overlaps without flattening the art.
    stacks = [[] for _ in range(W*H)]
    buildings = [sheets["Tent"][0] if blocked(i % W, i // W) else 0 for i in range(W*H)]
    front = [0]*(W*H)

    def put(key, x, y, frame=0, size=None, layer=None):
        first, cols, rows = sheets[key]
        w, h = size or (cols, rows)
        sx, sy = frame*w % cols, frame*w//cols*h
        if sx+w > cols or sy+h > rows:
            raise ValueError(f"Invalid frame {key} {frame}")
        for dy in range(h):
            for dx in range(w):
                if not (0 <= x+dx < W and 0 <= y+dy < H):
                    continue
                pos = (y+dy)*W+x+dx
                tile = first+(sy+dy)*cols+sx+dx
                if layer is None:
                    stacks[pos].append(tile)
                else:
                    if layer is buildings and not buildings[pos]:
                        raise ValueError(f"{key} would block the path at {x+dx},{y+dy}")
                    layer[pos] = tile

    rng = Random(1927)
    for y in range(H):
        for x in range(W):
            mask = grass(x,y)+2*grass(x+1,y)+4*grass(x+1,y+1)+8*grass(x,y+1)
            if mask in (0, 15):
                put("Ground", x, y, (8 if mask else 0)+min(rng.randrange(8),rng.randrange(8)), (1,1))
                if mask and rng.randrange(7) == 0:
                    put("Meadow", x, y, rng.randrange(3), (1,1))
            else:
                put("Edges", x, y, mask, (1,1))

    # Extend the dirt path to the north opening without rerolling any existing decorations.
    for y in range(6, 9):
        for x in range(17, 20):
            stacks[y*W+x] = [sheets["Ground"][0]+(x+2*y)%4]

    for y in range(-5, H, 2):
        for x in range(-2, W, 2):
            if y <= -1 or x <= 2 or x >= 30 or (y >= 19 and (x <= 12 or x >= 20)):
                put("Trees", x, y, rng.choice([0,0,0,1,1,2]), (4,5))
    for x, y in ((6,5),(27,5),(6,16),(27,16)):
        put("Boulder", x, y)
    for x, y, kind in ((8,7,1),(16,6,2),(27,7,2),(9,16,2),
                       (10,17,1),(13,18,0),(26,17,1),(27,18,2)):
        put("Meadow", x, y, kind, (1,1))
    # West trail between the supply crates and boulders.
    for y in range(12, 15):
        for x in range(3, 8):
            stacks[y*W+x] = [sheets["Ground"][0]+(x+2*y)%4]
    for x, y, count in ((5,3,12), (4,19,6), (21,19,5)):
        for i in range(count):
            put("Fence", x+2*i, y)
        put("FenceEnd", x+2*count, y)
        if y == 19:
            # The top rail overlaps the walkable row just north of the fence.
            for col in range(x, x+2*count+1):
                pos = y*W+col
                front[pos] = stacks[pos].pop()
    for x in (9,20):
        put("Tent", x, 6, layer=buildings)
        put("Pennant", x+2, 4)
    for x, variant in ((6,0),(28,1)):
        put("Crate", x, 7)
        put("Crate", x+1 if x == 6 else x, 9)
        put("Bedrolls", x, 10, variant, (2,1))
    put("Table", *TABLE[:2], layer=buildings)
    put("Campfire", 17, 14, size=(3,2), layer=buildings)
    put("NoticeBoard", *BOARD[:2], size=BOARD[2:], layer=buildings)
    put("Sign", 20, 19, layer=front)

    def layer(name, cells):
        node = ET.SubElement(doc, "layer", name=name, width=str(W), height=str(H))
        csv = ET.SubElement(node, "data", encoding="csv")
        csv.text = "\n"+",\n".join(",".join(map(str,cells[i:i+W])) for i in range(0,W*H,W))+"\n"

    for i in range(max(map(len, stacks))):
        layer("Back" if i == 0 else f"Back{i+1}", [s[i] if i < len(s) else 0 for s in stacks])
    layer("Buildings", buildings)
    layer("Front", front)
    layer("AlwaysFront", [0]*(W*H))
    ET.indent(doc)
    return '<?xml version="1.0" encoding="UTF-8"?>\n'+ET.tostring(doc, encoding="unicode")+"\n"


if __name__ == "__main__":
    cli = ArgumentParser(description=__doc__)
    cli.add_argument("--check", action="store_true")
    result = build()
    if cli.parse_args().check:
        if MAP.read_text(encoding="utf-8") != result:
            raise SystemExit("Regenerate camp.tmx with python tools/camp_map.py")
        print("Camp map verified")
    else:
        MAP.write_text(result, encoding="utf-8", newline="\n")
