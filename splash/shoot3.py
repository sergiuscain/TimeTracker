from playwright.sync_api import sync_playwright
with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page(viewport={"width": 1980, "height": 1700})
    page.goto("http://localhost:8090/compare.html")
    page.wait_for_timeout(1000)
    page.screenshot(path="/workspace/splash/screenshots/COMPARE.png", full_page=True)
    # также показать влияние тем на одном из вариантов
    for theme in ["light","ocean","forest","sunset"]:
        page.goto(f"http://localhost:8090/splash-logo1.html?theme={theme}")
        page.evaluate(f"document.body.dataset.theme='{theme}'")
        page.wait_for_timeout(600)
        page.screenshot(path=f"/workspace/splash/screenshots/splash-logo1-{theme}.png")
    browser.close()
print("done")
