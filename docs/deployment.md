# Deploy on Railway

These instructions are for authorized deployments of Cast Iron & Cursive. See the [full license terms](../LICENSE).

## Review Railway infrastructure

[`.railway/railway.ts`](../.railway/railway.ts) describes the existing `frontend` in the **production** environment of **Cast Iron and Cursive**. [Railway Infrastructure as Code](https://docs.railway.com/infrastructure-as-code) runs separately from application builds. A merge can trigger a frontend build. Infrastructure changes need a separate apply step.

Run these checks from the repository root with Node.js 24 or 26. CI type-checks the declaration and checks the public notice configuration without Railway credentials.

```sh
npm ci --prefix .railway --ignore-scripts
npm --prefix .railway test
```

Only run a live plan in a trusted checkout. Use the [standalone Railway CLI 5.91.2](https://github.com/railwayapp/cli/releases/tag/v5.91.2). On Windows x64 the first command below verifies the release archive and adds the CLI to this PowerShell session. On other platforms install the matching release on your PATH and skip that command. Skip login if already signed in.

```powershell
./scripts/Use-RailwayCli.ps1
railway login
npm --prefix .railway run plan
```

The initial plan must show **no changes** (exit 0). Exit 2 means changes are pending. Check the target and reconcile differences before proceeding. Other failures, including missing credentials, leave the comparison unverified.

To reimport live settings, run `npm --prefix .railway run pull -- --force` only in a clean checkout. This overwrites the local TypeScript file. Inspect the diff, rerun the tests and repeat the plan. The generated Railway domain is omitted on import. Verify the GitHub deployment trigger and domain target port separately after changes.

The importer uses `preserve()` to keep existing variable values in Railway. Supply these values separately for a fresh environment. With managed variables, removing a variable from the declaration can remove it from the service. Avoid `--include-variables`, `--decrypt-variables` and `--show-values` to keep secrets out of files and logs.

For later changes, edit the TypeScript file and review the diff, redacted plan and expected cost together. Only run [`railway config apply`](https://docs.railway.com/cli/config) after explicit approval for the same project, environment and changes. Verify the next plan shows no changes. Keep production credentials out of PR jobs.

## Deploy the public beta notice

Only the public landing page is exempt from the [security review for automatic deployments](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34). Keep the app hostname unattached, `ApiOrigin` unset and the API, database, storage and Descope credentials out of this deployment. The exemption ends before connecting a backend or inviting families.

1. Use a single `frontend` service. Set `CookbookHost=app.castironandcursive.com` before exposing it. This reserves the cookbook for that hostname. Without this variable the frontend shows the regular cookbook cover.
2. Use the repository root as the build context. Set [`RAILWAY_DOCKERFILE_PATH`](https://docs.railway.com/builds/dockerfiles#custom-dockerfile-path) to `/release/frontend/Dockerfile` and set the health check to `/health` with a 60-second timeout. Leave custom build, start and pre-deploy commands empty.
3. Check that the current `main` commit passed the [verification workflow](../.github/workflows/verify.yml) before connecting `YoungCodeWorks/cast-iron-and-cursive` on `main`. Connecting the repository can start a build immediately.
4. Verify [Wait for CI](https://docs.railway.com/deployments/github-autodeploys) in the frontend service’s **Settings → Source**. If it is off, review the plan for `checkSuites: true`, apply the approved correction and verify the setting again. On subsequent pushes to `main`, confirm Railway waits for GitHub Actions before building the [frontend Dockerfile](../release/frontend/Dockerfile). GitHub Actions needs no Railway credentials.
5. Attach a generated Railway hostname or `castironandcursive.com` to the frontend. Check that `/` and `/index.html` show “Internal beta by invitation only”, `/health` returns 200 and `/client-config`, `/api/me`, `/auth/descope` and `/auth/descope/callback` return 404.

## Build directly on Railway

For the full cookbook, keep automatic deployments disabled until MVP and security sign-off under [#34](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34). If the public notice is already live, disable its automatic deployments before connecting the API unless sign-off is complete.

Use the repository root as the build context for both services. Leave custom build and start commands empty. Configure the Dockerfile path and health check on each service before connecting GitHub.

| Service | `RAILWAY_DOCKERFILE_PATH` | Networking | Pre-deploy command |
| --- | --- | --- | --- |
| `frontend` | `/release/frontend/Dockerfile` | Public HTTPS | None |
| `api` | `/release/api/Dockerfile` | Private | `/app/efbundle` |

The API needs no public domain. Browsers send `/api` and `/auth` requests to `app.castironandcursive.com`. The frontend forwards them to the API's [private Railway address](https://docs.railway.com/networking/private-networking) using `ApiOrigin`.

Both images listen on Railway’s `PORT`, use `/health` for readiness and run as non-root users on [Ubuntu Chiseled runtimes](https://github.com/dotnet/dotnet-docker/blob/main/documentation/distroless.md) without a shell. The API includes ICU and time-zone data. Its [pre-deploy command](https://docs.railway.com/deployments/pre-deploy-command) runs the migration bundle. A failed migration stops that deployment.

**One-time Descope cutover.** Start the beta with a fresh database. Before running the bundle against an existing database, stop the old API, take a backup and check the [identity migration limits](access.md#start-the-first-family). The migration drops a column the old API reads. Keep the cookbook offline while deploying the Descope API first and the frontend second. If you need to revert, restore the matching database backup and application versions together. Follow the [recovery checks](access.md#before-reopening-a-restored-database) before reopening access.

After verifying the frontend baseline, plan [private PostgreSQL](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/61), [private photo storage](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/62) and the [private API](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/63) in the same TypeScript file. Reuse the frontend. Define each service’s `build.watchPatterns` from its Dockerfile inputs, including shared files in both lists. Keep the first backend deployment manual.

Configure [both hosts](#configure-both-hosts) and [Descope sign-in](access.md) before attaching the app hostname. After sign-off, connect both services to `main` with **Wait for CI** enabled. For subsequent releases, keep schema and API changes compatible with the previous release so the services can deploy in either order. Verify the public notice, app sign-in and invitation flow with synthetic accounts. A deployment rollback does not undo a database migration.

## Publish outside Docker

Follow the [development setup](development.md#start-with-aspire) for the build tools. Publish two services from the repository root. Each needs the ASP.NET Core 11 Runtime. Only the frontend build needs Node.

```sh
dotnet publish src/CastIronAndCursive.Web -c Release -o artifacts/api
npm ci --prefix src/client
dotnet publish src/CastIronAndCursive.Frontend -c Release -o artifacts/frontend
```

## Configure both hosts

1. Configure [Descope and the initial owner](access.md#configure-descope-for-the-hosted-beta) and `ConnectionStrings__cookbook` with an Npgsql connection string on the backend. Apply the [migration bundle](development.md#change-the-schema) separately before starting `dotnet artifacts/api/CastIronAndCursive.Web.dll`. The API assumes the schema is ready.
2. Set `ApiOrigin` on the frontend to the API service origin including scheme and port. Start with `dotnet artifacts/frontend/CastIronAndCursive.Frontend.dll`. Expose the frontend over HTTPS. It forwards `/api` and `/auth` to the API and keeps the browser on one origin. Use the [public frontend origin for Descope](access.md).
3. Bind each service to its assigned port using `ASPNETCORE_HTTP_PORTS`. Check `/health` and `/alive` on each service. API readiness includes the configured database. Check `/api/me` through the frontend to verify the proxy connection. For the two-domain beta, run this check on the app hostname.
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

## Launch the invite-only beta

Follow the [landing page and hostname rollout](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/65) before switching DNS. Keep the cookbook on `app.castironandcursive.com` when the beta ends so invitation links, bookmarks, host-only sessions and the Descope callback keep the same origin. Keep the API and database on private networking. Verify the following **before attaching the app hostname**.

| Where | Setting | Value |
| --- | --- | --- |
| Frontend | `CookbookHost` | `app.castironandcursive.com` |
| API | `Authentication__Descope__PublicOrigin` | `https://app.castironandcursive.com` |
| Descope OIDC application | Approved redirect URL | `https://app.castironandcursive.com/auth/descope/callback` |

The current notice stays on the root domain until cutover. The target is a public landing page on `www.castironandcursive.com` and the cookbook on `app.castironandcursive.com`. These use both [Hobby custom domain slots](https://docs.railway.com/networking/domains/working-with-domains) on a shared frontend. Plan the root HTTPS redirect separately. Confirm the redirect provider can serve the root certificate and test rollback before moving the root domain. Update the notice-only checks in `.railway/check.mjs` as part of the reviewed cutover.

- Open `https://castironandcursive.com` and confirm a single redirect to `https://www.castironandcursive.com`. Check that the landing page works without a session and `/api/me`, `/auth/descope` and `/auth/descope/callback` return 404 on www. Keep app routes unavailable on the root and generated Railway host.
- Open `https://app.castironandcursive.com` and verify [family access](access.md) with synthetic accounts. Create invitations here so the links use the app origin. Verify that Descope returns to this host and an uninvited account cannot read family data. Keep cookies host-only and exclude private responses from shared caches.

The app hostname is internet accessible. Family membership and permissions still govern access. Leaving `CookbookHost` unset serves the normal cookbook cover on every host, as in local Aspire.
