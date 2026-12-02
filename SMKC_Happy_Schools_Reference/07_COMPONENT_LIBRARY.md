# Component library and reuse map

## Current reality

The ERP has reusable application components but not a fully packaged design-system library. `packages/ui/src/index.ts` exports only `SMKC_UI_VERSION`. Most styles are global or page-local. Reuse source patterns deliberately; do not imply a stable published package API.

| Pattern | Best source | Reuse guidance |
|---|---|---|
| Authenticated header and login | `app/components/AuthShell.tsx`; `globals.css` auth/header sections | Adapt structure and tokens; replace demo/local token model before production integration |
| Sidebar | `app/components/DeptSidebar.tsx`; `app/lib/dept-menus.ts` | Direct model for HM workspace navigation |
| Dashboard | `app/components/DashboardPage.tsx` | Reuse KPI, tabs, status, table rhythm; replace generic sample metrics |
| Dialog/confirmation | `app/components/ErpPopup.tsx` | Most portable verified component; add focus trap for production |
| Department cards | `app/page.tsx`; `.dept-card` styles | Adapt to school/category cards; use editorial images on public site |
| Water KPI/table/chart | `app/water-tax/components/*`; `.wt-*` styles | Reuse patterns, not hard-coded data; CSS charts are verified approach |
| Forms | Accounts/GAD/WCWC pages | Native controlled fields; validation is page-specific |
| Bilingual state | `app/lib/i18n/LanguageContext.tsx`; `translations.ts` | Preserve dictionary/context approach for demo or migrate only with approval |
| API BFF | `packages/api-client/src/{client,server,hmac}.ts`; `app/api/*/route.ts` | Preserve browser→Next route→backend boundary |

## Portable primitives to implement in Happy Schools

Create local, typed components: `Button`, `Field`, `Select`, `Textarea`, `SearchField`, `Card`, `KpiCard`, `StatusBadge`, `DataTable`, `Pagination`, `Tabs`, `Dialog`, `Skeleton`, `EmptyState`, `ErrorState`, `FileUpload`, `LanguageSwitch`, and `PhotoAttribution`. Their visuals should consume `05_THEME_VARIABLES.css`.

The supplied `component-examples/SchoolRequirementCard.tsx` and `HmWorkspaceShell.tsx` demonstrate the expected style without copying production logic.

## Interaction rules

- Primary buttons are reserved for the dominant action; no more than one per action cluster.
- Every field has a persistent label; validation is adjacent and linked with `aria-describedby`.
- Destructive actions require an explicit confirmation dialog.
- Tables keep headers visible and use overflow rather than compressing text below legibility.
- Status colour never stands alone—always include text/icon.
- Loading preserves layout. Empty states state why the list is empty and what the user can do.
- Public cards use one clear CTA and avoid admin-style dense metadata.

## Library inventory

Verified in the shell manifest: Bootstrap 5.3.8, Bootstrap Icons 1.13.1, html2canvas 1.4.1, html2pdf.js 0.14.0, jsPDF 4.2.1, qrcode.react 4.2.0, and xlsx 0.18.5. Retain these where an existing ERP-compatible feature needs them. Do not add replacements merely for visual preference.

No dedicated chart, form, validation, grid, toast, modal, animation, date-picker, upload, i18n, or theme library is verified. The Happy Schools demo may implement small local equivalents. Any new dependency should have a stated need, accessibility review, bundle impact, licence review, and approval.
