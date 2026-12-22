# Cast Iron & Cursive

A private family cookbook for preserving recipes and making spiral-bound books. Invite a relative, save a handwritten recipe as typed text, and have an organizer review it before it appears in the cookbook. Photo transcription, book design and printing are in the [implementation backlog](https://github.com/davidallyoung/cast-iron-and-cursive/issues?q=is%3Aissue+sort%3Acreated-asc).

## License

You’re welcome to read and study Cast Iron & Cursive. You need prior written permission to use its code or artwork to launch your own site, even under a different name. See the [full license terms](LICENSE).

## Start with Aspire

Install the .NET 11 SDK, Node.js 24 or 26 with npm, and a running Docker engine for Linux containers. Use the Aspire 17 CLI for the commands below. Run from the repository root.

```sh
dotnet tool restore
npm ci --prefix src/client
dotnet build CastIronAndCursive.slnx
aspire run
```

Alternatively, run `dotnet run --project src/CastIronAndCursive.AppHost` without the Aspire CLI. If your browser needs to trust the local dashboard certificate, follow the .NET development certificate instructions for your OS. Keep the dashboard login URL private.

Open **web** in the Aspire dashboard after **migrations** exits successfully and **photos**, **api** and **web** are healthy. The first run downloads PostgreSQL and SeaweedFS. The AppHost build generates an EF Core migration bundle. Aspire supplies database connections, runs the bundle once and waits for success before starting the API. It also generates private S3 credentials for the API and gives the frontend the API address. Stop the foreground session with Ctrl+C.

With no Google or owner settings, open **web** on localhost and select **Enter as organizer**. Open Summer Peach Cobbler from the featured card, browse the three sample recipes by section, or review Honey Peach Lemonade. Select your initials, choose **Sign out**, then **Enter as contributor** to try submitting a recipe. Both profiles share a separate, disposable preview database. Use synthetic recipes only. Restarting the web process keeps your changes until the PostgreSQL container is removed.

For a real family session, [configure the owner and Google sign-in](docs/access.md) before starting Aspire. This disables the sample accounts. **Both local databases and the local bucket are disposable.** A standalone frontend without an API address serves just the cover.

## Add recipe photos

In **Add recipe**, use **Take photo** or **Choose photos**. Adding photos saves the form as a private draft, then saves each successful upload in order. Wait for the saved message before leaving. If interrupted, choose **Retry upload** or **Skip this photo** before saving or submitting. Skipping leaves that image out of the draft even if the server received it. Reopen **My recipes** to see completed photos after closing the browser. Choose **Recipe card**, **Dish photo** or **Family photo** for each image. Reorder the pages, add captions and save or submit the changes.

A title and a recipe card are enough to send a recipe for review. Automatic transcription is still planned. The organizer can type missing text while looking at the original or return the recipe for clarification. Approval always requires ingredients and directions.

Each recipe holds up to 12 still JPEG, PNG or WebP images, each up to 12 MiB, 50 megapixels and 12,000 pixels on either side. Export HEIC photos as JPEG first. **Open original** includes the file's original metadata, which can include location. Only attach images you want the family to see after approval. Removing an attachment from a new revision preserves the original in earlier revisions.

## Work on the API

The [OpenAPI contract](docs/openapi.json) describes the family and recipe operations. Open `/openapi/v1.json` on **api** for the current deployment. The sample profile adds a local sign-in route. Authenticate with a session cookie and send `X-Cast-Iron-Cursive: 1` on writes. A recipe change uses the last observed version, starting at zero. A 409 response means the caller needs to reload before trying again.

Keep each feature's route, inputs, permissions, validation and data access together in its module. Family owns membership and sessions. Recipes checks access through `ICurrentMember` and joins Family's `MemberQueries.NamesForFamily` query to resolve submitter names in the same database call. Both modules run in one API process. PostgreSQL enforces family-scoped foreign keys. The API has no Node dependency.

To review a contract change, regenerate the document and client types from the repository root. These commands work without starting a server or database.

```sh
dotnet run --project src/CastIronAndCursive.Web -- --openapi ../../docs/openapi.json
npm --prefix src/client run contract
```

CI compares the deployed API document with the checked-in contract and checks the generated TypeScript. Review changes to all three together. Preserve compatibility for independently deployed clients.

## Change the schema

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
```

The .NET suite launches Aspire with fresh PostgreSQL and a loopback substitute for Google. It checks access across families, invitation races, and publication of revisions. With `CAST_IRON_AND_CURSIVE_BROWSER=1`, it also drives local preview and family sessions with Playwright using desktop Chromium, Pixel 5 Chromium and iPhone 13 WebKit emulation. Omit that flag for the API tests alone. The npm command tests a standalone publish on desktop and mobile Chromium. Inspect the evidence in `artifacts/preview/`, `artifacts/family/` and `artifacts/browser/`. Each suite replaces its own previous results.

## Project layout

| Path | Responsibility |
| --- | --- |
| `src/CastIronAndCursive.AppHost` | Local Aspire orchestration and resource dependencies |
| `src/CastIronAndCursive.ServiceDefaults` | Health probes and OpenTelemetry |
| `src/CastIronAndCursive.Database` | Shared EF Core context, migrations and preview seeding for the bundle |
| `src/CastIronAndCursive.Web` | API composition and OpenAPI |
| `src/CastIronAndCursive.Family` | Sessions, Google sign-in, members and invitations |
| `src/CastIronAndCursive.Recipes` | Recipe lists, published reads, submissions and review |
| `src/CastIronAndCursive.Frontend` | Static client hosting and same-origin proxy |
| `src/client` | React, TypeScript and Vite, bundled by the frontend build |
| `tests` | Aspire integration and Playwright browser checks |
| [AGENTS.md](AGENTS.md) | Contributor guidance and [project skills](.agents/skills/) |

## Deploy on Railway

These instructions are for authorized deployments of Cast Iron & Cursive. Publish two services from the repository root. Each needs the ASP.NET Core 11 Runtime. Only the frontend build needs Node.

```sh
dotnet publish src/CastIronAndCursive.Web -c Release -o artifacts/api
npm ci --prefix src/client
dotnet publish src/CastIronAndCursive.Frontend -c Release -o artifacts/frontend
```

1. Configure `ConnectionStrings__cookbook` with an Npgsql connection string on the backend. Apply the [migration bundle](#change-the-schema) separately before starting `dotnet artifacts/api/CastIronAndCursive.Web.dll`. The API assumes the schema is ready.
2. Set `ApiOrigin` on the frontend to the API service origin including scheme and port. Start with `dotnet artifacts/frontend/CastIronAndCursive.Frontend.dll`. Expose the frontend over HTTPS. It forwards `/api`, `/auth` and `/signin-google` to the API and keeps the browser on one origin. Use the [public frontend origin for Google](docs/access.md).
3. Bind each service to its assigned port using `ASPNETCORE_HTTP_PORTS`. Check `/health` and `/alive` on each service. API readiness includes the configured database. Check `/api/me` through the frontend to verify the proxy connection.
4. Create a private [Railway bucket](https://docs.railway.com/storage-buckets) and add its read/write variable references to the **API only**. Replace `Bucket` with the bucket service name. Use the base HTTPS endpoint and the actual S3 bucket name, including its unique suffix.

```dotenv
Photos__Endpoint=${{Bucket.ENDPOINT}}
Photos__Bucket=${{Bucket.BUCKET}}
Photos__AccessKey=${{Bucket.ACCESS_KEY_ID}}
Photos__SecretKey=${{Bucket.SECRET_ACCESS_KEY}}
Photos__Region=${{Bucket.REGION}}
```

The default URL style is virtual-hosted. Set `Photos__ForcePathStyle=true` only if the bucket’s Credentials tab specifies path style. Aspire sets this for local SeaweedFS. The API needs GetObject, PutObject and DeleteObject in the private bucket. Without storage configuration, uploads and authorized photo reads return 503. Typed entry still works.

Back up the bucket together with PostgreSQL. Each family, recipe and photo UUID (lowercase, without hyphens) identifies a prefix containing `original` and `preview`. Preserve keys on restore. Compare against **all** revision rows before reclaiming any unreferenced objects left by an interrupted write. Rolling back the photo migration drops photo references, so restore the matching database backup to recover them.
