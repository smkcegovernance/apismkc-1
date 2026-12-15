# SMKC e-Participation isolated API

This module is part of the root .NET Framework 4.5 `SmkcApi` web project. It runs on the same host, port, Swagger document, configuration, and publish output as the existing SMKC API.

## Isolation

- Module root: `C:\Users\ACER\source\repos\SMKC-ERP\apismkc`
- Module folders: `Controllers\EParticipation`, `Models\EParticipation`, `Repositories\EParticipation`, `Services\EParticipation`, `Security\EParticipation`
- Oracle schema: `WCWC`
- Oracle objects: `EP_*` only
- FTP root: `/e-participation`
- API namespace: `/api/v1/eparticipation`

## Configuration

Set environment/configuration values for:

- `OracleEpDb`
- `Ep_PortalClientId`
- `Ep_PortalClientSecretHash` (SHA-256 hex of the Vercel portal secret)
- `Ep_ApprovedOrigins`
- `Ep_FtpHost`
- `Ep_FtpPort`
- `Ep_FtpUser`
- `Ep_FtpPassword`
- `Ep_FtpBasePath`

The supplied `Web.config` contains placeholders and no real database or FTP secret.

## Database migration

Run, in order, with a DB user/role authorized for WCWC DDL:

1. `SQL\001_create_eparticipation_core.sql`
2. `SQL\002_create_eparticipation_security.sql`

The scripts create only `EP_*` objects and do not alter or drop existing WCWC objects. The current programme is seeded with registration disabled.

## Security

Public catalogue routes remain callable. Mutating application routes require `X-EP-Client-ID` and `X-EP-Client-Secret`. The secret is compared as a SHA-256 hash and must never be sent to browser JavaScript or stored in `NEXT_PUBLIC_*`.

## Build

```powershell
msbuild.exe SmkcApi.csproj /t:Build /p:Configuration=Debug /m
```
