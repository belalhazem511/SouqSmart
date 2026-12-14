"""Check the 16 extra products in each language and the search suggestions."""
import json
import os
from pathlib import Path
from playwright.sync_api import sync_playwright, expect

slugs = "socket strip breaker board wire network patch intercom reader audio downlight pendant track desk sconce flood".split()
messages = Path(__file__).resolve().parents[2] / "apps/storefront/messages"
with sync_playwright() as p:
    browser = p.chromium.launch(executable_path=os.getenv("CHROMIUM"))
    errors = []
    for lang, width in [("ar",390), ("en",1440)]:
        data = json.loads((messages / (lang+".json")).read_text())
        page = browser.new_page(viewport={"width":width,"height":880},reduced_motion="reduce")
        page.set_default_timeout(9000)
        page.on("pageerror",lambda e: errors.append(str(e)))
        base = "http://127.0.0.1:3000/" + lang
        for slug in slugs:
            response = page.goto(base+"/products/"+slug,wait_until="load")
            assert response.ok, slug
            expect(page.locator("h1").first).to_contain_text(data["Catalog"]["items"][slug]["title"])
            assert page.evaluate("document.documentElement.scrollWidth<=innerWidth+1"),slug
        page.goto(base+"/products",wait_until="networkidle")
        search=page.locator("#storefront-search")
        search.fill("VOL-201")
        page.locator('form[role=search] a[href$="/products/socket"]').click()
        page.wait_for_url("**/products/socket")
        page.wait_for_load_state("networkidle")
        search.fill(data["Catalog"]["items"]["intercom"]["title"])
        search.press("Enter")
        expect(page.locator('a[href$="/products/intercom"]').first).to_be_visible()
        print("PASS",lang,"16 products, SKU suggestion, localized full search",flush=True)
        page.close()
    assert not errors, errors
    browser.close()
