# Flour & Ink

A private family cookbook for preserving recipes and making spiral-bound books. Invite a relative, save a handwritten recipe as typed text, and have an organizer review it before it appears in the cookbook. Photo transcription, book design and printing are in the [implementation backlog](https://github.com/davidallyoung/flour-and-ink/issues?q=is%3Aissue+sort%3Acreated-asc).

## Start with Aspire

Install the .NET 11 SDK, Node.js 24 or 26 with npm, and a running Docker engine for Linux containers. Use the Aspire 17 CLI for the commands below. Run from the repository root.

```sh
npm ci --prefix src/client
dotnet build FlourAndInk.slnx
aspire run
```

Alternatively, run `dotnet run --project src/FlourAndInk.AppHost` without the Aspire CLI. If your browser needs to trust the local dashboard certificate, follow the .NET development certificate instructions for your OS. Keep the dashboard login URL private.

Open **web** in the Aspire dashboard when **cookbook** and **web** are healthy. The first run downloads PostgreSQL. Aspire creates a disposable database and supplies the connection string to the web project. The web host runs the numbered SQL migrations on startup. Stop the foreground session with Ctrl+C.

The cover works without credentials. For a real family session, [configure the owner and Google sign-in](docs/access.md) before starting Aspire. **The default local database is disposable.** Use synthetic recipes for development. The automated journey below provides isolated test accounts and needs no Google credentials.

## Verify a change

```sh
npm ci --prefix tests/browser
cd tests/browser
npx playwright install chromium webkit --only-shell
cd ../..
dotnet test FlourAndInk.slnx -e FLOUR_BROWSER=1
npm --prefix tests/browser test
```

The .NET suite launches Aspire with fresh PostgreSQL and a loopback substitute for Google. It checks access across families, invitation races, and publication of revisions. With `FLOUR_BROWSER=1`, it also drives contributor, organizer and reader sessions with Playwright using Pixel 5 Chromium and iPhone 13 WebKit emulation. Omit that flag for the API tests alone. The npm command tests a standalone publish on desktop and mobile Chromium. Inspect screenshots and accessibility snapshots in `artifacts/family/` and `artifacts/browser/`. Each suite replaces its own previous results.

## Project layout

| Path | Responsibility |
| --- | --- |
| `src/FlourAndInk.AppHost` | Local Aspire orchestration and resource dependencies |
| `src/FlourAndInk.ServiceDefaults` | Health probes and OpenTelemetry |
| `src/FlourAndInk.Web` | ASP.NET Core host, optional configured PostgreSQL connection and static files |
| `src/client` | React, TypeScript and Vite, bundled by the web build |
| `tests` | Aspire integration and Playwright browser checks |
| [AGENTS.md](AGENTS.md) | Contributor guidance and [project skills](.agents/skills/) |

To produce a single application for hosting, run `dotnet publish src/FlourAndInk.Web -c Release -o artifacts/publish` from the root after installing client dependencies. Run `dotnet artifacts/publish/FlourAndInk.Web.dll` to preview it. The standalone cover works without a database. When `ConnectionStrings__cookbook` is configured, readiness at `/health` includes PostgreSQL. The `/alive` probe checks the process independently. Aspire and Node are development and build tools only.
