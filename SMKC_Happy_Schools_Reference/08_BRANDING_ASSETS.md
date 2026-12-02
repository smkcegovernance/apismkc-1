# Branding assets

## Verified inventory

| Asset | Source | Format / size | Status |
|---|---|---|---|
| SMKC logo | `smkc-erp/apps/smkc-erp-shell/public/assets/SMKC_NEW_LOGO_PNG.png` | PNG, ~536 KiB | Used for favicon, login, and header; copied to `assets/` |
| Legacy Indic font | `smkc-erp/apps/smkc-erp-shell/public/fonts/DVBWYG3N.TTF` | TTF, ~50 KiB | Present but not loaded by the core shell; licence/encoding unknown; not copied |

No separate SVG emblem, formal brand manual, illustration library, background graphic set, or approved school photo library was found in the primary shell public directory.

## Naming

Verified English product metadata: “SMKC ERP” and “SMKC Enterprise Resource Planning” in `app/layout.tsx`. Bilingual corporation naming is supplied by `app/lib/i18n/translations.ts`. Final public naming for the programme must be approved by SMKC content owners; retain the user-provided Marathi programme title as project copy, not as a newly verified legal name.

## Reuse guidance

- The logo is free of confidential data and technically safe to include in a public demo, subject to normal municipal brand approval.
- Keep transparent padding/aspect ratio; do not recolour or crop the emblem.
- Derive an optimised WebP/AVIF only from an approved master, retaining PNG fallback.
- Do not publish source screenshots that expose employee names, user IDs, case numbers, citizen records, internal hostnames, or browser chrome.
- Genuine school photography must have documented ownership/consent, caption, school identity, capture date, and accessibility alt text.
- AI/illustrative imagery must be visibly labelled “Illustrative image / AI-generated visual” and never presented as a real SMKC school, student, completed work, or measured impact.

## Recommended asset manifest

For each public image store: `id`, `type` (`genuine|illustrative|ai`), `schoolId`, `captionEn`, `captionMr`, `altEn`, `altMr`, `credit`, `consentReference`, `capturedAt`, `approvedAt`, `usageExpiry`, `focalPoint`, and derivatives. Never place consent documents in the public repository.
