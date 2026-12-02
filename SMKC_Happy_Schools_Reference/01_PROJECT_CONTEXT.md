# Project context

## Goal

Design a public, bilingual Happy Schools experience for 51 municipal schools while retaining the recognisable SMKC ERP brand and preparing for a later, separately approved integration.

Current authorised phase: public redesign, ERP-compatible UI, sample data, interactive mock behaviour, educational imagery, and a Vercel demonstration. Production API/database/authentication work is outside scope.

## Evidence classification

- **Verified**: directly observed in the inspected source file.
- **Repository artifact**: represented in SQL/docs but not verified against a live database.
- **Proposed**: recommended for Happy Schools; not present today.
- **Unknown**: requires owner, security, legal, content, or operational confirmation.

## Repositories inspected

- `smkc-erp`: npm workspaces containing the Next.js shell, department apps, and shared packages.
- `apismkc`: ASP.NET Web API 2 application, repositories/services/security filters, Oracle access, and document storage implementations.
- `SMKC Oracle Project`: Oracle DDL/PLSQL/query workspace spanning deposit management, disability registration, GAD, BMT, and other maintenance scripts.

No `AGENTS.md` was found in the three inspected roots. `apismkc/.github/copilot-instructions.md` identifies .NET Framework 4.5, REST conventions, request signing, validation, logging, and Windows Server 2012 R2 as project constraints. This package supplies its own `AGENTS.md` for downstream work.

## Non-negotiable phase restrictions

Do not modify ERP code or database objects; do not connect the demo to production; do not change current authentication; do not deploy ERP changes; do not use genuine confidential school/employee/citizen data. Use synthetic records and visibly mark illustrative/AI imagery.

## Source anchors

- `smkc-erp/package.json`
- `smkc-erp/apps/smkc-erp-shell/package.json`
- `smkc-erp/apps/smkc-erp-shell/app/globals.css`
- `smkc-erp/apps/smkc-erp-shell/app/layout.tsx`
- `smkc-erp/apps/smkc-erp-shell/app/components/AuthShell.tsx`
- `smkc-erp/packages/api-client/src/{client,server,hmac}.ts`
- `apismkc/SmkcApi.csproj`, `apismkc/packages.config`
- `apismkc/App_Start/WebApiConfig.cs`
- `apismkc/Security/ApiKeyAuthenticationHandler.cs`
- `apismkc/Repositories/OracleConnectionFactory.cs`
- `SMKC Oracle Project/README.md`
