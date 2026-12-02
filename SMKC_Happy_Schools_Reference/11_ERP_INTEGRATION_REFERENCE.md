# ERP integration reference

## Existing capability matrix

| Capability | Verified existing evidence | Reuse / limitation |
|---|---|---|
| User authentication | `ErpAuthController.cs`, `ErpAuthRepository.cs`, `ULBERP.USERDET`, ERP login route | Legacy password/session model; not sufficient as-is for public/HM production |
| Departments | `DepartmentsController.cs`, `DepartmentsRepository.cs`, `ULBERP.DEPARTMENTDET`, `ERP_DEPT_CONFIG` | Bilingual department source; no Education/Happy Schools config verified |
| Menu permissions | `UserRightsController.cs`, `UserRightsRepository.cs`, `ULBERP.ERP_USER_RIGHTS`, frontend `permissions.ts` | Menu visibility model; currently heavily client-controlled |
| Employee master | Central Establishment controllers/repository; PMS employee/job/department/designation tables | Useful for authorised officer lookup; contains confidential HR data |
| Work proposals/approvals | GAD work proposal routes/repositories and Accounts/Audit remarks UI | Pattern reference only; not a school-requirement workflow |
| Financial management | Accounts budget book/BMT/budget cap routes and ABAS/GAD objects | Potential later reference for sanctioned estimates; do not couple demo |
| Document storage | WCWC FTP/network storage; deposit network/FTP/Google Drive implementations | Multiple inconsistent backends; needs a Happy Schools storage decision |
| Notifications | SMS sender and disability OTP/status SMS paths | No general notification centre/event bus verified |
| MIS/reporting | Dashboard/report routes and printable/export utilities | Reusable presentation patterns; school metrics absent |
| Audit logging | Trace/Event Log, selected history tables and workflow timestamps | No unified immutable cross-module audit service verified |
| School/Education master | None found | New, requires authoritative data owner and identifiers |
| Alumni/CSR/volunteer | None found | New domain, consent/privacy/verification required |

## Proposed workflow integration

1. HM authenticates through an approved server-side identity flow and is bound to one or more school IDs.
2. Happy Schools BFF validates/normalises a draft and sends it to a dedicated backend endpoint.
3. Backend writes a versioned requirement and audit event in a dedicated schema/module.
4. Education officer queue is populated by role/school jurisdiction.
5. Officer decision records reason, actor, timestamp, version, and optional field comments.
6. Only an approved publishable projection is exposed to public endpoints.
7. Interest submissions create private contribution proposals; public site never exposes donor PII.
8. Officer acceptance links contribution, milestones, and responsible parties.
9. HM posts progress evidence against milestones.
10. Completion evidence is submitted as a versioned package.
11. Officer verifies completion; audit event is immutable.
12. A public projection and Commissioner aggregate refresh after approval.

## Boundary rules

Use browser → Next.js same-origin route → .NET API → Oracle. Keep service credentials server-side. Separate public read models from internal workflow records. Enforce roles and school scope on the backend, not only in React. Use idempotency keys for submissions, optimistic concurrency/version numbers for corrections, and correlation IDs across BFF/API/audit logs.

Do not reuse the deposit `TBL_REQUIREMENTS` object for school needs: it models bank deposit quotes, not educational development. Reuse only its lifecycle ideas after domain review.
