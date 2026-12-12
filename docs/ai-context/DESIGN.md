# DESIGN — visual context

Source of truth: `docs/design/reference-guide.md` (plus `docs/design/references/` — 45 original images, and `sitemap-references/`). This file is an index; it does not replace the guide.

## Confirmed direction

- Premium smart-technology marketplace: clean layout, product-forward imagery, intentional typography, authentic product renders, clear user journeys.
- Avoid generic AI-looking UI, excessive gradients, glassmorphism, unnecessary rounded containers, decorative animations, and unrelated design changes.
- Approximate discussion palette — **not a locked token set** (gate D-09): blue `#0866FF`, navy `#092B50`, background `#EEF4FA`, white `#FFFFFF`, text `#101828`.

## App identities (phase 02F refinement)

- Storefront and Admin: blue `#0866FF` / navy `#092B50`. Company: teal `#078A78` / navy.
- White or quiet blue-gray surfaces, crisp borders, restrained shadows, controlled corner radii; product and business content stay visually dominant.
- Hover feedback via color, border, and subtle image treatment only — never move page geometry or make cards jump.
- Primary controls use brand fills; secondary controls use quiet neutral surfaces; focus states stay visible.

## Tokens and styles

- Shared foundation tokens (scales only): `packages/ui/styles/tokens.css` — type scale, weights, tracking, spacing, radii, border width, shadows, motion, z-index, font stacks. Imported first by each app's `globals.css` via `@import "@souq-smart/ui/tokens.css"`.
- Brand/semantic colors stay per app: storefront `apps/storefront/src/styles/tokens.css` (blue `#0866FF` identity + layout constants); admin/company `:root` overrides in their `globals.css` (blue / teal `#078A78`). Storefront global type rules (AR letter-spacing, tabular figures) remain in `apps/storefront/src/styles/typography.css`. Brand values live only in token files, never inline in features.

## Motion ownership

- CSS for basic effects; Motion for micro-interactions and the storefront `ScrollReveal`; GSAP for deliberate hero/scroll timelines. Lenis/Three.js only if a feature truly requires them.
- Feature animations stay inside the owning feature; shared primitives go to the app animation system. Keep checkout and admin calm.
- Short transform/opacity transitions only; never animate layout dimensions or interfere with forms, tables, keyboard use, or navigation. Reduced-motion disables nonessential animation.

## Language and accessibility

- Arabic/English with RTL/LTR logical properties; preserve approved layout order when localizing. Keyboard navigation, accessible states, responsive layouts, static fallbacks for rich media.

## Gates

- **D-09**: exact colors, typography, component design, reference mapping, and asset rights must be approved before public-facing design delivery.
- Do not change the sitemap, move sections, replace the brand palette, or invent live business behavior outside an approved plan.
- Workflow: explore visual options in **Stitch** (MCP), implement approved designs in **OpenCode** only.

## Proposed design direction — 2026-12-11 (awaiting visual approval, no source changes)

**Stitch artifacts (dedicated project — do not modify unrelated projects):**
- Project: `projects/12746473088182923774` — "Souq Smart — Design Direction"
- Screen (homepage exploration): `projects/12746473088182923774/screens/98fdbcbbea074b5986f895583105061f` — "SouqSmart — Egypt's Smart-Home Marketplace", DESKTOP 2560×3828
- Auto-generated design system: `assets/c21e38dbb4264aeaa8c07989d275a825` ("SouqSmart") — **token drift to correct before use**: primary `#1D4ED8` → approved `#0866FF`; navy `#0B192C` → `#092B50`; canvas `#F7F8FA` → `#F1F4F8`; headings Plus Jakarta Sans → Inter (repo identity). MCP create/update design-system calls returned invalid-argument; reapply at approval.

**Preserved in the exploration:** sidebar + header structure, hero, section order and positions (Companies → Brands → Categories → Featured), assistance promo beside product grid, demo notice, blue/navy identity, flat hairline-border treatment (no gradients/glassmorphism), 6–8px radii.

**Refinements proposed:** stronger type hierarchy and caption rhythm; hero with floating device chips over brighter interior photography; ring-framed category tiles; product cards with badge/wishlist/spec-chip/price hierarchy and tabular EGP figures; slim footer row; consistent section "view all" link pattern. Stitch copy strings are placeholders — `messages/*.json` remains the source of truth.

**Motion principles (desktop + mobile):**
- Tokens: `--ss-motion-fast 140ms` / `base 190ms` / `slow 360ms`, ease `cubic-bezier(0.22,1,0.36,1)`; transform/opacity only.
- Section reveal: fade + 8px rise, ~60ms stagger, once (existing `ScrollReveal`); hero entrance one restrained copy fade-rise + image settle ≤600ms.
- Hover = color/border/image treatment only — never geometry shift or card lift; pressed states ≤140ms (mobile `scale(0.98)`).
- Menus fade+2px rise ~180ms; drawers translate ≤260ms; no parallax or scroll-jacking on mobile.
- `prefers-reduced-motion`: disable all nonessential motion. Checkout/admin stay static (feedback only).
- GSAP only for deliberate hero/scroll timelines if CSS/Motion proves insufficient; feature animations stay in the owning feature.

**Guardrails:** no generic AI aesthetics, excessive gradients, glassmorphism, or unnecessary rounded cards; product imagery dominant; Arabic/English + RTL/LTR via logical properties, mirrored arrows/chevrons/charts, AR letter-spacing 0, tabular numerals for prices/specs.

**Next:** user visual approval of the Stitch homepage screen → then D-09 token/typography lock → implementation batches (no source changes until approved).
