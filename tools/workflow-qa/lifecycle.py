"""Exercise a customer journey against pnpm preview. Uses a fresh browser."""
import os
import re
from playwright.sync_api import sync_playwright, expect

with sync_playwright() as p:
    browser = p.chromium.launch(executable_path=os.getenv("CHROMIUM"))
    page = browser.new_context(viewport={"width":1440,"height":960}).new_page()
    page.set_default_timeout(6000)
    errors = []
    page.on("pageerror", lambda e: errors.append(str(e)))
    base = "http://127.0.0.1:3000/en"
    page.goto(base, wait_until="networkidle")
    def button(name):
        return page.get_by_role("button", name=name, exact=True)
    def save():
        page.locator('main form button[type=submit]').click()
    button("Save product").first.click()
    button("Add to Cart").first.click()
    page.locator("header a[href$='/cart']").first.click()
    button("Increase quantity").first.click()
    expect(page.locator("output").first).to_have_text("2")
    page.reload(wait_until="networkidle")
    expect(page.locator("output").first).to_have_text("2")
    expect(page.locator("main:visible")).to_contain_text("2,900")
    page.locator("a[href*='/checkout?']").first.click()
    button("Prepare checkout preview").click()
    expect(page.locator('main [role=alert]').first).to_be_visible()
    for field,value in [("name","Sample Buyer"),("tel","01000000000"),("email","buyer@example.com")]:
        page.locator(f'input[autocomplete="{field}"]').fill(value)
    save()
    page.locator('input[autocomplete="address-level2"]').fill("Cairo")
    page.locator('input[autocomplete="street-address"]').fill("10 Example Road")
    save()
    save()
    button("Prepare checkout preview").click()
    expect(page.get_by_text(re.compile("Delivery details for Sample Buyer"))).to_be_visible()
    expect(page.locator("main:visible")).to_contain_text("2,900")
    expect(page.locator("main:visible")).to_contain_text("2 items")
    def portal(port,path):
        tab=page.context.new_page()
        tab.on("pageerror", lambda e: errors.append(str(e)))
        tab.goto(f"http://127.0.0.1:{port}/en/{path}",wait_until="networkidle")
        return tab
    def action(tab,label):
        tab.locator(".ss-orders").get_by_role("button",name=label,exact=True).click(timeout=8000)
    def capture(tab,name):
        if os.getenv("CAPTURES"):
            tab.screenshot(path=os.path.join(os.environ["CAPTURES"],name+".png"))
    seller=portal(3002,"shipments")
    admin=portal(3001,"refunds")
    capture(page,"checkout")
    button("Place demo order").click()
    expect(page.locator(".ss-orders")).to_contain_text("Placed")
    assert "Sample Buyer" not in page.evaluate('localStorage.getItem("souqsmart.demo.orders.v1")')
    action(seller,"Dispatch")
    expect(page.locator(".ss-orders [aria-current]")).to_have_text("Shipped")
    capture(seller,"shipping")
    action(seller,"Confirm delivery")
    action(page,"Request return")
    seller.goto("http://127.0.0.1:3002/en/returns",wait_until="networkidle")
    action(seller,"Receive return")
    action(admin,"Simulate refund")
    expect(page.locator(".ss-orders [aria-current]")).to_have_text("Refunded")
    page.reload(wait_until="networkidle")
    expect(page.locator(".ss-orders [aria-current]")).to_have_text("Refunded")
    capture(page,"refunded")
    capture(admin,"refunddemo")
    print("PASS order, dispatch, delivery, return, receipt, simulated refund and reload",flush=True)
    page.goto(base+"/auth/login",wait_until="networkidle")
    button("Lights off").click()
    button("Lights on").click()
    page.locator('input[type=email]').fill("buyer@example.com")
    page.locator('input[type=password]').fill("Sample-Buyer-123")
    button("Sign In").click()
    button("Sign out of demo").click(timeout=10000)
    page.wait_for_url("**/auth/login")
    print("PASS demo login, light and sign out",flush=True)
    page.goto(base,wait_until="networkidle")
    page.locator("#categories").get_by_role("button",name="Electrical").click()
    expect(page.locator("#featured-products")).to_contain_text("Voltline")
    page.locator("#categories a").last.click()
    expect(page.locator("body")).to_contain_text("Insulated wire coil")
    page.goto(base+"/companies",wait_until="networkidle")
    page.locator("main input[type=search]").fill("Voltline")
    expect(page.locator("main article")).to_have_count(1)
    print("PASS department selection and company search",flush=True)
    assert not errors,errors
    browser.close()
