# Azure Free Tier deployment guide

Target architecture (all free):

| Component | Azure service | Tier |
|---|---|---|
| Web API | Azure App Service (Linux, .NET 8) | **F1 Free** |
| Database | Azure SQL Database (serverless GP) | **Free offer** (auto-pause when monthly free limit is used) |
| React SPA | Azure Static Web Apps | **Free** |
| Monitoring | App Service logs + Application Insights | Free allowance |

> Commands below use **bash** (Azure Cloud Shell, macOS, Linux, WSL or Git Bash). In PowerShell replace `\` line continuations with `` ` `` and `VAR=value` with `$VAR="value"`.
> Resource names must be globally unique – add your initials, e.g. `-shourya`.

---

## 0. Prerequisites

```bash
az login
az account show --output table          # confirm the right subscription

# Variables – change the suffix to something unique
SUFFIX=shourya01
RG=rg-xyz-events
LOCATION=centralindia
SQL_SERVER=sql-xyz-events-$SUFFIX
SQL_DB=xyzeventsdb
SQL_ADMIN=xyzadmin
SQL_PASSWORD='<Strong-Pa55word!>'        # keep this out of git
PLAN=asp-xyz-events
API_APP=xyz-events-api-$SUFFIX
SWA_APP=xyz-events-web-$SUFFIX
SWA_LOCATION=eastasia                    # SWA regions: eastasia, westeurope, eastus2, centralus, westus2
```

Before the first deployment, **generate and commit the EF Core migration** (see README → *EF Core migrations*). The API applies migrations automatically at startup.

---

## 1. Resource group + Azure SQL (free database)

### Portal
1. **Resource groups → Create** → name `rg-xyz-events`, region *Central India*.
2. Open <https://aka.ms/azuresqlhub> → **Try Azure SQL Database for free** (banner "Free offer applied!").
3. Database name `xyzeventsdb`; **Server → Create new**: unique name, *SQL authentication*, admin login + password.
4. *Behavior when free limit reached* → **Auto-pause the database until next month**.
5. **Networking** tab → Connectivity *Public endpoint* → **Allow Azure services and resources to access this server = Yes** (and optionally *Add current client IP*).
6. Review + create.

### CLI

```bash
az group create --name $RG --location $LOCATION

az sql server create \
  --name $SQL_SERVER --resource-group $RG --location $LOCATION \
  --admin-user $SQL_ADMIN --admin-password "$SQL_PASSWORD"

# Free offer database (serverless General Purpose, auto-pauses when the monthly free amount is used)
az sql db create \
  --resource-group $RG --server $SQL_SERVER --name $SQL_DB \
  --edition GeneralPurpose --compute-model Serverless --family Gen5 --capacity 2 \
  --use-free-limit --free-limit-exhaustion-behavior AutoPause

# Firewall: allow Azure services (0.0.0.0 is the special "Azure services" rule)
az sql server firewall-rule create \
  --resource-group $RG --server $SQL_SERVER --name AllowAzureServices \
  --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0

# (optional) allow your own machine, e.g. to run `dotnet ef database update` or SSMS
MY_IP=$(curl -s https://api.ipify.org)
az sql server firewall-rule create --resource-group $RG --server $SQL_SERVER \
  --name AllowMyIp --start-ip-address $MY_IP --end-ip-address $MY_IP
```

Connection string (ADO.NET):

```bash
SQL_CONN="Server=tcp:$SQL_SERVER.database.windows.net,1433;Initial Catalog=$SQL_DB;Persist Security Info=False;User ID=$SQL_ADMIN;Password=$SQL_PASSWORD;MultipleActiveResultSets=False;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"
```

> The free database auto-pauses after inactivity; the first request after a pause can take ~30–60 s. The API uses `EnableRetryOnFailure`, and the CD smoke test retries `/health`.

---

## 2. App Service (F1) for the Web API

### Portal
1. **App Services → Create → Web App**: name `xyz-events-api-<suffix>`, *Publish: Code*, *Runtime stack: .NET 8 (LTS)*, *OS: Linux*, region *Central India*.
2. **Pricing plan → Create new** → *Free F1*.
3. After creation: **Settings → Environment variables → App settings** → add the settings from the table below → **Apply**.
4. **Settings → Configuration → General settings** → *SCM Basic Auth Publishing Credentials* = **On** (needed for the publish profile) → Save.

### CLI

```bash
az appservice plan create --name $PLAN --resource-group $RG --location $LOCATION --sku F1 --is-linux

az webapp create --name $API_APP --resource-group $RG --plan $PLAN --runtime "DOTNETCORE:8.0"

az webapp config set --name $API_APP --resource-group $RG --https-only true   # (also: --ftps-state Disabled)

# Strong random JWT key (64 chars)
JWT_KEY=$(openssl rand -base64 48)

az webapp config appsettings set --name $API_APP --resource-group $RG --settings \
  ASPNETCORE_ENVIRONMENT=Production \
  ConnectionStrings__DefaultConnection="$SQL_CONN" \
  Database__Provider=SqlServer \
  Jwt__Key="$JWT_KEY" \
  Jwt__Issuer=EventManagement.API \
  Jwt__Audience=EventManagement.Client \
  FrontendUrl="https://<your-swa-hostname>" \
  SeedAdmin__Email="admin@yourdomain.com" \
  SeedAdmin__Password='<Strong-Admin-Pa55>' \
  Swagger__Enabled=true

# Allow publish-profile deployments (SCM basic auth)
az resource update --resource-group $RG --namespace Microsoft.Web --resource-type basicPublishingCredentialsPolicies \
  --parent sites/$API_APP --name scm --set properties.allow=true
```

| App setting | Example | Notes |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | `Server=tcp:...` | Azure SQL connection string |
| `Database__Provider` | `SqlServer` | default, can be omitted |
| `Jwt__Key` | 64 random chars | **secret**, ≥ 32 chars |
| `Jwt__Issuer` | `EventManagement.API` | |
| `Jwt__Audience` | `EventManagement.Client` | |
| `FrontendUrl` | `https://<swa>.azurestaticapps.net` | CORS origin(s), comma separated, no trailing `/` |
| `SeedAdmin__Email` / `SeedAdmin__Password` | | SuperAdmin created on first start |
| `Swagger__Enabled` | `true` | optional – handy for the demo |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | | added in step 4 |

> F1 limits: 60 CPU-minutes/day, no *Always On* (the app sleeps after ~20 min idle → slow first request), no deployment slots. Slots/staging need the Standard (S1) tier – mention this in your presentation as the production upgrade path.

---

## 3. Static Web App (Free) for the React frontend

### Portal
1. **Static Web Apps → Create**: name `xyz-events-web-<suffix>`, *Plan: Free*, region *East Asia*.
2. *Deployment details*: choose **Other** (the repo's `cd.yml` deploys it, so Azure does not add its own workflow).
3. After creation, copy the **URL** (e.g. `https://happy-river-0a1b2c3.azurestaticapps.net`) and **Manage deployment token**.

### CLI

```bash
az staticwebapp create --name $SWA_APP --resource-group $RG --location $SWA_LOCATION --sku Free

SWA_HOST=$(az staticwebapp show --name $SWA_APP --resource-group $RG --query defaultHostname -o tsv)
SWA_TOKEN=$(az staticwebapp secrets list --name $SWA_APP --resource-group $RG --query properties.apiKey -o tsv)
echo "Frontend: https://$SWA_HOST"

# Point the API's CORS at the real frontend URL
az webapp config appsettings set --name $API_APP --resource-group $RG --settings FrontendUrl="https://$SWA_HOST"
```

`VITE_API_BASE_URL` is baked into the bundle at build time by `cd.yml` from the repository variable (`https://<api-app>.azurewebsites.net`). SPA deep links work thanks to `public/staticwebapp.config.json` (`navigationFallback`).

---

## 4. Monitoring – logs, Application Insights, `/health`

```bash
# App Service application logging (filesystem, auto-off after 12 h)
az webapp log config --name $API_APP --resource-group $RG \
  --application-logging filesystem --level information --web-server-logging filesystem

# Live log stream
az webapp log tail --name $API_APP --resource-group $RG

# Application Insights (workspace-based)
az extension add --name application-insights --upgrade
az monitor log-analytics workspace create --resource-group $RG --workspace-name law-xyz-events --location $LOCATION
AI_CONN=$(az monitor app-insights component create --app ai-xyz-events --location $LOCATION --resource-group $RG \
  --application-type web --workspace law-xyz-events --query connectionString -o tsv)
az webapp config appsettings set --name $API_APP --resource-group $RG \
  --settings APPLICATIONINSIGHTS_CONNECTION_STRING="$AI_CONN"
```

Portal alternative: App Service → **Monitoring → Application Insights → Turn on** (creates the resource and sets the connection string).

Verify:

```bash
curl https://$API_APP.azurewebsites.net/health
# {"status":"Healthy", ... "checks":[{"name":"database","status":"Healthy"}]}
```

Notification log lines look like `NOTIFICATION [BookingConfirmed] to user ...` – search them in **Log stream** or in Application Insights → **Logs** (`traces | where message contains "NOTIFICATION"`).

---

## 5. Connect GitHub Actions

```bash
# Publish profile -> GitHub secret AZURE_WEBAPP_PUBLISH_PROFILE
az webapp deployment list-publishing-profiles --name $API_APP --resource-group $RG --xml > publish-profile.xml
# copy the file content into the secret, then DELETE the file (never commit it)
```

GitHub → repository → **Settings → Secrets and variables → Actions**:

| Type | Name | Value |
|---|---|---|
| Secret | `AZURE_WEBAPP_PUBLISH_PROFILE` | contents of `publish-profile.xml` |
| Secret | `AZURE_STATIC_WEB_APPS_API_TOKEN` | `$SWA_TOKEN` |
| Variable | `AZURE_WEBAPP_NAME` | `$API_APP` |
| Variable | `VITE_API_BASE_URL` | `https://$API_APP.azurewebsites.net` |

Optional: **Settings → Environments → production** → add *Required reviewers* for an approval gate before deploy.

Merge to `main` → `cd.yml` builds, tests, deploys the API, smoke-tests `/health`, then builds and deploys the SPA.

### Alternative: Azure OIDC instead of a publish profile

```bash
az ad sp create-for-rbac --name gh-xyz-events --role contributor \
  --scopes /subscriptions/<sub-id>/resourceGroups/$RG --json-auth
```
Add a federated credential for `repo:Shourya-2511/Event-Management-System--Wipro-Capstone-:ref:refs/heads/main`, store `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` as secrets, add `permissions: id-token: write` and an `azure/login@v2` step before `azure/webapps-deploy@v3` (without `publish-profile`).

---

## 6. Demo checklist (screenshots for submission)

1. Resource group showing App Service (F1), SQL server + database (free offer), Static Web App (Free), Application Insights.
2. App Service → Environment variables (values hidden).
3. `https://<api>.azurewebsites.net/health` → Healthy.
4. Swagger UI on Azure.
5. GitHub Actions: green CI run on a PR and green CD run on `main`.
6. Live SPA: register → login → browse → book → waitlist → cancel → promotion; organiser dashboard; SuperAdmin user management.
7. Application Insights → Live metrics / Logs with `NOTIFICATION` traces.

## 7. Clean-up

```bash
az group delete --name $RG --yes --no-wait
```

## Troubleshooting

| Symptom | Fix |
|---|---|
| `/health` → `Unhealthy`, database error | Check `ConnectionStrings__DefaultConnection`, firewall rule *Allow Azure services*, DB not paused for the month. |
| App fails to start: *Jwt:Key must be configured* | Add `Jwt__Key` (≥ 32 chars) in App Settings. |
| Browser: CORS error | `FrontendUrl` must exactly equal the SWA origin (`https://…azurestaticapps.net`, no trailing slash). |
| SPA calls `localhost:5080` in production | Repository variable `VITE_API_BASE_URL` missing → rebuild via CD. |
| `webapps-deploy` 401 | Enable SCM Basic Auth Publishing Credentials and download a fresh publish profile. |
| Tables missing / migration error | Generate & commit `InitialCreate` migration, redeploy. If the DB was created by `EnsureCreated` earlier, drop and recreate the database once. |
