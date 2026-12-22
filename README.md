# Cast Iron & Cursive

A private family cookbook for preserving recipes and making spiral-bound books. Invite a relative, save a handwritten recipe as typed text, and have an organizer review it before it appears in the cookbook. Photo transcription, book design and printing are in the [implementation backlog](https://github.com/davidallyoung/cast-iron-and-cursive/issues?q=is%3Aissue+sort%3Acreated-asc).

## Start with Aspire

Install the .NET 11 SDK, Node.js 24 or 26 with npm, and a running Docker engine for Linux containers. Use the Aspire 17 CLI for the commands below. Run from the repository root.

```sh
npm ci --prefix src/client
dotnet build CastIronAndCursive.slnx
aspire run
```

Alternatively, run `dotnet run --project src/CastIronAndCursive.AppHost` without the Aspire CLI. If your browser needs to trust the local dashboard certificate, follow the .NET development certificate instructions for your OS. Keep the dashboard login URL private.

Open **web** in the Aspire dashboard when **cookbook** and **web** are healthy. The first run downloads PostgreSQL. Aspire creates a disposable database and supplies the connection string to the web project. The web host runs the numbered SQL migrations on startup. Stop the foreground session with Ctrl+C.

With no Google or owner settings, open **web** on localhost and select **Enter as organizer**. Open Summer Peach Cobbler from the featured card, browse the three sample recipes by section, or review Honey Peach Lemonade. Select your initials, choose **Sign out**, then **Enter as contributor** to try submitting a recipe. Both profiles share a separate, disposable preview database. Use synthetic recipes only. Restarting the web process keeps your changes until the PostgreSQL container is removed.

For a real family session, [configure the owner and Google sign-in](docs/access.md) before starting Aspire. This disables the sample accounts. **Both local databases are disposable.** A standalone publish without a database serves just the cover.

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
| `src/CastIronAndCursive.Web` | ASP.NET Core host, optional configured PostgreSQL connection and static files |
| `src/client` | React, TypeScript and Vite, bundled by the web build |
| `tests` | Aspire integration and Playwright browser checks |
| [AGENTS.md](AGENTS.md) | Contributor guidance and [project skills](.agents/skills/) |

To produce a single application for hosting, run `dotnet publish src/CastIronAndCursive.Web -c Release -o artifacts/publish` from the root after installing client dependencies. Run `dotnet artifacts/publish/CastIronAndCursive.Web.dll` to preview it. The standalone cover works without a database. When `ConnectionStrings__cookbook` is configured, readiness at `/health` includes PostgreSQL. The `/alive` probe checks the process independently. Aspire and Node are development and build tools only.
