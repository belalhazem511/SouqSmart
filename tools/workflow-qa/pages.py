"""Check public URLs in a local preview. Run after pnpm preview."""
import os
from pathlib import Path
from playwright.sync_api import sync_playwright

def routes(app):
    if app == "admin": yield from "products companies quotations orders payments access support settings shipments returns refunds".split()
    if app == "company": yield from "requests offers orders installation products support profile shipments returns".split()
    root = Path(__file__).resolve().parents[2] / 'apps' / app / 'src/app/[locale]'
    for file in sorted(root.rglob('page.tsx')):
        parts = file.relative_to(root).parts[:-1]
        route = '/'.join(x for x in parts if not x.startswith('('))
        if '[' not in route:
            yield route

with sync_playwright() as p:
    browser = p.chromium.launch(executable_path=os.getenv('CHROMIUM'))
    failures = []
    count = 0
    for width, locale in [(1440,'en'),(390,'ar'),(390,'en'),(1440,'ar')]:
        page = browser.new_page(viewport={'width':width,'height':880}, reduced_motion='reduce')
        page.on('pageerror', lambda e: failures.append((url,width,str(e)[:140])))
        for port,app in enumerate(['storefront','admin','company'],3000):
            for route in set(routes(app)) | ({'products/avatto-3-gang-smart-switch','companies/hazer','orders/SS-10248','orders/SS-10219/review','orders/SS-10219/return'} if app=='storefront' else set()):
                url = f'http://127.0.0.1:{port}/{locale}/{route}'.rstrip('/')
                count += 1
                response = page.goto(url,wait_until='load',timeout=15000)
                page.evaluate('document.fonts.ready')
                page.wait_for_timeout(100)
                delta = page.evaluate('document.documentElement.scrollWidth - innerWidth')
                if response.status >= 400 or delta > 1 or len(page.locator("body").inner_text()) < 30:
                    failures.append((url,width,response.status,delta))
        page.close()
        print(count, 'checked', failures, flush=True)
    browser.close()
    assert count and not failures, failures
