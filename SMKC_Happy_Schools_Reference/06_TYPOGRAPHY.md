# Typography

## Verified implementation

The main ERP shell sets `font-family: 'Segoe UI', system-ui, -apple-system, sans-serif` on `body` in `apps/smkc-erp-shell/app/globals.css:41-47`. It does not load a web font in `layout.tsx` and does not use `next/font`.

The shell uses weights 300–800, with 500–700 dominant. Common UI sizes are 0.68–0.85rem for metadata/labels, 0.875–1rem for body/control text, 1.2–1.6rem for section/page headings, and up to 2.75rem for large status icons. Line heights range roughly 1.2 for display text to 1.6 for descriptions. Uppercase kickers use 0.05–0.12em letter spacing; large English headings sometimes use -0.02em to -0.03em.

`public/fonts/DVBWYG3N.TTF` exists, but the core shell does not register it with `@font-face`. Backend converters (`Utils/DvbwConverter.cs`, `IsmMarathiConverter.cs`, `LegacyIndicConverter.cs`) indicate legacy Indic-text compatibility; this does not establish the TTF's licensing or suitability for a new public site.

## Bilingual recommendation (proposed)

Keep Segoe UI/system fonts for English compatibility. For modern Unicode Marathi, use an approved Devanagari web font such as Noto Sans Devanagari with `Nirmala UI` and `Mangal` fallbacks. Confirm branding and font licensing before bundling. Do not use legacy encoded glyph fonts for newly authored content.

Set the document language and switches correctly (`lang="en"`, `lang="mr"`), avoid aggressive negative tracking on Devanagari, allow 1.55–1.7 line height for Marathi body text, and test conjuncts, numerals, mixed English/Marathi labels, 200% zoom, and narrow mobile wrapping.

## Suggested hierarchy for Happy Schools

| Role | Desktop | Mobile | Weight / line height |
|---|---:|---:|---|
| Hero display | 48–64px | 36–44px | 800 / 1.08–1.15 |
| Page H1 | 40–48px | 32–38px | 800 / 1.15 |
| Section H2 | 28–36px | 26–30px | 700–800 / 1.2 |
| Card H3 | 18–22px | 18–20px | 700 / 1.3 |
| Body | 16–18px | 16px | 400 / 1.6 |
| UI label | 12–14px | 13–14px | 600–700 / 1.4 |

This public hierarchy is a proposed extension; it deliberately scales beyond the compact ERP dashboard typography.
