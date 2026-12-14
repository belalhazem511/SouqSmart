"""Actual-browser visual QA. No screenshots are marked passed from source alone."""
import argparse
import json
from pathlib import Path
from urllib.parse import urljoin, urlsplit, parse_qs
import numpy as np
from PIL import Image
from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[2]
SCREENS = json.loads((Path(__file__).parent / "screens.json").read_text())
WIDTH, HEIGHT = 1487, 1058

def compare(reference_path, capture_path, output):
    reference = Image.open(reference_path).convert("RGB")
    actual = Image.open(capture_path).convert("RGB")
    if reference.size != actual.size:
        raise ValueError(f"Screenshot dimensions differ: {reference.size} / {actual.size}")
    a, b = np.asarray(reference, dtype=np.int16), np.asarray(actual, dtype=np.int16)
    delta = np.abs(a-b)
    changed = delta.max(axis=2)
    Image.blend(reference, actual, 0.5).save(output / "overlay.png")
    Image.fromarray(delta.astype(np.uint8)).save(output / "absolute-difference.png")
    highlight = np.asarray(actual).copy()
    highlight[changed > 32] = (255, 0, 0)
    Image.fromarray(highlight).save(output / "difference-gt32.png")
    exact = int(np.count_nonzero(changed))
    total = WIDTH * HEIGHT
    return {"exact_differing_pixels": exact, "exact_differing_percent": exact/total*100,
            "differing_pixels_gt32": int(np.count_nonzero(changed > 32)),
            "differing_percent_gt32": float(np.count_nonzero(changed > 32)/total*100),
            "mean_absolute_channel_error": float(delta.mean()),
            "exact_pixel_equality": exact == 0}

def fixture_init():
    # Browser context is isolated. Nothing is added to real customer accounts.
    cart = []
    for slug, offer, quantity, price in [
        ("avatto-3-gang-smart-switch","hazer-avatto-switch",2,1450),
        ("smart-home-hub","hazer-smart-hub",1,1899),
        ("indoor-camera-2k","delta-indoor-camera",1,1949),
    ]:
        cart.append(dict(id=f"{slug}::{offer}::default::default", productSlug=slug,
                         sellerOfferId=offer, quantity=quantity, unitPrice=price))
    state = {"cartItems":cart, "wishlistSlugs":["avatto-3-gang-smart-switch","rgb-smart-bulb-10w","indoor-camera-2k","smart-curtain-motor","smart-motion-sensor","smart-home-hub"],
             "quotationProductSlugs":[]}
    services = {"profile":{"fullName":"Ahmed","email":"ahmed@example.test","phone":"",
                           "governorate":"Cairo","city":"","preferredLanguage":"en"},
                "notificationPreferences":{},"authDraft":None,"tickets":[],"returnRequests":[]}
    return f"""if (location.protocol.startsWith('http') && !sessionStorage.getItem('souq-visual-qa-initialized')) {{
      sessionStorage.setItem('souq-visual-qa-initialized', '1');
      localStorage.setItem('souq-smart:customer-experience:v1', JSON.stringify({json.dumps(state)}));
      localStorage.setItem('souq-smart:customer-services-preview:v1', JSON.stringify({json.dumps(services)}));
    }}"""

def ready(page):
    page.evaluate("""async () => {
      await document.fonts.ready;
      await Promise.all(Array.from(document.images).map(img => img.decode().catch(() => {})));
    }""")
    page.wait_for_timeout(300)
    # Fail if fonts/images are not ready rather than quietly comparing an empty frame.
    page.locator("body").wait_for(state="visible", timeout=10000)

def check_screen(browser, screen, args):
    output = Path(args.output).resolve() / screen["id"]
    output.mkdir(parents=True, exist_ok=True)
    if not screen["route"]:
        return {"status":"BLOCKED","reason":screen.get("blocker","No route")}
    context = browser.new_context(viewport={"width":WIDTH,"height":HEIGHT}, device_scale_factor=1,
                                  locale="en-US", reduced_motion="reduce", color_scheme="light")
    page = context.new_page()
    errors = []
    page.on("pageerror", lambda error: errors.append(str(error)))
    page.on("console", lambda message: errors.append(message.text) if message.type == "error" else None)
    context.add_init_script(fixture_init())
    try:
        base = args.storefront if screen["app"] == "storefront" else args.admin
        response = page.goto(urljoin(base.rstrip("/")+"/",screen["route"].lstrip("/")), wait_until="networkidle",timeout=60000)
        if response is None or response.status >= 400:
            return {"status":"BLOCKED","reason":f"HTTP {response.status if response else 'no response'}"}
        expected_path = urlsplit(screen["route"]).path.rstrip("/")
        actual_path = urlsplit(page.url).path.rstrip("/")
        if actual_path != expected_path:
            return {"status":"BLOCKED","reason":f"Unexpected route: {actual_path}; expected {expected_path}"}
        expected_query = parse_qs(urlsplit(screen["route"]).query)
        actual_query = parse_qs(urlsplit(page.url).query)
        if any(actual_query.get(key) != val for key, val in expected_query.items()):
            return {"status":"BLOCKED","reason":"Expected query state was lost during navigation."}
        if screen["id"] == "companies-directory":
            if page.locator('[data-visual-qa="snapshot"]').count() != 1:
                return {"status":"BLOCKED","reason":"Start dev server with SOUQ_VISUAL_QA=1; snapshot not active."}
        if screen["id"] == "checkout-success" and page.locator('[data-visual-qa="payment-confirmation"]').count() != 1:
            return {"status":"BLOCKED","reason":"Start dev server with SOUQ_VISUAL_QA=1; confirmation fixture not active."}
        if screen["step"] is not None:
            step_keys = ["property","rooms","devices","installation","brand","company","review","assistance","requestDetails"]
            page.locator(f'[data-quotation-step="{step_keys[screen["step"]]}"]').wait_for(state="visible", timeout=10000)
        ready(page)
        page.screenshot(path=str(output / "actual.png"), animations="disabled", scale="css",
                        style="nextjs-portal { display:none !important; }")
        ref = ROOT / screen["reference"]
        Image.open(ref).convert("RGB").save(output / "reference.png")
        result = compare(ref, output/"actual.png",output)
        result["browser_errors"] = errors
        result["horizontal_overflow"] = page.evaluate("document.documentElement.scrollWidth > innerWidth")
        result["broken_images"] = page.evaluate("Array.from(document.images).filter(i => !i.complete || i.naturalWidth === 0).map(i=>i.src)")
        result["status"] = "PASS" if (result["exact_pixel_equality"] and not errors and
                            not result["horizontal_overflow"] and not result["broken_images"]) else "NOT_APPROVED"
        # Exact equality is a deliberately strict gate. RGB >32 is diagnostic only.
        # A source JPEG can have irreversible encoding noise; never silently waive that.
        return result
    finally:
        context.close()

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--storefront", default="http://localhost:3000")
    parser.add_argument("--admin", default="http://localhost:3001")
    parser.add_argument("--screen", choices=[s["id"] for s in SCREENS], default="companies-directory")
    parser.add_argument("--from-screen", choices=[s["id"] for s in SCREENS])
    parser.add_argument("--all", action="store_true", help="Audit every screen in order without stopping at a failed comparison; does not approve mismatched screens.")
    parser.add_argument("--output", default=str(ROOT/"docs/visual-qa/live"))
    parser.add_argument("--chromium", help="Optional path to an existing Chromium executable")
    parser.add_argument("--software-chromium", action="store_true",
                        help="Disable GPU and use a single process in restricted Linux QA environments only")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        import tempfile
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            a = Image.new("RGB",(WIDTH,HEIGHT),(0,0,0))
            a.save(tmp/"a.png")
            a.save(tmp/"b.png")
            assert compare(tmp/"a.png",tmp/"b.png",tmp)["exact_pixel_equality"]
            a.putpixel((100,100),(1,0,0))
            a.save(tmp/"b.png")
            r = compare(tmp/"a.png",tmp/"b.png",tmp)
            assert r["exact_differing_pixels"] == 1 and r["differing_pixels_gt32"] == 0
        assert len(SCREENS) == 42 and all((ROOT/s["reference"]).is_file() for s in SCREENS)
        print("PASS: strict one-pixel gate, diagnostic threshold, all 42 reference paths")
        return 0
    start = next(i for i,s in enumerate(SCREENS) if s["id"] == (args.from_screen or args.screen))
    selected = SCREENS if args.all else SCREENS[start:] if args.from_screen else SCREENS[start:start+1]
    all_results = {}
    with sync_playwright() as playwright:
        launch = {"headless":True}
        if args.chromium:
            launch["executable_path"] = args.chromium
        if args.software_chromium:
            launch["args"] = ["--disable-gpu", "--disable-software-rasterizer", "--disable-dev-shm-usage", "--no-zygote", "--single-process"]
        try:
            browser = playwright.chromium.launch(**launch)
        except Exception as error:
            Path(args.output).mkdir(parents=True, exist_ok=True)
            (Path(args.output)/"run.json").write_text(json.dumps({"status":"BLOCKED","reason":str(error)},indent=2),encoding="utf-8")
            print("BLOCKED: browser launch failed")
            return 1
        try:
            for screen in selected:
                try:
                    result = check_screen(browser,screen,args)
                except Exception as error:
                    result = {"status":"BLOCKED","reason":str(error)}
                output = Path(args.output).resolve() / screen["id"]
                output.mkdir(parents=True,exist_ok=True)
                (output/"result.json").write_text(json.dumps(result,indent=2),encoding="utf-8")
                all_results[screen["id"]] = result
                print(screen["id"],result["status"],flush=True)
                if result["status"] != "PASS" and not args.all:
                    break
        finally:
            browser.close()
    (Path(args.output).resolve()/"run.json").write_text(json.dumps(all_results,indent=2),encoding="utf-8")
    return 0 if len(all_results)==len(selected) and all(r["status"]=="PASS" for r in all_results.values()) else 1

if __name__ == "__main__":
    raise SystemExit(main())
