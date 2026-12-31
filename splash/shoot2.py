import os, shutil
from playwright.sync_api import sync_playwright

HERE = os.path.dirname(os.path.abspath(__file__))
URL = "file://" + os.path.join(HERE, "v2.html")
OUT = os.path.join(HERE, "shots2")
os.makedirs(OUT, exist_ok=True)

W, H = 900, 640

with sync_playwright() as p:
    b = p.chromium.launch()
    pg = b.new_page(viewport={"width": W, "height": H})

    # --- animation frames (dark theme) ---
    pg.goto(URL + "?theme=dark")
    pg.wait_for_timeout(1600)          # intro rise finished
    n = 30
    step = 130                         # ~3.9s covered
    for i in range(n):
        pg.screenshot(path=f"{OUT}/f{i:02d}.png")
        pg.wait_for_timeout(step)

    # --- theme stills ---
    for t in ["dark", "ocean", "forest", "sunset", "light"]:
        pg.goto(URL + f"?theme={t}")
        pg.wait_for_timeout(2400)
        pg.screenshot(path=f"{OUT}/theme_{t}.png")

    b.close()

# --- build gif + contact sheet ---
from PIL import Image, ImageDraw, ImageFont

frames = [Image.open(f"{OUT}/f{i:02d}.png").resize((560, 400)) for i in range(n)]
frames[0].save(f"{OUT}/animation.gif", save_all=True, append_images=frames[1:],
               duration=step, loop=0, optimize=True)

# filmstrip 2 rows x 5 of key frames
idx = [0, 3, 6, 9, 12, 15, 18, 21, 24, 27]
tw, th = 300, 213
sheet = Image.new("RGB", (tw*5, th*2), (8, 8, 12))
d = ImageDraw.Draw(sheet)
for k, fi in enumerate(idx):
    im = Image.open(f"{OUT}/f{fi:02d}.png").resize((tw, th))
    x, y = (k % 5) * tw, (k // 5) * th
    sheet.paste(im, (x, y))
    d.text((x + 8, y + 6), f"t={fi*step}ms", fill=(255, 255, 255))
sheet.save(f"{OUT}/filmstrip.png")

# themes side by side
names = ["dark", "ocean", "forest", "sunset", "light"]
tw2, th2 = 360, 256
ts = Image.new("RGB", (tw2*5, th2 + 30), (8, 8, 12))
d2 = ImageDraw.Draw(ts)
for k, t in enumerate(names):
    im = Image.open(f"{OUT}/theme_{t}.png").resize((tw2, th2))
    ts.paste(im, (k*tw2, 30))
    d2.text((k*tw2 + 10, 8), t, fill=(255, 255, 255))
ts.save(f"{OUT}/themes.png")

print("done", os.listdir(OUT))
