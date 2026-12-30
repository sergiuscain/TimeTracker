from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page(viewport={"width": 900, "height": 700})
    for n in range(1, 7):
        page.goto(f"http://localhost:8090/splash-logo{n}.html")
        page.wait_for_timeout(1200)
        page.screenshot(path=f"/workspace/splash/screenshots/splash-logo{n}-dark.png")
    browser.close()
print("done")
