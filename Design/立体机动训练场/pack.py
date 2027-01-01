"""Bundle the review prototype with the project's camp sprites. No game install required."""
from base64 import b64encode
from pathlib import Path
import json
import re

here = Path(__file__).resolve().parent
project = here.parents[1]
html = (here / "index.html").read_text(encoding="utf-8")
yard = (here / "yard.js").read_text(encoding="utf-8")
art = {}
for name in re.findall(r"'((?:Tilesheets|Buildings|Decorations)/\w+)'", yard):
    file = project / "content/Base/assets" / (name + ".png")
    art[name] = "data:image/png;base64," + b64encode(file.read_bytes()).decode("ascii")
assert art and "../../content/Base/assets/" in yard
yard = "const sprites=" + json.dumps(art) + ";\n" + yard.replace("'../../content/Base/assets/'+path+'.png'", "sprites[path]")
for name, code in [("yard.js", yard), ("flight.js", (here / "flight.js").read_text(encoding="utf-8"))]:
    html = html.replace(f'<script src="{name}"></script>', "<script>\n" + code + "\n</script>")
assert "../../content" not in html and "<script src" not in html
output = project / "dist/BeyondTheWalls-Flight.html"
output.parent.mkdir(exist_ok=True)
output.write_text(html, encoding="utf-8")
print(output)
