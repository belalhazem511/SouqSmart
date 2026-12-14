"""Run against pnpm preview in a fresh, temporary Chromium profile."""
import os
from playwright.sync_api import expect, sync_playwright


def visit(context, port, path):
    page = context.new_page()
    page.set_default_timeout(8000)
    page.goto(f"http://127.0.0.1:{port}{path}", wait_until="networkidle")
    return page


def test_departments(context):
    home = visit(context, 3000, "/en")
    arabic = visit(context, 3000, "/ar")
    admin = visit(context, 3001, "/en")
    admin.get_by_role("button", name="Departments", exact=True).click()
    panel = admin.get_by_role("dialog")
    panel.locator("[name=en]").fill("Test audio")
    panel.locator("[name=ar]").fill("تجربة الصوت")
    panel.locator("[name=audio]").check()
    panel.get_by_role("button", name="Add department").click()
    expect(home.locator("#categories button")).to_have_count(7)
    expect(arabic.locator("#categories")).to_contain_text("تجربة الصوت")
    home.reload(wait_until="networkidle")
    home.get_by_role("button", name="Test audio").click()
    expect(home.locator("#featured-products")).to_contain_text("Sonara")
    panel.get_by_role("button", name="Remove Test audio").click()
    panel.get_by_role("button", name="Confirm").click()
    expect(arabic.locator("#categories button")).to_have_count(6)
    print("Bilingual department add, filter, reload and removal passed", flush=True)


def test_records(page):
    rows = page.locator("main table tbody tr")
    expect(rows.first).to_be_visible()
    count = rows.count()
    search = page.locator("main label:has(input) input").last
    search.fill("no-matching-record-98765")
    expect(rows).to_have_count(0)
    page.get_by_role("button", name="Reset", exact=True).click()
    expect(rows).to_have_count(count)
    rows.first.get_by_role("button", name="View").click()
    expect(page.locator("main section[class*=detailPanel]")).to_be_visible()
    print("Search, reset and record details passed", page.url, flush=True)


if __name__ == "__main__":
    with sync_playwright() as playwright:
        browser = playwright.chromium.launch(executable_path=os.getenv("CHROMIUM"))
        profile = browser.new_context(viewport={"width": 1487, "height": 1058}, reduced_motion="reduce")
        test_departments(profile)
        test_records(visit(profile, 3001, "/en/refunds"))
        test_records(visit(profile, 3002, "/en/products"))
        browser.close()
