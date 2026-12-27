---
inclusion: manual
---

# Happie — Azure Infrastructure

## Security Note

This file is included in the repository. Do NOT add secrets, connection strings, account keys, or deployment tokens here. Tenant IDs, subscription IDs, and resource names are not authentication secrets, but for a public repository it is best practice to omit them to reduce the attack surface (reconnaissance). Reference them by variable or retrieve them via CLI commands instead.

## Resource Naming Convention

All resources use the base name `happie` with suffixes:

| Resource | Naming Pattern |
|---|---|
| Resource Group | `rg-happie` |
| Storage Account | `happiestorage` |
| Key Vault | `happie-kv` |
| App Service Plan | `happie-plan` |
| Functions App | `happie-func` |
| Static Web App | `happie-swa` |

## Key Design Decisions

- **Static Web App tier**: Free. The Free tier does NOT support linked backends, so the frontend calls the Functions App directly (not via `/api/*` proxy). CORS is configured on the Functions App to allow the SWA hostname.
- **API base URL**: The production `Happie.Web/wwwroot/appsettings.json` points `ApiBaseUrl` directly to the Functions App hostname. If the Functions App name changes, update this file.
- **Bicep template**: Single file at `infra/main.bicep`. Deploys all resources except Table Storage tables (those require the separate `infra/create-tables.sh` script).
- **Region**: West Europe.

## Key Vault Secrets

| Secret | Description |
|---|---|
| `JwtSigningKey` | HMAC key for JWT signing |
| `TableStorageConnectionString` | Full connection string for the Storage Account |
| `VapidPublicKey` | VAPID public key for Web Push |
| `VapidPrivateKey` | VAPID private key for Web Push |
| `Sentry--Dsn` | Sentry Data Source Name for server-side error monitoring (read as `Sentry:Dsn`) |

The Key Vault configuration provider maps `--` in secret names to the `:` configuration separator, so `Sentry--Dsn` is read as `Sentry:Dsn`. Nested configuration keys must use `--` in secret names.

## Common Infrastructure Commands

### Login (tenant requires MFA)

```bash
az login --tenant <TENANT_ID>
```

### Deploy Bicep template

```bash
# Get the current connection string.
CONNECTION_STRING=$(az storage account show-connection-string --name happiestorage --resource-group rg-happie --query connectionString -o tsv)

# Deploy.
az deployment group create --resource-group rg-happie --template-file infra/main.bicep --parameters tableStorageConnectionString="$CONNECTION_STRING"
```

### Create Table Storage tables (idempotent)

```bash
bash infra/create-tables.sh happiestorage
```

### Retrieve GitHub secrets (if they need to be re-set)

```bash
# Static Web App deployment token.
az staticwebapp secrets list --name happie-swa --query "properties.apiKey" -o tsv

# Functions App publish profile.
az functionapp deployment list-publishing-profiles --name happie-func --resource-group rg-happie --xml
```

### Set a Key Vault secret

```bash
az keyvault secret set --vault-name happie-kv --name SecretName --value "secret-value"
```

## GitHub Actions Secrets

| Secret | Source |
|---|---|
| `AZURE_STATIC_WEB_APPS_API_TOKEN` | SWA deployment token (see command above) |
| `AZURE_FUNCTIONAPP_PUBLISH_PROFILE` | Functions publish profile XML (see command above) |

## Release Notes Commit-Back (`commit-release-notes` job)

The `Build and Deploy` workflow (`.github/workflows/deploy.yml`) stamps the unreleased release notes into an entry for the new version during `build-and-test` and uploads it as the `release-notes-entry` artifact. The `commit-release-notes` job then commits that entry back to `main`.

- **When it runs**: after `build-and-test`, `deploy-swa` and `deploy-functions` all succeeded, and only when the build produced an entry (`has_entry == 'true'`). A failed deployment never commits.
- **What it does**: checks out `main`, runs the `apply` command of `tools/ReleaseNotes/Happie.ReleaseNotesTool`, stages only `Happie.Web/wwwroot/release-notes.json`, and commits as `github-actions[bot]` with the message `Update release notes for <version> [skip ci]`, then pushes to `main`.
- **Nothing to commit**: when the entry is already applied, the job exits 0. Any other failure (`apply`, `git add`, `git commit`) fails the job.
- **Rejected push**: the job fetches, resets to `origin/main`, applies again and pushes once more. A second rejection fails the job.
- **Permission**: `permissions: contents: write` is set on this job only. All other jobs keep the default read-only token permissions. Do not widen it to the workflow level.

### Branch protection on `main`

Whether `main` is protected was not confirmed when this was written. Check it under repository Settings, Branches (or Rules, Rulesets).

- **If `main` is not protected**: no further setup is needed. The `GITHUB_TOKEN` with `contents: write` can push.
- **If `main` is protected** (required pull requests, required status checks or a push restriction): the push from `github-actions[bot]` is rejected, and the job fails after its retry. Add `github-actions[bot]` to the bypass list of the rule or ruleset (rulesets: Bypass list, GitHub Actions app; classic rules: allow the actor to bypass or push). The commit message contains `[skip ci]`, so the push does not start another deployment.

## Custom Domain

- **Domain**: `happie.dev` (registered via Cloudflare Registrar)
- **DNS**: Cloudflare DNS with CNAME flattening at the apex, proxy **disabled** (DNS only / grey cloud)
- **SSL**: Managed by Azure Static Web Apps (free certificate, auto-renewed)
- **Bicep**: The custom domain is declared as a `Microsoft.Web/staticSites/customDomains` resource in `infra/main.bicep`
- **Prerequisite**: The CNAME record must exist in Cloudflare DNS before deploying the Bicep template, otherwise Azure cannot validate domain ownership

## CORS Configuration

CORS is set in the Bicep template on the Functions App (`siteConfig.cors`):
- The SWA default hostname (production)
- `https://happie.dev` (custom domain)
- `http://localhost:5195` (local development)

If the domain changes, update the CORS allowed origins in `infra/main.bicep` and redeploy.
