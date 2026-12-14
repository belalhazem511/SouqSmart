"""Check real WebGL state, product previews, language layout and image fallback."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright, expect

capture = os.getenv("SHOWROOM_CAPTURES")
def save(page,name):
    if capture: page.screenshot(path=str(Path(capture)/(name+".png")))

with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=os.getenv("CHROMIUM"),args=["--enable-unsafe-swiftshader"])
    errors=[]
    for lang,width in [("en",1440),("ar",390)]:
        page=browser.new_page(viewport={"width":width,"height":960},reduced_motion="reduce")
        page.set_default_timeout(12000)
        page.on("pageerror",lambda e:errors.append(str(e)))
        page.goto("http://127.0.0.1:3000/"+lang,wait_until="networkidle")
        canvas=page.locator("canvas").first
        expect(canvas).to_have_attribute("data-ready","true",timeout=12000)
        page.wait_for_timeout(700)
        save(page,"start"+lang)
        ys=[page.locator("#"+name).bounding_box()["y"] for name in ["brands","categories","featured-products"]]
        assert ys[0]<ys[1]<ys[2]
        if lang=="en":
            assert page.locator("#storefront-sidebar").bounding_box()["x"]<page.locator("#top").bounding_box()["x"]
        assert page.evaluate("document.documentElement.scrollWidth<=innerWidth")
        previous=canvas.screenshot()
        for key,slug in [("light","rgb-smart-bulb-10w"),("curtains","smart-curtain-motor"),("entry","smart-door-lock")]:
            toggle=page.locator(f'[data-device="{key}"]')
            toggle.click()
            expect(toggle).to_have_attribute("aria-pressed","false" if key=="light" else "true")
            expect(page.locator(f'#top > section:first-child a[href$="/{slug}"]')).to_be_visible()
            page.wait_for_timeout(550)
            changed=canvas.screenshot()
            assert changed!=previous,key
            previous=changed
            save(page,key+lang)
        box=canvas.bounding_box()
        page.mouse.move(box["x"]+box["width"]*.54,box["y"]+box["height"]*.55)
        page.mouse.down()
        page.mouse.move(box["x"]+box["width"]*.35,box["y"]+box["height"]*.55)
        page.mouse.up()
        page.wait_for_timeout(500)
        assert canvas.screenshot()!=previous
        print("PASS",lang,"villa, shopping links, rotation and section order",flush=True)
        buttons=page.locator('#featured-products button[aria-label*="3D"],#featured-products button[aria-label*="ثلاثي"]')
        expect(buttons).to_have_count(4)
        for i in range(4):
            buttons.nth(i).click()
            dialog=page.get_by_role("dialog")
            expect(dialog.locator('canvas')).to_have_attribute('data-ready','true',timeout=12000)
            page.wait_for_timeout(550)
            save(page,f"device{i}"+lang)
            pic=dialog.locator("canvas").screenshot()
            dialog.locator("button[aria-pressed]").click()
            page.wait_for_timeout(300)
            assert dialog.locator("canvas").screenshot()!=pic,(lang,i)
            save(page,f"active{i}"+lang)
            assert dialog.evaluate("e=>e.scrollWidth<=e.clientWidth+1")
            if i==0 and lang=="en":
                dialog.get_by_role("button",name="Add to Cart").click()
                expect(dialog.get_by_role("link",name="View cart")).to_be_visible()
            page.keyboard.press("Escape")
            expect(dialog).not_to_be_visible()
        if lang=="en":expect(page.locator('a[href="/en/cart"]').first).to_have_attribute('aria-label','Shopping cart (1)')
        print("PASS",lang,"four device views, dismissal",flush=True)
        page.close()
    fallback=browser.new_page()
    fallback.add_init_script("""const get=HTMLCanvasElement.prototype.getContext; HTMLCanvasElement.prototype.getContext=function(type,...args){return type.startsWith('webgl')?null:get.call(this,type,...args)}""")
    fallback.goto("http://127.0.0.1:3000/en",wait_until="networkidle")
    expect(fallback.get_by_text("Image preview")).to_be_visible()
    expect(fallback.get_by_role("link",name="Shop lighting")).to_be_visible()
    print("PASS image fallback")
    assert not errors,errors
    browser.close()
