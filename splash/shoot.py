from playwright.sync_api import sync_playwright

with sync_playwright() as p:
    browser = p.chromium.launch()
    page = browser.new_page(viewport={"width": 1280, "height": 950})
    page.goto("http://localhost:8090/logos.html")
    page.wait_for_timeout(1500)
    page.screenshot(path="/workspace/splash/screenshots/logos_overview.png", full_page=True)
    # отдельные карточки
    cards = page.query_selector_all(".card")
    for i, card in enumerate(cards, 1):
        card.screenshot(path=f"/workspace/splash/screenshots/logo-{i}.png")
    browser.close()
print("done")
