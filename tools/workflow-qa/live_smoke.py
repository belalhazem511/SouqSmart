"""Read-only route smoke against the real local Next.js development servers.
Uses no credentials, no real orders, no uploads, and no payment attempts.
Run after starting all 3 dev servers. Install Playwright using the existing visual QA requirements.
"""
import argparse
import json
from pathlib import Path
from urllib.parse import urlsplit
from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[2]
ADMIN = ["", "products", "companies", "quotations", "orders", "payments",
         "access", "shipments", "returns", "refunds", "support", "settings"]
COMPANY = ["", "requests", "offers", "orders", "installation", "products",
           "support", "profile", "shipments", "returns"]
STOREFRONT = ["", "products", "products/avatto-3-gang-smart-switch", "companies", "brands",
              "cart", "checkout", "checkout/success", "checkout/pending", "checkout/failed",
              "quotations/new", "quotations/assisted", "account", "account/addresses",
              "account/quotations", "account/wishlist", "account/notifications",
              "account/returns", "account/security", "account/settings", "orders",
              "auth/login", "auth/register", "auth/verify", "auth/forgot-password",
              "auth/reset-password", "support", "help", "help/policies"]

def local_url(value):
    parsed = urlsplit(value)
    if parsed.scheme != "http" or parsed.hostname not in ("localhost", "127.0.0.1", "::1") or parsed.username or parsed.password:
        raise argparse.ArgumentTypeError("Use a local HTTP development server only.")
    return value.rstrip("/")

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--storefront", type=local_url, default="http://localhost:3000")
    parser.add_argument("--admin", type=local_url, default="http://localhost:3001")
    parser.add_argument("--company", type=local_url, default="http://localhost:3002")
    parser.add_argument("--output", default=str(ROOT/"docs/workflow-qa/live-results.json"))
    args = parser.parse_args()
    results = []
    with sync_playwright() as p:
        browser = p.chromium.launch(headless=True)
        for app, base, routes in [("storefront", args.storefront, STOREFRONT), ("admin", args.admin, ADMIN), ("company", args.company, COMPANY)]:
            for locale in ("en","ar"):
                ctx = browser.new_context(viewport={"width":1487,"height":1058}, reduced_motion="reduce")
                page = ctx.new_page()
                errors = []
                page.on("pageerror", lambda e: errors.append(str(e)))
                for route in routes:
                    errors.clear()
                    url = base + "/" + locale + ("/" + route if route else "")
                    try:
                        response = page.goto(url, wait_until="domcontentloaded", timeout=30000)
                        page.locator("body").wait_for(state="visible")
                        page.wait_for_timeout(400)
                        http = response.status if response else None
                        result = {"app":app, "locale":locale, "route":route,
                                  "http":http, "page_errors":errors.copy(),
                                  "overflow":page.evaluate("document.documentElement.scrollWidth > innerWidth")}
                        result["pass"] = http == 200 and not result["page_errors"] and not result["overflow"]
                    except Exception as error:
                        result = {"app":app,"locale":locale,"route":route,"pass":False,"error":str(error)[:600]}
                    results.append(result)
                    print(json.dumps(result, ensure_ascii=False), flush=True)
                ctx.close()
        browser.close()
    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(results, indent=2, ensure_ascii=False), encoding="utf-8")
    return 0 if all(r["pass"] for r in results) else 1

if __name__ == "__main__":
    raise SystemExit(main())
