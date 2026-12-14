"""Interaction smoke test for a running storefront. Run after starting pnpm dev:storefront."""
import argparse
import os
from playwright.sync_api import sync_playwright

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--url", default="http://localhost:3000/en/quotations/new")
    args=parser.parse_args()
    with sync_playwright() as p:
        browser=p.chromium.launch(executable_path=os.getenv("CHROMIUM"))
        
        page=browser.new_page(viewport={"width":1487,"height":1058},device_scale_factor=1)
        page.set_default_timeout(5000)
        errors=[]
        page.on("pageerror",lambda e:errors.append(str(e)))
        page.goto(args.url,wait_until="networkidle")
        wizard=page.locator("main[data-quotation-step]")
        assert wizard.get_attribute("data-quotation-step")=="property"
        page.locator('input[name="propertyType"]').nth(1).check()
        page.locator('input[name="finishing"]').nth(1).check()
        page.get_by_role("button",name="Next",exact=True).click()
        assert wizard.get_attribute("data-quotation-step")=="rooms"
        rows=wizard.locator("tbody tr")
        initial=rows.count()
        page.get_by_role("button",name="Add Room",exact=True).click()
        assert rows.count()==initial+1
        page.get_by_role("button",name="Duplicate room",exact=True).last.click()
        assert rows.count()==initial+2
        page.get_by_role("button",name="Delete room",exact=True).last.click()
        assert rows.count()==initial+1
        page.get_by_role("button",name="Add one room",exact=True).first.click()
        assert rows.first.locator("output").inner_text()=="2"
        page.locator('button[aria-current="step"]').locator("..").locator("button").nth(3).click()
        assert wizard.get_attribute("data-quotation-step")=="installation"
        page.locator('input[name="scope"]').first.check()
        page.locator('input[name="neutral"]').first.check()
        wizard.locator('input[type="file"]').set_input_files({"name":"plan.pdf","mimeType":"application/pdf","buffer":b"test file"})
        assert wizard.get_by_text("plan.pdf",exact=True).is_visible()
        page.get_by_role("button",name="Remove file",exact=True).click()
        assert wizard.get_by_text("plan.pdf",exact=True).count()==0
        page.locator('button[aria-current="step"]').locator("..").locator("button").first.click()
        assert page.locator('input[name="propertyType"]').nth(1).is_checked()
        assert page.locator('input[name="finishing"]').nth(1).is_checked()
        assert not errors, errors
        print("PASS: quotation property, room management, installation and state retention")
        browser.close()
if __name__=="__main__":
    main()
