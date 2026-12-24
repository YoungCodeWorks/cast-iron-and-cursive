# Deploy on Railway

These instructions are for authorized deployments of Cast Iron & Cursive. See the [full license terms](../LICENSE).

## Deploy the public beta notice

Only the public landing page is exempt from the [security review for automatic deployments](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34). Keep the app hostname unattached, `ApiOrigin` unset and the API, database, storage and Descope credentials out of this deployment. The exemption ends before connecting a backend or inviting families.

1. Use a single `frontend` service. Set `CookbookHost=app.castironandcursive.com` before exposing it. This reserves the cookbook for that hostname. Without this variable the frontend shows the regular cookbook cover.
2. Use the repository root as the build context. Set [`RAILWAY_DOCKERFILE_PATH`](https://docs.railway.com/builds/dockerfiles#custom-dockerfile-path) to `/release/frontend/Dockerfile` and set the health check to `/health` with a 60-second timeout. Leave custom build, start and pre-deploy commands empty.
3. Check that the current `main` commit passed the [verification workflow](../.github/workflows/verify.yml) before connecting `YoungCodeWorks/cast-iron-and-cursive` on `main`. Connecting the repository can start a build immediately.
4. In the frontend service’s **Settings → Source**, enable [Wait for CI](https://docs.railway.com/deployments/github-autodeploys) and apply the pending change. Refresh the settings to confirm it stayed on. On subsequent pushes to `main`, confirm Railway waits for GitHub Actions before building the [frontend Dockerfile](../release/frontend/Dockerfile). GitHub Actions needs no Railway credentials.
5. Attach a generated Railway hostname or `castironandcursive.com` to the frontend. Check that `/` and `/index.html` show “Internal beta by invitation only”, `/health` returns 200 and `/client-config`, `/api/me`, `/auth/descope` and `/auth/descope/callback` return 404.

## Build directly on Railway

For the full cookbook, keep automatic deployments disabled until MVP and security sign-off under [#34](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34). If the public notice is already live, disable its automatic deployments before connecting the API unless sign-off is complete.

Use the repository root as the build context for both services. Leave custom build and start commands empty. Configure the Dockerfile path and health check on each service before connecting GitHub.

| Service | `RAILWAY_DOCKERFILE_PATH` | Networking | Pre-deploy command |
| --- | --- | --- | --- |
| `frontend` | `/release/frontend/Dockerfile` | Public HTTPS | None |
| `api` | `/release/api/Dockerfile` | Private | `/app/efbundle` |

Both images listen on Railway’s `PORT`, use `/health` for readiness and run as non-root users on [Ubuntu Chiseled runtimes](https://github.com/dotnet/dotnet-docker/blob/main/documentation/distroless.md) without a shell. The API includes ICU and time-zone data. Its [pre-deploy command](https://docs.railway.com/deployments/pre-deploy-command) runs the migration bundle. A failed migration stops that deployment.

**One-time Descope cutover.** Start the beta with a fresh database. Before running the bundle against an existing database, stop the old API, take a backup and check the [identity migration limits](access.md#start-the-first-family). The migration drops a column the old API reads. Keep the cookbook offline while deploying the Descope API first and the frontend second. If you need to revert, restore the matching database backup and application versions together. Follow the [recovery checks](access.md#before-reopening-a-restored-database) before reopening access.

When planning the full cookbook, give [Railway Agent](https://docs.railway.com/ai/railway-agent) this setup request.

> Inspect the production project and show me the proposed changes and cost before making changes. Reuse the public frontend with /release/frontend/Dockerfile. Plan a private API using /release/api/Dockerfile, private PostgreSQL and a private photo bucket. Use the repository root for both builds. Check /health on each service and /app/efbundle as the API’s only pre-deploy command. Plan variable references for the API database and bucket, frontend ApiOrigin with the private API port, frontend CookbookHost set to app.castironandcursive.com and API Authentication__Descope__PublicOrigin set to https://app.castironandcursive.com. List missing settings by name only. Leave credentials for private entry. Do not change the live frontend, attach domains, deploy or enable automatic deployments yet.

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

Use one frontend for both HTTPS names. Keep the cookbook on `app.castironandcursive.com` when the beta ends so invitation links, bookmarks, host-only sessions and the Descope callback keep the same origin. Keep the API and database on private networking. Verify the following **before attaching the app hostname**.

| Where | Setting | Value |
| --- | --- | --- |
| Frontend | `CookbookHost` | `app.castironandcursive.com` |
| API | `Authentication__Descope__PublicOrigin` | `https://app.castironandcursive.com` |
| Descope OIDC application | Approved redirect URL | `https://app.castironandcursive.com/auth/descope/callback` |

In the frontend’s **Settings → Networking → Public Networking**, add `castironandcursive.com` and `app.castironandcursive.com` to the same HTTP port. With [Railway-managed DNS](https://docs.railway.com/networking/domains/railway-domains), select the purchased domain and its subdomain. Wait for both certificates. These use both [Hobby custom domain slots](https://docs.railway.com/networking/domains/working-with-domains) for this service.

- Open `https://castironandcursive.com` and confirm the invitation-only notice. The public root and `/index.html` serve static HTML. Check that `/api/me`, `/auth/descope` and `/auth/descope/callback` return 404. A generated Railway host also gets the notice.
- Open `https://app.castironandcursive.com` and verify [family access](access.md) with synthetic accounts. Create invitations here so the links use the app origin. Verify that Descope returns to this host and an uninvited account cannot read family data. Keep cookies host-only and exclude private responses from shared caches.

The app hostname is internet accessible. Family membership and permissions still govern access. Leaving `CookbookHost` unset serves the normal cookbook cover on every host, as in local Aspire.
