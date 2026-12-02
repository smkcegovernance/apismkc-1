# UI/UX design system

## Verified visual character

The shell uses a warm civic palette: red primary actions, gold dividers/accents, off-white cards, cool grey page backgrounds, dark blue-grey headings, 8–24px radii, and low-opacity shadows. Cards commonly lift 1–2px on hover. The authenticated header is 64px high and sticky; content caps at 1440px. Department grids use `repeat(auto-fill, minmax(240px, 1fr))`.

## Colour system

The canonical variables are in `smkc-erp/apps/smkc-erp-shell/app/globals.css:11-39`. Exact values are supplied in `04_DESIGN_TOKENS.json` and `05_THEME_VARIABLES.css`. Verified semantic colours used elsewhere include success `#2E7D32`, info `#1565C0`/`#0077B6`, warning `#F57F17`/`#B45309`, error `#B42318`/`#C62828`, purple `#4A148C`, and teal `#00838F`. These are used in code, but only the brand/neutrals are central CSS variables today.

There is no dark-mode selector, `prefers-color-scheme`, theme provider, or dark token set in the shell. A future dark mode must be an approved addition; do not claim it exists.

## Layout

- Header: 64px, sticky, white surface, 3px red-to-gold divider.
- Main content: padding `2rem 1.75rem`; maximum content width governed by shell/header patterns.
- Sidebar: fixed/overlay department navigation with grouped expandable items; becomes a drawer under 720px.
- Breakpoints found: 1100, 900, 720, 640, and 480px. They are feature-specific rather than a formal framework scale.
- Card radii: usually 12, 14, or 16px; dialogs 20–24px; pills 999px.
- Spacing: predominantly 0.25/0.5/0.75/1/1.25/1.5/2rem increments.

## Component standards

- **Buttons:** 38–42px height for actions, 8–12px radius, 700 weight for primary actions. Primary is red with white text; secondary is neutral; danger is `#B42318`.
- **Inputs/selects:** native controls, 1–1.5px grey borders, 8–10px radius, red focus border and 3px translucent focus ring.
- **Search/filter rows:** card-like horizontal groups that stack on narrow screens.
- **Cards/KPIs:** white surface, subtle border/shadow, coloured icon tile, compact label, bold value. Dashboard examples are in `DashboardPage.tsx` and water dashboard components.
- **Tables:** native `<table>`, sometimes Bootstrap utilities, sometimes custom `.dash-table`, `.wt-table`, or inline styles. Use a responsive overflow wrapper, visible headers, and numeric alignment.
- **Badges/status:** pill shape, compact 0.65–0.75rem text, semantic foreground/tint pairing.
- **Tabs:** native buttons with active colour/border; see `.wt-tab-*` in `globals.css`.
- **Dialogs:** `ErpPopup.tsx` supports success/error/info/warning/confirm, Escape close, backdrop, title, description, body, and actions.
- **Navigation:** `AuthShell.tsx` provides brand/header/language/profile/logout; `DeptSidebar.tsx` provides grouped mobile-aware sidebar.
- **Loading/error:** water dashboard has loading spinner/error states; patterns are not yet centralised. Prefer `aria-live`, `role=alert`, and skeletons that preserve layout.
- **Empty states/pagination/toasts/date picker:** no standard reusable implementation or dedicated library was verified. Build lightweight local components for the demo and avoid attributing them to ERP.

## Libraries actually used

No Tailwind in the primary shell. No MUI, Ant Design, Chakra, Radix/shadcn, React Hook Form, Formik, Zod/Yup, chart package, toast package, animation package, date-picker package, data-grid package, or theme-management package was found in its manifest. Charts are CSS/React structures; forms use React state and native validation; i18n is a custom context/dictionary; file inputs are native; modals are custom.

## Accessibility baseline

Verified positives include semantic buttons/links, labels, `aria-label`, `aria-expanded`, dialog roles, `aria-modal`, alert roles, keyboard Escape on popup, and decorative icons hidden from AT in core components. Gaps: no documented WCAG target, focus trap, skip link, reduced-motion handling, or automated accessibility test suite. Target WCAG 2.2 AA for Happy Schools, including Devanagari zoom/reflow, visible focus, 44px touch targets, alt text, captions, and motion reduction.

## Public-site adaptation

Keep tokens, logo, bilingual control, button/input language, and status colours. Replace the dashboard-dominant composition with editorial whitespace, full-bleed photography, narrative sections, school cards, impact storytelling, and gentle motion. Use red as an anchor rather than saturating every surface; use gold sparingly for trust and achievement.
