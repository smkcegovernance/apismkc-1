# Development roadmap

## Phase 0 — decisions and content

Approve programme naming, brand/logo use, bilingual editorial ownership, list of 51 schools and authoritative IDs, privacy/consent policy, photography rights, demo success criteria, and required public disclosures.

## Phase 1 — design foundation (current scope)

Create the Next.js demo, import the supplied tokens, implement bilingual navigation, public header/footer, reusable components, sample data adapter, image provenance labels, and accessibility baseline. Build homepage, directory, school/requirement detail, registration/enquiry, stories/gallery, impact mock, HM login/workspace mock.

Exit gate: design review in English/Marathi, responsive and accessibility review, sample-data/imagery audit, production build, no secrets/PII, Vercel demo approval.

## Phase 2 — domain discovery (approval required)

Confirm school master ownership, HM identity/assignments, workflow roles/statuses, contribution policy, project/milestone definitions, audit/reporting obligations, retention, storage, and integration network constraints. Perform read-only Oracle/API inventory and threat model.

## Phase 3 — contracts and security (approval required)

Design versioned API/OpenAPI contracts, database model/migrations, public read projections, server sessions, RBAC/ABAC, upload pipeline, audit/outbox, idempotency/concurrency, observability, test environment, and data migration plan.

## Phase 4 — implementation and pilot (approval required)

Implement dedicated backend/database modules, Education ERP queues, HM production portal, public publication pipeline, notifications, reports, and a limited-school pilot. Run security, accessibility, performance, backup/restore, reconciliation, and operational training.

## Phase 5 — rollout

Roll out in controlled waves, monitor SLAs/errors/audit, verify public metrics, run content/photo governance, and maintain rollback/support plans.

## Open questions

1. What is the authoritative school list/ID and Education department code?
2. Who approves requirements, contributions, publications, and completion?
3. Will HM users reuse `ULBERP.USERDET` or use a separate identity realm?
4. What public data may be shown for schools, donors, children, and costs?
5. What document/media store and retention/virus-scanning service is approved?
6. Are contributions enquiries only, in-kind offers, or future financial payments?
7. Which metrics are official and how often are they certified?
8. What Oracle version and exact deployed object baseline exist?
9. What are production hosting/network/HA/DR/logging arrangements?
10. Is there a formal brand manual and a licensed Devanagari web font?
11. Can the 51 schools supply approved genuine photos and before/after evidence?
12. What WCAG target and Marathi content QA process are mandatory?
