from playwright.sync_api import sync_playwright
with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page(viewport={"width": 2400, "height": 800})
    page.goto("http://localhost:8090/themes.html")
    page.wait_for_timeout(800)
    page.screenshot(path="/workspace/splash/screenshots/THEMES.png", full_page=True)
    browser.close()
print("done")
