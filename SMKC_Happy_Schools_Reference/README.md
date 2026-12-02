# SMKC Happy Schools Reference Package

Research snapshot prepared 2 December 2026 from the local `smkc-erp`, `apismkc`, and `SMKC Oracle Project` workspaces. It is a design and architecture handover only. No ERP application code, Oracle object, API configuration, or deployment was changed.

## Executive summary

The current ERP is a TypeScript/React/Next.js monorepo whose browser code calls Next.js route handlers. Those handlers act as a backend-for-frontend (BFF) and call a legacy ASP.NET Web API using server-side HMAC headers. The .NET API uses ODP.NET to reach several Oracle schemas. The visual language is custom CSS plus Bootstrap Icons and selected Bootstrap table/form utilities—not Tailwind or a third-party React component suite.

The verified brand core is Sangli Red `#C0392B`, Miraj Gold `#D4AF37`, Kupwad Coral `#E74C3C`, a Segoe UI/system font stack, light neutral surfaces, rounded white cards, restrained shadows, and department-specific accent colours. Dark mode is not implemented.

No Happy Schools, school master, education workflow, Headmaster, alumni, CSR, volunteer, or contribution API/database module was found in the inspected source. Those capabilities are proposals in this package, not existing functionality.

## Contents

- `01_PROJECT_CONTEXT.md` — scope, evidence method, verified/unknown conventions
- `02_ERP_ARCHITECTURE.md` — repositories, stack, environments, architecture diagram
- `03_UI_UX_DESIGN_SYSTEM.md` — visual system and component standards
- `04_DESIGN_TOKENS.json` — portable tokens
- `05_THEME_VARIABLES.css` — reusable light theme variables and public-site extensions
- `06_TYPOGRAPHY.md` — verified fonts and bilingual guidance
- `07_COMPONENT_LIBRARY.md` — actual component patterns and reuse map
- `08_BRANDING_ASSETS.md` — logo/font inventory and reuse rules
- `09_PUBLIC_WEBSITE_DESIGN.md` — page-by-page public experience
- `10_HM_PORTAL_DESIGN.md` — ERP-compatible Headmaster workspace
- `11_ERP_INTEGRATION_REFERENCE.md` — module matrix and proposed workflow
- `12_API_AND_DATABASE_REFERENCE.md` — verified routes/objects and gaps
- `13_SECURITY_AND_AUTHENTICATION.md` — current state, risks, target controls
- `14_CODING_STANDARDS.md` — implementation constraints
- `15_DEVELOPMENT_ROADMAP.md` — approval-gated phases
- `16_CHATGPT_HANDOVER.md` — self-contained instructions for the next agent
- `AGENTS.md` — guardrails for agents working from this package
- `component-examples/` — portable React/CSS examples
- `assets/` — sanitised reusable public branding assets
- `screenshots/README.md` — screenshot status and safe-capture checklist

## Evidence and limitations

Source references are workspace-relative and use repository prefixes such as `smkc-erp/...`. Source was inspected statically; no live Oracle queries were run and no production endpoint was called. Database scripts prove repository intent, not that every object is deployed. The Vercel demo URL could not be read by the available web/browser tooling, so no claim in this package depends on its visual state.

Configuration values, credentials, test keys, tokens, connection strings, private host details, and personal records are intentionally excluded. The source contains sensitive configuration/security material; do not copy it into a demo or public repository.
