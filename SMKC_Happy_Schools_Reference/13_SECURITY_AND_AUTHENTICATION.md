# Security and authentication

## Verified current behaviour

The shell authenticates through `/api/erp-auth/login`, then constructs an eight-hour client-side session and stores it in browser storage. The generated token is client-created, not a backend-issued access token. Permission data is fetched and cached client-side. The client API helper looks in `sessionStorage` while the auth package saves the session in `localStorage`, creating an implementation mismatch.

The Next.js server client protects backend credentials by adding HMAC headers server-side. The .NET message handler validates API key/timestamp/signature concepts, includes public endpoint prefixes, and emits security headers/logs. The source also contains development key material, a signature-mismatch path that does not currently reject, and broad public-prefix exemptions. Values are intentionally omitted here. These are high-priority findings for the security owner; do not reproduce them in Happy Schools.

Sources: `packages/auth/src/index.ts`; `packages/api-client/src/{client,server,hmac}.ts`; `Security/ApiKeyAuthenticationHandler.cs`; `Security/SecurityHelper.cs`; `app/lib/permissions.ts`.

## Demo rules

Use fake accounts or a clearly labelled mock mode. Do not embed API keys, Oracle credentials, private addresses, real user IDs, or production cookies. Do not simulate a real payment. Treat all sample school/contact/donor data as synthetic.

## Production target (proposed)

- Server-issued, short-lived, signed sessions in `HttpOnly`, `Secure`, `SameSite` cookies; CSRF protection for mutations.
- Approved identity/password policy and optional MFA for HM/officers; never Base64 as password protection.
- Backend-enforced RBAC/ABAC: role + department + school assignment + action + record state.
- Separate service authentication between BFF and API; key rotation, replay protection, strict signature rejection, and no test material in source.
- Rate limiting at edge/API, schema validation, payload/file limits, malware scanning, content-type sniff protection, and safe filenames.
- Audit actor, action, target, prior/new version hashes, timestamp, correlation ID, client context, and reason; append-only controls.
- Public/private data projections, consent/retention workflow, encryption in transit/at rest, backup/restore tests, incident monitoring.

## Roles to confirm

`PUBLIC`, `HM`, `EDUCATION_REVIEWER`, `EDUCATION_APPROVER`, `CSR_REVIEWER`, `PROJECT_MONITOR`, `COMMISSIONER_VIEWER`, `SYSTEM_ADMIN`, and audit/report roles. Define segregation of duties: submitter cannot approve the same requirement; contribution acceptance and completion verification need explicit authority.

## Security gate before integration

Resolve the current authentication findings, inventory public endpoints, remove source-held secrets/test keys, confirm TLS/network topology, threat-model uploads and PII, establish privacy/retention rules, and conduct code/security testing. This package does not authorise or implement those changes.
