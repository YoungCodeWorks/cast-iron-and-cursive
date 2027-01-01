# Development

Run all commands from the repository root unless a step changes directories. To try the cookbook with sample recipes, start with Aspire. For a hosted cookbook, see [family access](access.md) and [deployment](deployment.md).

## Start with Aspire

Install the .NET 11 SDK, Node.js 24 or 26 with npm, and a running Docker engine for Linux containers. Use the Aspire 17 CLI for the commands below.

```sh
dotnet tool restore
npm ci --prefix src/client
dotnet build CastIronAndCursive.slnx
aspire run
```

Alternatively, run `dotnet run --project src/CastIronAndCursive.AppHost` without the Aspire CLI. If your browser needs to trust the local dashboard certificate, follow the .NET development certificate instructions for your OS. Keep the dashboard login URL private.

Open **web** in the Aspire dashboard after **migrations** exits successfully and **photos**, **api** and **web** are healthy. Aspire binds both app processes to localhost on dynamic ports. Neither needs a Windows Firewall exception. The first run downloads PostgreSQL and SeaweedFS. The AppHost build generates an EF Core migration bundle. Aspire supplies database connections, runs the bundle once and waits for success before starting the API. It also generates private S3 credentials for the API and gives the frontend the API address. Stop the foreground session with Ctrl+C.

With no public origin or owner email, follow the [local Descope walkthrough](descope.md). On **web**, sign in with email as `sam@example.test` and choose **The Orchard Table**. Open the featured Summer Peach Cobbler, browse the three sample recipes by section, or review Honey Peach Lemonade. Search **Cookbook** or **My recipes** by title, cook, submitter or ingredient. Select your initials in the top right, then choose **The Garden Table** under **Switch cookbook** to try submitting a recipe. Both cookbooks use a separate, disposable preview database. Use synthetic recipes only. See [Adding recipe photos](photos.md) for card uploads and file limits. Restarting the web process keeps your changes until the PostgreSQL container is removed.

For an isolated family test, [configure the owner and Descope sign-in](access.md) before starting Aspire. This disables the sample accounts. **Both local databases and the local bucket are disposable.** A standalone frontend without an API address serves the landing page and its fictional sample recipe.

Without an identity provider, use **View sample recipe** on the cover. The automated browser tests use isolated local fixtures for both roles and need no credentials.

## Work on the API

The [OpenAPI contract](openapi.json) describes the family and recipe operations. Open `/openapi/v1.json` on **api** for the current deployment. The sample profile adds a local sign-in route. Authenticate with a session cookie and send `X-Cast-Iron-Cursive: 1` on writes. A recipe change uses the last observed version, starting at zero. A 409 response means the caller needs to reload before trying again.

Keep each feature's route, inputs, permissions, validation and data access together in its module. Family owns membership and sessions. Recipes checks access through `ICurrentMember` and joins Family's `MemberQueries.NamesForFamily` query to resolve submitter names in the same database call. Both modules run in one API process. PostgreSQL enforces family-scoped foreign keys. The API has no Node dependency.

To review a contract change, regenerate the document and client types from the repository root. These commands work without starting a server or database.

```sh
dotnet run --project src/CastIronAndCursive.Web -- --openapi ../../docs/openapi.json
npm --prefix src/client run contract
```

CI compares the deployed API document with the checked-in contract and checks the generated TypeScript. Review changes to all three together. Preserve compatibility for independently deployed clients.
## Change the schema

Before upgrading a populated database, review the [Descope identity change](access.md#start-the-first-family).

Edit the owning module's EF Core configuration in `FamilySchema` or `RecipeSchema`. The Database project combines these models in `CookbookDbContext`. Features query with LINQ and write through EF Core. Npgsql provides PostgreSQL connectivity. The bundle seeds sample data only when local preview is enabled.

```sh
dotnet tool restore
dotnet ef migrations add DescribeTheChange --project src/CastIronAndCursive.Database
dotnet ef migrations has-pending-model-changes --project src/CastIronAndCursive.Database
dotnet ef migrations script --idempotent --project src/CastIronAndCursive.Database -o artifacts/migrate.sql
```

Review the generated `Up`, `Down`, snapshot and SQL. If an unapplied migration needs correction, remove it with `dotnet ef migrations remove --project src/CastIronAndCursive.Database --offline`, fix the model and generate it again. Commit the migration and snapshot. Restart Aspire to rebuild and run the bundle.

To build the executable separately, run `dotnet ef migrations bundle --project src/CastIronAndCursive.Database --output artifacts/efbundle --force`. On Windows, use `--output artifacts/efbundle.exe`. Run the resulting file with `ConnectionStrings__cookbook` set privately in its environment. The framework-dependent bundle requires the ASP.NET Core 11 Runtime (`Microsoft.AspNetCore.App`). Rerunning it applies only outstanding migrations.

The initial migration targets an empty PostgreSQL database. For a local checkout that used the earlier SQL scripts, start a fresh disposable Aspire database. There is no conversion step for the old schema.
## Verify a change

```sh
npm ci --prefix tests/browser
cd tests/browser
npx playwright install chromium webkit --only-shell
cd ../..
dotnet test CastIronAndCursive.slnx -e CAST_IRON_AND_CURSIVE_BROWSER=1
npm --prefix tests/browser test
npm --prefix src/client test
```

The .NET suite launches Aspire with fresh PostgreSQL and a loopback OIDC provider for Descope. It checks access across families, invitation races, and publication of revisions. With `CAST_IRON_AND_CURSIVE_BROWSER=1`, it also drives local preview and family sessions with Playwright using desktop Chromium, Pixel 5 Chromium and iPhone 13 WebKit emulation. Omit that flag for the API tests alone. The npm command tests a standalone publish on desktop and mobile Chromium. Inspect the evidence in `artifacts/preview/`, `artifacts/family/` and `artifacts/browser/`. Each suite replaces its own previous results.

The client tests include a standalone host check. To run them without Playwright, first run `dotnet publish src/CastIronAndCursive.Frontend -c Release -o artifacts/frontend`, then `npm --prefix src/client test`.

CI starts three jobs in parallel. **Images** builds both [Railway images](deployment.md#build-directly-on-railway), starts each on an assigned port and checks readiness. It verifies the public beta notice and checks that the frontend returns 404 for session and sign-in routes on the public host.

To rehearse the API pre-deploy step locally, run the following with Bash, Docker, OpenSSL and curl. In Git Bash on Windows, prefix the second command with `MSYS_NO_PATHCONV=1` to preserve Linux container paths.

```sh
docker build -t cookbook-api -f release/api/Dockerfile .
bash scripts/verify-api-image.sh
```

The [image test](../scripts/verify-api-image.sh) starts Railway's PostgreSQL 18 template with disposable storage and SSL. It requires the packaged bundle to fail on a read-only database, then runs it twice with writes enabled before starting the production image. It checks liveness, readiness and a synthetic invitation lookup. The API uses an ephemeral certificate and placeholder OIDC settings. No Railway credentials or real sign-in are needed. The test removes its containers, database volume and network on exit.

**Frontend** checks the generated types, publishes the client and host, and tests client requests and the published site. **Backend** publishes the API, checks migrations and runs the unit and integration tests with `CAST_IRON_AND_CURSIVE_PUBLISHED=api`. Aspire starts the published API without the frontend.

**E2E** waits for Frontend and Backend to pass. It downloads both publishes, the migration bundle, the compiled tests and Aspire's orchestrator. With `CAST_IRON_AND_CURSIVE_PUBLISHED=all`, Aspire runs both published apps. The job runs the E2E tests from the test DLL and uses `npm --prefix tests/browser run test:published` for standalone deployments. All suites share Microsoft's Playwright image for the locked npm version. The browsers reach the hosts over loopback.

Both .NET test runs in CI let xUnit run family and preview in parallel. Each stack has its own containers and ports and reads the same published files. Local project launches stay sequential because they share build outputs.

### Rehearse session recovery

Use isolated Aspire resources, synthetic family members and disposable certificates. Use [family mode](access.md#start-the-first-family) and supply a test `SessionKeys__CertificateA` privately to the API with `SessionKeys__ActiveCertificate=A`. Development with no session settings uses the framework default key store. Preview uses the separate `CastIronAndCursive.Preview` application name and skips database key storage. Keep cookies, invitation links, key XML and private keys out of test output and CI artifacts.

1. Save distinct drafts as an invited guest and an email-linked contributor. Replace the API while retaining PostgreSQL and the [session key settings](deployment.md#protect-session-keys). Both original browsers should reopen their own drafts without signing in.
2. In the isolated fixture, activate a new Data Protection key and repeat with both existing and newly issued cookies. Rehearse certificate rotation separately. Verify that a fresh replica reads both generations.
3. Take an isolated backup. Replace the guest link, revoke a pending invitation and remove the linked contributor. Confirm the old cookies and links fail after restart, the replacement opens the same guest draft and an unrelated member keeps access.
4. Restore the earlier backup with traffic blocked. Follow the [access reconciliation procedure](access.md#before-reopening-a-restored-database) and repeat the denial checks before reopening. Rehearse key loss separately and verify that fresh sign-in or a replacement invitation restores only authorized access.

## Project layout

| Path | Responsibility |
| --- | --- |
| `src/CastIronAndCursive.AppHost` | Local Aspire orchestration and resource dependencies |
| `src/CastIronAndCursive.ServiceDefaults` | Health probes and OpenTelemetry |
| `src/CastIronAndCursive.Database` | Shared EF Core context, migrations and preview seeding for the bundle |
| `src/CastIronAndCursive.Web` | API composition and OpenAPI |
| `src/CastIronAndCursive.Family` | Sessions, Descope sign-in, members and invitations |
| `src/CastIronAndCursive.Recipes` | Recipe lists, published reads, submissions and review |
| `src/CastIronAndCursive.Frontend` | Static client hosting and same-origin proxy |
| `src/client` | React, TypeScript and Vite, bundled by the frontend build |
| `tests` | Aspire integration and Playwright browser checks |
| [AGENTS.md](../AGENTS.md) | Contributor guidance and [project skills](../.agents/skills/) |
