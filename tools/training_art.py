"""Export the training game's pixel scenery. Needs Playwright and Chromium for regeneration."""
from base64 import b64decode
from pathlib import Path
from runpy import run_path
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[1]
source = run_path(str(root / "Design/立体机动训练场/pack.py"))["output"]
target = root / "content/Base/assets"

with sync_playwright() as pw:
    browser = pw.chromium.launch(headless=True)
    page = browser.new_page()
    page.goto(source.as_uri())
    page.wait_for_function("prevTime > 0")
    art = page.evaluate("""() => {
        const result = {};
        c=ctx;
        c.drawImage(land,0,0);
        decks.forEach((d,i)=>platform(d,i,false,false,0));
        anchors.forEach(a=>tower(a,false,false,0));
        result.Training=canvas.toDataURL();
        canvas.width=24;canvas.height=72;
        tower({x:12,y:71,z:60},false,false,0);
        result.TrainingTower=canvas.toDataURL();
        return result;
    }""")
    for name, png in art.items():
        (target / (name + ".png")).write_bytes(b64decode(png.split(",")[1]))
    browser.close()
