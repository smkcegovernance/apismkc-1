# Instructions for the Happy Schools development agent

You are building a public-facing Next.js demonstration for the SMKC Happy Schools Programme and a mock Headmaster workspace. You do not have access to the ERP repositories. Treat this document and the adjacent token/assets/examples as your source of truth.

## What the ERP is

SMKC ERP is a municipal Next.js/React/TypeScript shell over a legacy ASP.NET Web API 2 backend and multiple Oracle schemas. The browser talks to same-origin Next.js route handlers; server handlers call the .NET API using server-only HMAC headers; the .NET repositories use ODP.NET and stored procedures/parameterised SQL.

Use Next.js App Router, React, strict TypeScript, and Node 20+. The inspected lockfile resolved Next 15.5.14 and React 19.2.4. The current shell uses custom CSS, CSS Modules/Bootstrap utility classes, Bootstrap 5.3.8 and Bootstrap Icons 1.13.1. Do not introduce Tailwind, MUI, Ant, Chakra, shadcn, a chart suite, form suite, or state framework merely for preference. Add a dependency only when a documented capability cannot be responsibly built locally and approval is obtained.

## Exact visual language

Use the adjacent `05_THEME_VARIABLES.css`. Core colours: primary `#C0392B`, primary dark `#962D22`, gold `#D4AF37`, coral CTA `#E74C3C`, white `#FDFEFE`, page grey `#F2F3F4`, border `#E8EAEB`, muted `#7B7D7D`, body `#4A5568`, heading `#2C3E50`, dark `#1A252F`. Recurring semantic colours: success `#2E7D32`, warning `#F57F17`, error `#B42318`, info `#1565C0`.

The verified font is `Segoe UI, system-ui, -apple-system, sans-serif`. For new Unicode Marathi, use an approved Devanagari font/fallback stack; Noto Sans Devanagari is recommended but not an existing verified ERP dependency. The legacy TTF in ERP is not supplied because its licence/encoding/use is unconfirmed. There is no existing dark mode. Do not advertise or implement it unless requested and approved.

Use 8–12px radii for controls, 14–16px for cards, 20–24px for dialogs, subtle blue-grey shadows, red focus rings, and 150–300ms transitions. The ERP header is 64px and sticky; its content reaches 1440px. Breakpoints seen are 480/640/720/900/1100px. Make public pages mobile-first and more spacious than the ERP.

## Branding assets

Use `assets/SMKC_NEW_LOGO_PNG.png` without recolouring, cropping, distortion, or unapproved effects. It is the same asset used by ERP login/header/favicon. No formal SVG or brand guide was discovered. Optimised derivatives require approval. Never copy internal screenshots or records.

Every image must be classified as genuine, illustrative, or AI-generated. Genuine school/student photos need ownership/consent metadata. Label illustrative/AI visuals visibly and never claim they show a real SMKC school, work, or outcome.

## Public site

The site must feel like a high-quality civic education programme rather than a dashboard. Use strong photography, editorial whitespace, large bilingual headings, school stories, verification context, and clear participation paths. Build homepage, about, school directory/profile, verified requirements/list/detail, alumni/CSR/volunteer forms, contribution enquiry, success stories, gallery, public impact dashboard, contact, HM login, HM dashboard, submission, and progress tracking. The adjacent `09_PUBLIC_WEBSITE_DESIGN.md` gives page details and image ratios.

All data is synthetic and visibly labelled sample/demo. “Verified,” “approved,” “funded,” and “completed” must not be used as real-world claims in the demo without supplied approved data.

## Headmaster workspace

Make it closely resemble ERP: sticky logo/language/profile header, grouped sidebar/drawer, off-white canvas, white cards, red primary actions, status pills, KPI cards, responsive tables, custom confirmation dialog, and Bootstrap Icons. Navigation and workflow are defined in `10_HM_PORTAL_DESIGN.md`. Use a mock adapter and deterministic sample accounts. Do not copy or connect legacy authentication.

## Future integration preparation

Put data access behind interfaces. Browser code calls same-origin `/api/happy-schools/...` mock route handlers. Keep a future adapter capable of calling the SMKC .NET API from the server only. Never expose API base URLs/keys/secrets to the browser. Use typed response envelopes, stable status enums, ISO timestamps, correlation IDs, pagination, version numbers, and idempotency keys in the proposed contracts.

The future production path is browser → Happy Schools Next.js/BFF → SMKC .NET API → dedicated Oracle module/storage. Public endpoints return only approved projections. HM/officer access is backend-enforced by role, school assignment, action, and workflow state.

## Existing functionality you may reference

ERP has user/department/menu-rights sources, employee directory/hierarchy, GAD proposal/remarks/work-order patterns, Accounts budget/report patterns, WCWC registration/document patterns, SMS-specific functions, dashboards/reports, and partial auditing. It does **not** have a verified Happy Schools, school master, Education workflow, HM, alumni, CSR, volunteer, contribution, or school-project module. Do not invent existing endpoints/tables.

## Architectural decisions not to change without approval

Next.js/React/TypeScript stack; Bootstrap Icons; ERP tokens/logo; bilingual requirement; same-origin BFF boundary; Oracle access only through backend; no production integration in demo; no real confidential data; no new production authentication; no database/API changes; no unlabelled synthetic/AI evidence; no new major UI framework.

## Quality bar

Meet WCAG 2.2 AA as the target: semantic structure, keyboard operation, visible focus, labels/errors, 44px touch targets, alt/captions, reduced motion, responsive zoom/reflow, and correct `lang`. Test English and Marathi at 320/375/768/1024/1440px. Run typecheck, lint, production build, tests, accessibility checks, secret scan, PII/sample-data audit, and broken-link check.

## Unknowns requiring confirmation

Authoritative 51-school data/IDs, Education department code, HM identity source, roles/segregation, workflow/status vocabulary, data visibility, consent/retention, storage/scanning, contribution/payment policy, certified metrics, Oracle/deployment baseline, production topology, brand/font licensing, photo approvals, and content governance.

When uncertain, keep the demo mocked, state the assumption, and add it to the decision log. Do not silently convert a proposal into a claimed existing capability.
