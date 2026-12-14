# Live visual verification

This tool is deliberately fail-closed. It captures actual Next.js pages, not mock HTML. It writes a reference, browser screenshot, 50% overlay, absolute RGB difference, threshold diagnostic and JSON per screen. Exact pixel equality is the only automatic PASS; a 1-pixel difference fails. JPEG encoding and font rasterization can prevent exact equality even when geometry is correct. Inspect all mismatches instead of changing thresholds.

## Local setup (Windows PowerShell, project root)

Use the existing supported Node/pnpm versions and the real installed dependencies.

```powershell
pnpm install
pnpm typecheck
pnpm lint
pnpm build
```

Terminal 1:
```powershell
$env:SOUQ_VISUAL_QA = "1"
pnpm dev:storefront
```

Terminal 2, if checking admin:
```powershell
pnpm --filter @souq-smart/admin exec next dev --port 3001
```

Terminal 3:
```powershell
py -m pip install -r tools/visual-qa/requirements.txt
py -m playwright install chromium
py tools/visual-qa/verify.py --self-test
py tools/visual-qa/verify.py --screen companies-directory
```

`--from-screen companies-directory` follows the manifest and stops on the first failure. It never skips ahead. `--screen home` captures a single chosen route. Results are in `docs/visual-qa/live/`.

The Companies Directory screenshot contains a fictional six-card page and metadata (24 results, 5 pages). The normal local catalog only provides five companies; this is a real data discrepancy. `?visualQA=1` plus `SOUQ_VISUAL_QA=1` enables the pictured snapshot only in development, English only. Its controls are intentionally read-only because only page one of that fixture exists. Normal `/en/companies` retains real filtering, sorting, pagination, links, and demo notices. All commerce interactions must be tested on the normal route. Fixture artwork contains only the individual logo and product photo regions, not UI containers or controls. No changes to default application data.

The browser context supplies isolated customer/cart sample data. Some references still need additional fixture state or missing UI features. Screen 30 (quotation details) has no dedicated existing route and is explicitly BLOCKED; do not pretend the quotation wizard is that screen. This is a coverage manifest, not a completion certificate.

No actual runtime screenshot has been captured in this environment. The script self-test verifies the image comparator and the manifest, not the application's behavior.
