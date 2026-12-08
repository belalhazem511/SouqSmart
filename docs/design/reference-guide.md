# Reference-led design system

Original user-supplied images are in `references/` (all 45 files retained, including possible duplicate designs). The originals are inspiration and scope references, not production assets or final code. The two original sitemap images are in `sitemap-references/`.

## Visual direction
Premium smart technology marketplace: clean layout, product-forward imagery, intentional typography, authentic product renders and clear user journeys. Follow the reference composition and functional intent closely while improving motion and interaction. Approximate discussion palette: blue #0866FF, navy #092B50, background #EEF4FA, white #FFFFFF, text #101828; not a locked token set.

Avoid generic AI-looking UI, excessive gradients, glassmorphism, unnecessary rounded containers, decorative animations and unrelated design changes. Support Arabic/English, RTL/LTR, keyboard navigation, responsive layouts, reduced-motion preference and accessible states.

## Motion ownership
CSS for basic effects, Motion for micro-interactions/layout, GSAP for deliberate hero/scroll timelines. Add Lenis or Three.js/R3F only if a feature actually requires them. Feature-specific animations remain inside the owning feature. Shared primitives belong in the app animation system. Keep checkout and admin calm, favor real product imagery, optimize media and provide static fallbacks. Never sacrifice usability or performance for motion.

## Original reference inventory
- `exec-b5bc3178-4042-43a0-91da-3723396ef851.png`
- `exec-4323d65f-c50a-4279-807f-3609127aa3b4.png`
- `exec-8d8ab4cf-9b91-4a0e-91da-469198b99e03.png`
- `exec-44344d94-2e40-4d85-b39e-9d77c07c2fd7.png`
- `exec-26619cdd-bc82-48ff-9bd3-393cf5f16836.png`
- `exec-19ea22f1-7dc0-4ea4-abc2-230ea4c3df28.png`
- `exec-4e7426d9-3402-488f-9c43-544fe3695f29.png`
- `exec-b29a2185-5faa-42fb-96a1-0f8846fabae1.png`
- `exec-6e2cf61b-19dd-4dae-8dcd-5a9716c1f29a.png`
- `exec-a237718f-08de-41d1-abc7-cdbe58575974.png`
- `exec-2ecc71b5-4b78-454e-a1c3-905941fbc334.png`
- `exec-26fddb88-fa04-4bf2-a478-046e3d4d946b.png`
- `exec-fb4d120b-e298-492c-a9f1-bfb6c135296c.png`
- `exec-c2728fba-d31c-4a6d-97a3-e72251ad4541 (1).png`
- `exec-c2728fba-d31c-4a6d-97a3-e72251ad4541.png`
- `exec-e4c03358-cf69-48cb-90a8-ee34827ab69c.png`
- `SouqSmart notification center-27.png`
- `SouqSmart order details dashboard-26.png`
- `SouqSmart support center and tickets-25.png`
- `SouqSmart installation quotation form-24.png`
- `SouqSmart write review page-23.png`
- `SouqSmart My Orders Dashboard-22.png`
- `SouqSmart My Quotations Dashboard-21.png`
- `Assisted quotation smart-home consultation-20.png`
- `SouqSmart return request page-19.png`
- `Choose a smart-home brand-18.png`
- `SouqSmart smart-home wishlist-17.png`
- `SouqSmart Cart with Split Seller Baskets-16.png`
- `SouqSmart address management dashboard-15.png`
- `SouqSmart help and policy center-14.png`
- `SouqSmart 2-Room Quotation Builder-13.png`
- `SouqSmart quotation review dashboard-12.png`
- `SQ1024 Smart Home Quotation-11.png`
- `SouqSmart smart-home checkout page-10.png`
- `SouqSmart My Account Dashboard-9.png`
- `SouqSmart quotation_ Choose Hazer supplier-8.png`
- `SouqSmart payment confirmation for Hazer-7.png`
- `SouqSmart property quotation setup-6.png`
- `SouqSmart Smart Home Brands Grid-5.png`
- `SouqSmart smart home device quotation-4.png`
- `SouqSmart smart-home companies directory-3.png`
- `AVATTO 3-Gang Smart Switch Details-2.png`
- `Hazer smart home company profile-1.png`
- `exec-8e773110-ab57-4b9e-b95a-4209a9f0da6e.png`
- `exec-46e4c442-331d-4a56-ab8e-3d5b9fd3b314.png`


## Phase 02F visual refinement

The existing page compositions and reference-led layout geometry remain the source of truth. Refinement is applied to surface treatment, typography rendering, contrast, control states and motion rather than moving or rebuilding the page structure.

- Storefront keeps the approved blue `#0866FF` / navy `#092B50` identity.
- Admin keeps the blue / navy identity; Company keeps the teal `#078A78` / navy identity.
- Use white or quiet blue-gray surfaces, crisp borders, restrained shadows and controlled corner radii.
- Keep product imagery and business content visually dominant. Prefer image detail, typography and alignment over decorative cards or effects.
- Avoid unnecessary gradients, glass effects, repeated floating-card hover transforms, glowing shadows and oversized rounded containers.
- Hover feedback should primarily use color, border and subtle image treatment. Do not move page geometry or make cards jump.
- Primary controls use clear brand fills; secondary controls use quiet neutral surfaces; focus states remain visible and consistent.
- Use short transform/opacity transitions for menus, feedback and entry states. CSS owns simple effects; the existing Motion-based `ScrollReveal` owns storefront section reveal.
- Do not animate layout dimensions or interfere with checkout, forms, tables, keyboard use or navigation.
- Reduced-motion preferences disable nonessential entrance and interaction animation.
- Keep Arabic typography and logical RTL properties correct without changing the approved layout order.
- Admin and Company preview actions remain local-only. Storefront guest cart and wishlist remain client-side preview state until backend-connected phases.

The existing reference screenshots remain the composition and functional-intent baseline. This refinement is not permission to change the sitemap, move sections, replace the brand palette, or invent live business behavior.
