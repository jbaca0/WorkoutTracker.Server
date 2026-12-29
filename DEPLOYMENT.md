# Deployment

| Environment | App Service | Status |
| --- | --- | --- |
| Dev | `WorkoutTracker-Server`, in resource group `WorkoutTracker-Dev` | Running |
| Production | Not created yet | **Promote to production** fails until it exists and the `PROD_` values below are set |

## How a change reaches production

1. Open a pull request into `master`. GitHub builds it, runs the tests, and starts it on an empty
   database to check the migrations. Nothing deploys.
2. Merge it. GitHub builds and tests `master`, saves the build, and deploys it to dev.
3. Try the change on dev, and note the run number (for example #12) in the Actions tab.
4. Open **Actions -> Promote to production -> Run workflow**, enter that number and run it.

Promoting deploys the saved build without rebuilding it, so production gets exactly what ran on dev.
The workflow refuses any run that did not come from `master` and deploy to dev successfully.
Changes that only touch Markdown files do not deploy.

After each deploy, the workflow waits until `/monitoring/status` reports the deployed commit. Builds
from run #4 and earlier do not report one, so do not promote those.

**Rolling back:** promote an older run. Builds are kept for 90 days, the most GitHub allows on a public
repository. This does not undo database
migrations, which run when the server starts, so copy the production database before promoting a
release that contains one.

## GitHub configuration

Repository-level, under **Settings -> Secrets and variables -> Actions**. GitHub environments are
not used, because they are unavailable on private repositories on GitHub Free.

| Kind | Dev | Production |
| --- | --- | --- |
| Variable | `DEV_AZURE_WEBAPP_NAME` | `PROD_AZURE_WEBAPP_NAME` |
| Variable | `DEV_APP_URL` | `PROD_APP_URL` |
| Secret | `DEV_AZURE_CLIENT_ID` | `PROD_AZURE_CLIENT_ID` |
| Secret | `DEV_AZURE_TENANT_ID` | `PROD_AZURE_TENANT_ID` |
| Secret | `DEV_AZURE_SUBSCRIPTION_ID` | `PROD_AZURE_SUBSCRIPTION_ID` |

App URLs start with `https://` and have no trailing slash.

Each environment has its own Azure identity, allowed to deploy only to its own app. Both need a
federated credential for `repo:jbaca0/WorkoutTracker.Server:ref:refs/heads/master`.

## App Service settings

| Setting | Value |
| --- | --- |
| `Jwt__Secret` | At least 32 bytes, different in each environment |
| `AdminSeed__Email`, `AdminSeed__Password` | The admin account to create at startup. Without them, none is created |

Neither app sets `ASPNETCORE_ENVIRONMENT`, so both run as `Production` and read the database path
`/home/WorkoutTracker.db` from `appsettings.Production.json`. If dev is ever switched to `Staging`,
set `ConnectionStrings__DefaultConnection` to that path too. Otherwise the database would sit in the
app folder, where a deploy could affect it.

Never share `Jwt__Secret` between environments: a login from dev would then work on production. The
server refuses to start without it.
