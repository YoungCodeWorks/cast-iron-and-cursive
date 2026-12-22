# Flour & Ink

A private family cookbook for preserving recipes and making spiral-bound books. The first build shows a responsive cover. Follow the [implementation backlog](https://github.com/davidallyoung/flour-and-ink/issues?q=is%3Aissue+sort%3Acreated-asc) for invitations, review, transcription, and publishing.

## Start with Aspire

Install the .NET 11 SDK, Node.js 24 or 26 with npm, and a running Docker engine for Linux containers. Use the Aspire 17 CLI for the commands below. Run from the repository root.

```sh
npm ci --prefix src/client
dotnet build FlourAndInk.slnx
aspire run
```

Alternatively, run `dotnet run --project src/FlourAndInk.AppHost` without the Aspire CLI. If your browser needs to trust the local dashboard certificate, follow the .NET development certificate instructions for your OS. Keep the dashboard login URL private.

Open **web** in the Aspire dashboard when **cookbook** and **web** are healthy. The first run downloads PostgreSQL. Aspire creates a disposable database and supplies the connection string to the web project. Stop the foreground session with Ctrl+C. No accounts, API keys, migrations, or seed data are needed for this cover.

## Verify a change

```sh
dotnet test FlourAndInk.slnx
npm ci --prefix tests/browser
cd tests/browser
npx playwright install chromium --only-shell
npm test
```

The .NET test starts an isolated Aspire stack, queries PostgreSQL, and loads the cover. The browser tests publish the web project, run it on a temporary loopback port, and check the rendered cover on desktop and mobile Chromium. Inspect screenshots, accessibility snapshots and navigation records under `artifacts/browser/`. Each browser run replaces the previous results.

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
