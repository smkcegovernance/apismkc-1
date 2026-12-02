# ERP architecture

## Verified stack

| Layer | Technology | Verified version/source |
|---|---|---|
| Web shell | Next.js App Router | lockfile 15.5.14; `apps/smkc-erp-shell` |
| UI runtime | React / React DOM | lockfile 19.2.4 |
| Language | TypeScript | lockfile 5.9.3, strict mode |
| Styling | Custom global CSS, CSS Modules, Bootstrap utilities | `globals.css`; Bootstrap 5.3.8 |
| Icons | Bootstrap Icons | 1.13.1 |
| Backend | ASP.NET Web API 2 on .NET Framework | project targets v4.5; Web API 5.2.3 |
| JSON | Newtonsoft.Json | NuGet 13.0.4 |
| Oracle driver | Oracle.ManagedDataAccess | NuGet 12.2.1100 / assembly 4.122.1.0 |
| Database | Oracle, multiple schemas | repository SQL and connection-factory usage; live version not verified |
| Target server | Windows Server 2012 R2 | `apismkc/.github/copilot-instructions.md` |

The NuGet packages carry mixed `net45`/`net462` metadata while the project declares v4.5; confirm the effective build target before any backend modernisation.

## Frontend structure

`smkc-erp` is an npm-workspaces monorepo. The principal shell is `apps/smkc-erp-shell`. Shared packages are `@smkc/auth`, `api-client`, `config`, `types`, `ui`, and `utils`. The `@smkc/ui` package is currently a placeholder rather than a mature component library. Department pages live directly under the shell's App Router tree. A separate deposit-manager process is reverse-proxied under `/depositmanager` by `next.config.ts`.

## API communication

Browser components call same-origin `/api/*` Next.js route handlers. Server-side handlers use `@smkc/api-client`, read the backend URL and HMAC material from server environment variables, and add `X-API-Key`, `X-Timestamp`, and `X-Signature`. The signature input is method + path/query + body + timestamp + API key. API responses generally use `{ success, message, data, errorCode }` envelopes.

## Database architecture

The .NET repositories use ODP.NET and named connections for multiple Oracle schemas/domains, including ULBERP (users/departments/rights), ABAS (accounts/deposits), GAD, WCWC, website/public services, and employee/PMS data. Data access mixes stored procedures/ref cursors and parameterised SQL. SQL scripts in `SMKC Oracle Project` are development artifacts; deployment status was not verified.

## Deployment topology

```mermaid
flowchart LR
  Public[Citizen / Alumni / CSR browser]
  HM[Headmaster browser]
  Staff[ERP staff browser]
  Next[Happy Schools Next.js\nPublic UI + HM UI]
  BFF[Next.js route handlers\nserver-only BFF]
  API[SMKC ASP.NET Web API 2\nWindows/IIS]
  Oracle[(Oracle schemas\nULBERP / GAD / WCWC / ABAS / PMS)]
  Files[(Approved object/document storage)]

  Public --> Next
  HM --> Next
  Staff --> ERP[Existing SMKC ERP Next.js shell]
  Next --> BFF
  ERP --> ERPBFF[ERP Next.js route handlers]
  BFF -->|future HTTPS + service auth| API
  ERPBFF -->|HMAC headers| API
  API --> Oracle
  API --> Files
```

For the current demonstration, stop at mock adapters inside the Happy Schools application. Do not send traffic to the API.

## Environments

- Development: Node 20+; Next development processes; backend typically IIS/IIS Express-compatible .NET Framework.
- Demonstration: Vercel is authorised only for mock/sample UI. Secrets and private network addresses must not be present.
- Production: exact hosting, network path, TLS termination, Oracle version, backup/DR, monitoring, and deployment pipeline remain unverified.

## Source anchors

`smkc-erp/package.json`; `apps/smkc-erp-shell/next.config.ts`; `packages/api-client/src/server.ts`; `packages/api-client/src/hmac.ts`; `apismkc/SmkcApi.csproj`; `apismkc/packages.config`; `Repositories/*`; `SMKC Oracle Project/README.md`.
