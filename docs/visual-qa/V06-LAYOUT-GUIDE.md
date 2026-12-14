# V06 layout and extension guide

- Keep the approved Home, Catalog and Product Details feature modules intact. No extra global reset or page screenshot background was added.
- `customer-experience.module.css`: checkout, orders, account and quotation layouts. `.detailsStack` is the reusable natural-flow vertical group. `.detailFactsGrid` is an auto-fit data-card grid. `.contentPanel` and `.formPanel` are existing surfaces. Grid ratios reflect desktop screenshot column targets, not fixed absolute coordinates.
- `customer-services.module.css`: auth, support, help, returns. OTP uses one input and six visual cells. The input stays functional for typing/paste/autofill.
- `companies.module.css`: brand cards and profile panels. Existing directory-specific CSS remains unchanged.
- `admin-portal.module.css`: shared table and detail layout, selected per section using data attributes.
- Desktop adjustments use the existing 1261px breakpoint. Smaller screens retain existing responsive layouts, with additional single-column fallbacks for new grids. Use CSS logical spacing for RTL.
- Add a card by mapping a data item into the existing grid. Add an account/quotation panel as a section inside `.detailsStack`; use `.contentPanel`/`.formPanel`. Do not create another wrapper with fixed coordinates.
- Keep functional states in React and data in feature files. Screenshot fixture values do not belong in production user state.
- Seven redundant declarations/rules were removed conservatively. Do not remove other legacy styles until a real browser comparison proves they are redundant.
- New quotation-details route uses existing sample quotations and does not invent room requirement data or call a backend.
- No runtime/browser pass or 100% reference match is claimed. See the full audit.
