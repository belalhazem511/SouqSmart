# SouqSmart frontend — Home reconstruction handoff

## Scope
Edited the uploaded `apps.zip` source directly. Home (reference image 16 in the supplied 42-image archive, repository name `references/storefront/15-home.jpg`) is the only screen reconstructed and visually checked in this handoff. Shared component corrections are included. Other storefront pages, admin and company source are retained, but have not been matched screen by screen.

## Apply
Stop the development server. Back up or commit your current working tree. Extract this ZIP into the existing repository's `apps/` directory, merging the admin, company and storefront folders. Do not replace the repository root, packages, or pnpm configuration. The archive intentionally excludes old `.next`, `node_modules`, build caches and QA preview harnesses.

Delete the obsolete file if it exists:
`apps/storefront/src/features/home/data/screenshot-fixtures.ts`
Its only import has been removed; copying files alone will not delete it.

Run from the existing monorepo root using its configured package manager:
```
pnpm install --frozen-lockfile
pnpm --filter @souq-smart/storefront typecheck
pnpm --filter @souq-smart/storefront lint
pnpm --filter @souq-smart/storefront build
pnpm dev:storefront
```
If the lockfile or dependencies are already installed, there is no need to reinstall. Check the actual root scripts before use.

## Changes
- Desktop Home hero buttons use one row and the banner is 249px high, fixing the large downstream vertical shift.
- Desktop Home header/search/sidebar and footer alignment, language switcher, account, notification and cart badge sizing.
- Home logos, category assets, product cards, assistance spacing, artwork, colors, type and section layout.
- Reused provided hero and watermark assets; added isolated raster logo and Egypt mark crops from the supplied reference, not full-screen screenshot backgrounds.
- The header cart count now uses the actual cart state; the account name comes from the existing profile provider, with a translated guest fallback.
- Removed one unused screenshot fixture and one unused identity image helper, simplified local image wrapper, eliminated duplicate header declaration, replaced CSS-generated assistance arrow with an actual SVG icon.
- Preserved other app source, routes, providers, translations and mobile media queries.

## Changed files
- `apps/storefront/messages/ar.json`
- `apps/storefront/messages/en.json`
- `apps/storefront/src/components/layout/BrandLogo.tsx`
- `apps/storefront/src/components/layout/SiteHeader.tsx`
- `apps/storefront/src/components/layout/storefront-shell.module.css`
- `apps/storefront/src/components/media/demo-media.ts`
- `apps/storefront/src/components/media/DemoImage.tsx`
- `apps/storefront/src/features/home/components/AssistanceCard.tsx`
- `apps/storefront/src/features/home/home.module.css`

## Added assets
- `apps/storefront/public/images/home/reference/souqsmart-footer-logo.webp`
- `apps/storefront/public/images/home/reference/egypt-mark.webp`
- `apps/storefront/public/images/home/reference/souqsmart-logo.webp`

## Removed
- `apps/storefront/src/features/home/data/screenshot-fixtures.ts`

## Visual QA (source-based static React render, not a full Next.js runtime)
The uploaded archive includes Windows-installed dependencies and old builds, but lacks the monorepo root, workspace packages/configuration and Linux Next native bindings. To compare source consistently, React components were transpiled using the supplied TypeScript compiler and rendered with an isolated harness that supplied mocked framework navigation, profile/cart providers and stable animation state. The harness is not part of the delivered application. Both before and after used the same harness and reference dimensions (1487x1058, DPR1). Reference fixture: profile Ahmed, count 3. In normal application operation these values come from actual state.

Before: {'mean_abs_channel_error': 43.842, 'pixels_max_channel_delta_gt_32_pct': 33.098}
After: {'mean_abs_channel_error': 12.688, 'pixels_max_channel_delta_gt_32_pct': 9.75}

Metric: mean absolute difference of RGB channels (0–255) and percentage of pixels with at least one RGB channel differing by more than 32. This is not pixelmatch, and does not establish exact visual parity. Browser font rendering, JPEG artifacts, approximate icons and remaining layout/color differences are not excluded.

### Measured layout
| Component | Before x/y/w/h | After x/y/w/h |
|---|---|---|
| header | [0, 0, 1487, 56] | [0, 0, 1487, 56] |
| main | [249, 56, 1220, 943] | [249, 56, 1220, 891.5] |
| aside | [18, 72, 213, 927] | [18, 72, 214, 875.5] |
| .home_hero | [249, 63, 1220, 295] | [249, 63, 1220, 249] |
| .home_companyGrid | [249, 420, 1220, 65] | [249, 372, 1220, 65] |
| .home_brandGrid | [546.84375, 499.5, 754.15625, 48] | [557.5625, 451, 745.4375, 48] |
| .home_categoryGrid | [257, 562, 1196, 140] | [257, 513, 1196, 140] |
| .home_assistanceCard | [238, 716, 211, 283] | [238, 666.5, 211, 281] |
| .home_productGrid | [460, 769, 1009, 230] | [460, 716.5, 1009, 230] |
| .storefront_shell_footerMain | [18, 1010, 1451, 64] | [18, 958.5, 1451, 64] |

### Checks performed
- Modified TS/TSX parser: zero syntax diagnostics.
- Modified locale JSON: parses.
- Source preview Chromium screenshots: before, after, overlay and absolute difference.
- Source preview in EN and AR, widths 390, 768 and 1487: no horizontal document overflow and no missing image loads.

[
  {
    "viewport": 390,
    "scrollWidth": 390,
    "lang": "en",
    "direction": "ltr",
    "images": 22,
    "brokenImages": 0
  },
  {
    "viewport": 768,
    "scrollWidth": 768,
    "lang": "en",
    "direction": "ltr",
    "images": 22,
    "brokenImages": 0
  },
  {
    "viewport": 1487,
    "scrollWidth": 1487,
    "lang": "en",
    "direction": "ltr",
    "images": 22,
    "brokenImages": 0
  },
  {
    "viewport": 390,
    "scrollWidth": 390,
    "lang": "ar",
    "direction": "rtl",
    "images": 22,
    "brokenImages": 0
  },
  {
    "viewport": 768,
    "scrollWidth": 768,
    "lang": "ar",
    "direction": "rtl",
    "images": 22,
    "brokenImages": 0
  },
  {
    "viewport": 1487,
    "scrollWidth": 1487,
    "lang": "ar",
    "direction": "rtl",
    "images": 22,
    "brokenImages": 0
  }
]

### Not verified
Full Next.js runtime, typecheck, lint, build, API, routing and interactive flows have not been executed. Google Stitch original source export was not supplied; only screenshot references and existing assets were available. Home has residual differences. Other 41 images have not been implemented or visually verified. Do not treat this as a completed 42-screen pixel-perfect delivery.
