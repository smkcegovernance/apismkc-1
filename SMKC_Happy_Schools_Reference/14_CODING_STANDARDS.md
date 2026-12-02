# Coding standards

## Match the existing frontend

- Use Next.js App Router, React, TypeScript strict mode, Node 20+, server/client component boundaries, and npm workspaces conventions where applicable.
- Keep browser calls same-origin. Put backend URLs and service credentials only in server-side route handlers/environment.
- Preserve response envelope semantics and typed errors.
- Use CSS variables and CSS Modules/global classes consistent with the shell. The primary ERP shell does not use Tailwind.
- Retain Bootstrap Icons; use Bootstrap utilities only where already appropriate. Avoid a parallel visual system.
- Prefer small typed components, semantic HTML, native controls, accessible labels/status, and explicit loading/error/empty states.
- Keep English and Marathi strings out of structural JSX where practical. Persist language preference and set correct `lang` attributes.

## Data and API

- Demo repositories return synthetic typed fixtures and deterministic IDs; make the adapter boundary replaceable.
- Never call Oracle from Next.js. Future data flows through the .NET API/BFF boundary.
- Validate at UI, BFF, API, and database boundaries. Client validation is convenience, not security.
- Use ISO 8601 timestamps with timezone, integer minor units/decimal-safe money, stable public IDs, pagination, and explicit status enums.
- Do not invent existing endpoint/table names. Prefix proposals with “proposed” in documentation.

## Quality

- Test responsive layouts at 320/375/768/1024/1440px and both languages.
- Add unit tests for state/validation, integration tests for mock route handlers, and end-to-end tests for submit/return/resubmit/publish mock flows.
- Run typecheck, lint, production build, accessibility checks, broken-link scan, and secret/PII scan before demo deployment.
- Test keyboard-only use, focus order/dialog focus, 200% zoom, reduced motion, image labels, and Devanagari wrapping.

## Prohibited without approval

Changing ERP architecture/authentication, creating database objects, adding production APIs, connecting to production, using real records, introducing major frameworks, uploading confidential screenshots, or changing the official logo/brand tokens.

## Source conventions

The backend uses controller/service/repository separation, dependency resolution, parameterised Oracle calls, input validation, logging, and REST-style routes. Relevant guidance: `apismkc/.github/copilot-instructions.md`, `App_Start/SimpleDependencyResolver.cs`, controllers, services, repositories, and `Models/ApiResponse.cs`.
