# API and database reference

## Verified relevant API surface

| Area | Backend prefix / Next route | Source |
|---|---|---|
| ERP auth | `/api/erp-auth` — login, profile, change-password, locked users, unlock | `Controllers/ErpAuthController.cs`; `app/api/erp-auth/*` |
| Departments | `/api/departments` and shell `/api/departments/active` | `Controllers/DepartmentsController.cs`; `Repositories/Departments/*` |
| User rights | `/api/user-rights` — for-user, all-users, save/clear/seed | `Controllers/UserRightsController.cs`; frontend routes |
| Employees | `/api/central-establishment-cell` — dashboard, directory, employee, hierarchy, strength, postings, orders/actions | central-establishment controller/repository and shell routes |
| GAD workflow | `/api/gad/work-proposals`, `/samaj`, `/work-order`, `/budget-cap` | GAD controllers/repositories |
| Accounts | `/api/accounts/budget-book`, `/bmt`, reports | Accounts controllers/repositories |
| WCWC forms/docs | `/api/women-child-welfare`, `/single-women`, `/disability` | WCWC controllers/repositories/services |
| Deposit workflow | `/api/deposits/account|bank|commissioner|consent` | Deposit controllers/repository; domain is unrelated to schools |

There are no verified Happy Schools/school/HM/alumni/CSR/volunteer/contribution endpoints.

## Verified referenced Oracle objects

- Identity/config: `ULBERP.USERDET`, `ULBERP.DEPARTMENTDET`, `ULBERP.ERP_DEPT_CONFIG`, `ULBERP.ERP_USER_RIGHTS`; procedures `SP_ERP_*` and admin lock procedures referenced by repository code.
- Employees: `EMPPMS2160926.PMSCEMPJOBDET`, `PMSDEPARTMENTDET`, `PMSDESIGNATIONDET_NEW`, `PMSEMPLOYEEBIODATADET`.
- GAD: `GADQUOTATIONORDERSDET`, `GADTENDERORDERSDET`, `GADWORKORDERSDET`, `GADBUDGETCAPDET`, history/contractor/sanction/signing objects; ABAS budget/bill objects.
- WCWC: `TBL_WCWC_REGISTRATIONS`, `TBL_WCWC_REG_DOCUMENTS`, `VW_WCWC_REGISTRATION_SUMMARY`, `WCWC.TXN_WCWC_SINGLE_WOMEN_REG`, document/scheme tables, `SP_WCWC_*` procedures.
- Deposit repository artifacts: `ABAS.TBL_BANKS`, `TBL_REQUIREMENTS`, `TBL_QUOTES`, consent documents, role-specific procedures.

Object names above are source-verified references, not live deployment confirmation.

## Proposed new API groups

`/api/happy-schools/public/*` for approved projections; `/hm/*` for scoped drafts/evidence; `/education/*` for verification/approval; `/contributions/*` for private interest review; `/commissioner/*` for aggregates; `/media/*` for authorised upload/download. Version externally consumed contracts from the outset.

## Proposed logical data model

`SCHOOL`, `SCHOOL_PROFILE_VERSION`, `HM_SCHOOL_ASSIGNMENT`, `REQUIREMENT`, `REQUIREMENT_VERSION`, `REQUIREMENT_DECISION`, `REQUIREMENT_PUBLICATION`, `CONTRIBUTOR_ORG`, `CONTRIBUTION_INTEREST`, `CONTRIBUTION_DECISION`, `PROJECT`, `PROJECT_MILESTONE`, `PROGRESS_UPDATE`, `MEDIA_ASSET`, `COMPLETION_SUBMISSION`, `AUDIT_EVENT`, `NOTIFICATION_OUTBOX`.

Names are illustrative. Confirm schema ownership, keys, retention, privacy classification, workflow, and Oracle version before DDL. Do not create these objects during the design phase.

## Database limitations

No live schema discovery was executed. The workspace README states Oracle/database details but is not sufficient to verify current version, object validity, grants, row counts, constraints, indexes, jobs, or deployed revision. Before integration, perform read-only `ALL_*` discovery under a least-privilege account and reconcile it to migration/source control.
