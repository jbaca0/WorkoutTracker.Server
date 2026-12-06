# Deployment

The server deploys through `.github/workflows/deploy-server.yml` using a
**build once, deploy many** pipeline.

## How a change reaches production

1. Open a PR against `master`. The `build` job runs (build + test) but nothing
   deploys.
2. Merge to `master`. The `build` job produces a single published artifact.
3. `deploy-dev` deploys that artifact to the dev App Service automatically.
4. `deploy-prod` starts and **pauses**, waiting for a manual approval.
5. Verify the dev environment. When satisfied, open the run in the Actions tab
   and choose **Review deployments -> Approve**.
6. The same artifact — not a rebuild — is deployed to production.

Nothing reaches production without that approval. Pending deployments expire
after 30 days.

## Why the artifact is never rebuilt

Both deploy jobs `download-artifact` the output of one `build` job. If
production rebuilt from source, it would be a different set of bits from the
ones verified in dev (fresh restore, different build inputs), and the
verification would guarantee nothing. This is also why there is no `dev`
branch: environments are a deployment concern, not a branching one.

## Required GitHub configuration

Create two environments under **Settings -> Environments**: `dev` and
`production`.

### Per-environment variables

| Variable | dev | production |
| --- | --- | --- |
| `AZURE_WEBAPP_NAME` | the dev App Service name | `WorkoutTracker-Server` |
| `APP_URL` | dev base URL | `https://workouttracker-server-bdhcbvhgbaevgtck.westus2-01.azurewebsites.net` |

### Per-environment secrets

| Secret | Purpose |
| --- | --- |
| `AZURE_CLIENT_ID` | Federated (OIDC) identity for that environment |
| `AZURE_TENANT_ID` | Entra tenant |
| `AZURE_SUBSCRIPTION_ID` | Target subscription |

Scoping these per environment means a workflow mistake cannot deploy to
production using dev's identity, or the reverse.

These replace the repo-level secrets the previous workflow used
(`AZUREAPPSERVICE_CLIENTID_…`, `AZUREAPPSERVICE_TENANTID_…`,
`AZUREAPPSERVICE_SUBSCRIPTIONID_…`). Copy the existing values into the
`production` environment; the dev App Service needs its own federated
credential.

### Protection rules

On the `production` environment:

- **Required reviewers** — add yourself. This is what creates the approval gate.
- **Deployment branch policy** — restrict to `master`, so no other branch can
  reach production even via `workflow_dispatch`.

## Application configuration

Runtime configuration lives in each App Service's own app settings, never in
tracked files. `Jwt__Secret` and `AdminSeed__*` must be set per environment,
and the two environments must not share a `Jwt__Secret` — a token minted by dev
must not authenticate against production.

`Jwt__Secret` must be at least 32 bytes; the app throws at startup otherwise.
Nothing outside the server ever needs its value, so generate it and never
record it:

```bash
az webapp config appsettings set \
  --name <app-name> --resource-group <rg> \
  --settings Jwt__Secret="$(openssl rand -base64 48)" -o none
```

The `-o none` matters: this command otherwise echoes every app setting,
including the value just set.
