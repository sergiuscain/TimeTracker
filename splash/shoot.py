import os
from playwright.sync_api import sync_playwright

HERE = os.path.dirname(os.path.abspath(__file__))
URL = "file://" + os.path.join(HERE, "splash.html")
OUT = os.path.join(HERE, "shots")
os.makedirs(OUT, exist_ok=True)

W, H = 900, 640

with sync_playwright() as p:
    b = p.chromium.launch()
    pg = b.new_page(viewport={"width": W, "height": H})

    # --- animation frames (dark theme), freeze the intro 'rise' by waiting ---
    pg.goto(URL + "?theme=dark")
    pg.wait_for_timeout(1500)  # let intro finish
    n = 28
    step = 120  # ms between shots -> ~3.4s loop
    for i in range(n):
        pg.screenshot(path=f"{OUT}/f{i:02d}.png")
        pg.wait_for_timeout(step)

    # --- theme stills ---
    for t in ["dark", "ocean", "forest", "sunset", "light"]:
        pg.goto(URL + f"?theme={t}")
        pg.wait_for_timeout(2200)
        pg.screenshot(path=f"{OUT}/theme_{t}.png")

    b.close()
print("done")
