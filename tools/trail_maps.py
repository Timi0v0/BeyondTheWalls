"""Build 48x32 xTile maps. Ranges are inclusive walkable floor spans per row.
The scene itself is drawn in World_Sorted. Tile 1 is the camp's transparent collision tile.
"""
from argparse import ArgumentParser
from pathlib import Path
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[1] / "content/Base/assets"
W, H = 48, 32
TUNNEL = [
    "", "", "", "", "", "22-26",
    "19-27", "17-27", "17-28", "17-29",
    "16-29", "13-29", "10-29", "5-29",
    "3-4 10-15 18-30", "2-4 10-14 18-30", "3-4 9-13 18-30",
    "4-13 17-30", "6-10 14-30", "7-9 15-31",
    "7-8 16-31", "16-31", "15-31", "14-31",
    "15-32", "15-32", "11-32", "10-13 16-32",
    "13-14 16-32", "16-30", "17-29", "",
]
BIRCH = [
    "", "", "", "", "", "", "39-41", "12-13 38-41", "10-13 38-41",
    "6-14 33-41", "8-42", "9-41", "9-35",
    "10-34", "10-20 22-25 27-38", "22-25", "22-25", "22-25", "22-25",
    "11-36", "11-35", "15-35", "15-38", "13-40",
    "12-40", "10-34 37-39", "11-27 31-37", "14-27 30-35",
    "15-27 30-31", "19-26", "20-26", "",
]


def build(name, rows, width=48, height=32, entry=(24,28)):
    W, H = width, height
    assert len(rows) == H
    floor = set()
    for y, row in enumerate(rows):
        for span in row.split():
            start, end = map(int, span.split("-"))
            assert 0 < start <= end < W - 1
            floor.update((x, y) for x in range(start, end + 1))
    todo, seen = [entry], set()
    while todo:
        x, y = todo.pop()
        if (x, y) not in floor or (x, y) in seen:
            continue
        seen.add((x, y))
        todo.extend([(x-1, y), (x+1, y), (x, y-1), (x, y+1)])
    assert seen == floor, (name, floor - seen)
    size = dict(width=str(W), height=str(H))
    tiles = dict(tilewidth="16", tileheight="16")
    doc = ET.Element("map", version="1.4", orientation="orthogonal", renderorder="right-down", **size, **tiles)
    props = ET.SubElement(doc, "properties")
    if name in ("Birch", "Training"):
        ET.SubElement(props, "property", name="Outdoors", value="T")
        ET.SubElement(props, "property", name="Light", value="12 20 4 23 9 4 25 9 4" if name == "Birch" else "15 6 4 7 11 4 22 11 4 15 14 4")
    else:
        ET.SubElement(props, "property", name="AmbientLight", value="36 44 64")
        ET.SubElement(props, "property", name="Light", value="9 9 4 28 7 4 29 11 4 30 16 4 31 20 4 32 25 4")
    ET.SubElement(props, "property", name="NoFurniture", value="T")
    sheet = ET.SubElement(doc, "tileset", firstgid="1", name="Boundary", tilecount="40", columns="8", **tiles)
    ET.SubElement(sheet, "image", source="Buildings/Tent.png", width="128", height="80")
    props = ET.SubElement(ET.SubElement(sheet, "tile", id="0"), "properties")
    if name == "Training":
        field = ET.SubElement(doc, "tileset", firstgid="41", name="Training", tilewidth="16",
                              tileheight="16", tilecount=str(W*H), columns=str(W))
        ET.SubElement(field, "image", source="Training.png", width=str(W*16), height=str(H*16))
    for k, v in [("NoSpawn", "All"), ("NoFurniture", "T"), ("Type", "Stone" if name == "Tunnel" else "Dirt")]:
        ET.SubElement(props, "property", name=k, value=v)
    for layer in ["Back", "Buildings", "Front", "AlwaysFront"]:
        node = ET.SubElement(doc, "layer", name=layer, **size)
        def cell(x, y):
            if name == "Training" and layer == "Back":
                return str(41 + y*W + x)
            return "1" if layer == "Back" or (layer == "Buildings" and (x, y) not in floor) else "0"
        ET.SubElement(node, "data", encoding="csv").text = "\n" + ",\n".join(
            ",".join(cell(x, y) for x in range(W)) for y in range(H)) + "\n"
    ET.indent(doc)
    return '<?xml version="1.0" encoding="UTF-8"?>\n' + ET.tostring(doc, encoding="unicode") + "\n"


if __name__ == "__main__":
    cli = ArgumentParser(description=__doc__)
    cli.add_argument("--check", action="store_true")
    args = cli.parse_args()
    # Walk around the tower footings; altitude and the three decks are handled by TrainingFlight.
    training = ([""]*6 + ["9-11 13-16 18-20", "9-20"] + ["3-26"]*3 +
                ["3-3 5-8 10-19 21-24 26-26", "3-26"] + ["4-25"]*2 + ["14-15"]*2 + [""])
    for name, grid in [("Tunnel", TUNNEL), ("Birch", BIRCH), ("Training", training)]:
        path = ROOT / (name + ".tmx")
        data = build(name, grid, 30, 18, (15,14)) if name == "Training" else build(name, grid)
        if args.check:
            if path.read_text(encoding="utf-8") != data:
                raise SystemExit(f"Regenerate {path} with python tools/trail_maps.py")
        else:
            path.write_text(data, encoding="utf-8", newline="\n")
        print(name, "connected")
