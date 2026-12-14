"""Local browser smoke test for V09. Requires running storefront and Playwright Chromium."""
import argparse
import os
from playwright.sync_api import sync_playwright

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--url",default="http://localhost:3000/en/quotations/new")
    args=parser.parse_args()
    with sync_playwright() as p:
        browser=p.chromium.launch(executable_path=os.getenv("CHROMIUM"))
        
        page=browser.new_page(viewport={"width":1487,"height":1058},device_scale_factor=1)
        page.set_default_timeout(5000)
        errors=[]
        page.on("pageerror",lambda e:errors.append(str(e)))
        page.goto(args.url,wait_until="networkidle")
        wizard=page.locator("main[data-quotation-step]")
        wizard.locator('button[aria-current="step"]').locator("..").locator("button").nth(2).click()
        assert wizard.get_attribute("data-quotation-step")=="devices"
        wizard.get_by_role("button",name="Switches +",exact=True).click()
        wizard.get_by_role("button",name="Switches +",exact=True).click()
        assert wizard.get_by_text("2 × 3 = 6 circuits",exact=True).is_visible()
        wizard.get_by_role("button",name="1 Gang",exact=False).click()
        assert wizard.get_by_text("2 × 1 = 2 circuits",exact=True).is_visible()
        wizard.get_by_role("button",name="Add Room",exact=True).click()
        wizard.get_by_role("button",name="Curtains +",exact=True).click()
        assert wizard.get_by_role("button",name="Room 5 (1)",exact=True).is_visible()
        wizard.get_by_role("button",name="Brands & Models",exact=False).click()
        assert wizard.get_attribute("data-quotation-step")=="brand"
        wizard.locator('input[name="preferred-brand"]').first.check()
        wizard.get_by_role("combobox",name="Optional: Budget").select_option("20000")
        wizard.get_by_role("button",name="Next",exact=True).click()
        assert wizard.get_attribute("data-quotation-step")=="company"
        wizard.get_by_role("button",name="Clear Filters",exact=True).click()
        wizard.locator('input[name="supplier"]').first.check()
        wizard.get_by_role("button",name="Next",exact=True).click()
        assert wizard.get_attribute("data-quotation-step")=="review"
        wizard.locator("nav button").nth(5).click()
        wizard.locator('input[type="text"]').first.fill("Sample Buyer")
        wizard.locator('input[type="tel"]').fill("01000000000")
        wizard.locator('input[type="email"]').fill("buyer@example.com")
        wizard.locator('input[type="checkbox"]').check()
        wizard.get_by_role("button",name="Submit Request").click()
        assert wizard.get_by_role("button",name="Print or save PDF").is_visible()
        page.emulate_media(media="print")
        assert len(page.pdf(format="A4"))>10000
        print("PASS: quote contact, consent, prepared preview and PDF rendering")
        assert not errors, errors
        print("PASS: devices, per-room counts, gang selection, brand, budget, supplier and review navigation")
        browser.close()

if __name__=="__main__":
    main()
