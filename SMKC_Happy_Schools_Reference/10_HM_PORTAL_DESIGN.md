# Headmaster portal design

## Proposed layout

Use the verified ERP shell pattern: 64px sticky header with logo/language/profile/logout, a department-style sidebar drawer, off-white workspace, white 14–16px cards, red focus/actions, and Bootstrap Icons. Source patterns: `AuthShell.tsx`, `DeptSidebar.tsx`, `DashboardPage.tsx`, `ErpPopup.tsx`, and `globals.css`.

### Navigation

- Overview
- School profile
- New requirement
- Drafts
- Submitted
- Returned for correction
- Approved / published
- Implementation progress
- Completion evidence
- Documents and photographs
- Notifications
- Reports

Show counts for actionable queues. On mobile, use the existing drawer behaviour and a floating open button; do not collapse workflow state into icons alone.

## Overview

Top row: school identity, profile completeness, last sync/review. KPI cards: draft, awaiting verification, returned, approved/in progress, completion pending. Follow with “Needs your attention,” recent activity, deadlines, and latest officer remarks.

## Submission pattern

1. Need and category
2. Current condition and evidence
3. Proposed outcome/scope
4. Estimate and urgency
5. Documents/photos
6. Preview, declaration, submit

Draft saving is explicit. Submission creates an immutable version for review; corrections create a new version rather than erasing audit history. Return comments are prominent and anchored to fields. Approved public copy is previewed separately from internal details.

## Status language

Proposed states: `DRAFT`, `SUBMITTED`, `UNDER_REVIEW`, `RETURNED`, `APPROVED`, `PUBLISHED`, `CONTRIBUTION_PROPOSED`, `CONTRIBUTION_ACCEPTED`, `IN_PROGRESS`, `COMPLETION_SUBMITTED`, `COMPLETED`, `REJECTED`, `ARCHIVED`. Confirm these with business owners before database/API design.

## Upload UX

Use native file input/drop zone, preview, filename/size/type, progress, retry, delete-before-submit, caption, capture date, and document classification. Proposed limits must be centrally configured. Strip unsafe metadata where policy requires; virus-scan server-side; authorise every download. Never expose storage paths.

## Reusable versus new

Directly adaptable: header, language context, sidebar, cards, KPIs, tables, modal, same-origin route-handler pattern. New: school domain components, workflow timeline, versioned comments, media labelling, notification centre, document policy, server-enforced HM-to-school binding, and audit trail.
