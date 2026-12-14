# V18 frontend validation

Tested 14 December 2026 on Linux with Node 24.24.0, pnpm 12.26.0 and headless Chromium. All three optimized builds passed. TypeScript, ESLint and the configured format check passed. All 28 Node tests passed. No dependency upgrades were needed.

## Repeat the browser tests

Run pnpm preview after building. Use a second terminal in the project root with Python 3.12.

```sh
python -m pip install playwright
python -m playwright install chromium
python tools/workflow-qa/pages.py
python tools/workflow-qa/portals.py
python tools/workflow-qa/showroom.py
python tools/workflow-qa/shopping.py
python tools/workflow-qa/departments.py
python tools/workflow-qa/lifecycle.py
python tools/visual-qa/test_quotation_setup.py --url http://127.0.0.1:3000/en/quotations/new
python tools/visual-qa/test_quotation_selection.py --url http://127.0.0.1:3000/en/quotations/new
```

The scripts use Playwright Chromium by default. Set CHROMIUM to an installed Chromium executable to use that binary instead.

| Test | Result |
| --- | --- |
| 3D showroom | English desktop and Arabic mobile villa rendering, rotation, three controls, destination URLs, section order, four interactive models, closing dialogs and adding from a preview passed. Static fallback tested with WebGL disabled. |
| Page checks | 55 routes × English and Arabic × 390 and 1440 px wide. All 220 loaded with body content, no detected page exception and no document-wide horizontal overflow. |
| Departments | The 16 added product pages loaded in English at 1440 px and Arabic at 390 px with expected titles and no page overflow. Model suggestions and localized search passed. |
| Local order flow | Prepared checkout, order creation, seller dispatch, delivery, buyer return, seller receipt, admin refund, buyer reload, lamp control, demo sign-in and sign-out, department changes and supplier search passed in Chromium. |
| Shopping | Wishlist, add, increment, reload, validation, EGP 2,900 checkout estimate for two units, comparison dialog, one-gang model through checkout, mobile navigation, search, filters and RTL switch passed. |
| Quotation setup | Property selection, room addition, duplication, removal, quantities, installation, local attachment selection and removal, state retention passed. |
| Quotation selection | Device and circuit counts, budget, brand, supplier, contact, consent, preview and browser PDF generation passed. |
| Portal interactions | Added an audio department, verified both languages, reloaded, filtered products and removed it. Searched for missing records, reset filters and opened details on admin refunds and company products. |
| Storage and filtering | Tested duplicate departments, empty menus, invalid orders, return eligibility, discarded contact fields and combined portal filters. |
| Automated business rules | Cart normalization, bounds, repricing, seller grouping, variant totals, unknown items, featured data, validation, CSV escaping and preview gates passed. |

The route checks do not exercise every button. The interaction scripts cover selected paths with sample data. The suite does not certify pixel matching, every browser, physical devices, Windows batch execution, accessibility compliance, real service integration or production security.

## V18 visual comparison

Compared 18 screens in English at 1440 px and Arabic at 390 px with V17 plus the home/admin and spacing patches. Of 36 full-page Chromium captures with reduced motion and WebGL disabled, 31 matched exactly. Both refunds views lost 15 px of unused action spacing. Both installation views dropped the inactive action column. The remaining difference was confined to the English company dashboard header controls, which retained their labels and layout. The separate showroom tests exercised WebGL.

The replacement ZIP was checked by overlaying it on V17 and comparing source files against the tested workspace. Generated build output and installed dependencies are excluded.
