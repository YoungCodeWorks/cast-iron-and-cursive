# Deploy on Railway

These instructions are for authorized deployments of Cast Iron & Cursive. See the [full license terms](../LICENSE).

## Build directly on Railway

Railway owns deployment. GitHub Actions verifies the repository and builds both images without Railway credentials. Keep automatic deployment disabled until the [beta security review](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34) is complete.

Use two services with the repository root as the build context. Leave custom build and start commands empty. Set [`RAILWAY_DOCKERFILE_PATH`](https://docs.railway.com/builds/dockerfiles) separately on each service.

| Service | Dockerfile path | Networking | Pre-deploy command |
| --- | --- | --- | --- |
| `api` | `/release/api/Dockerfile` | Private | `/app/efbundle` |
| `frontend` | `/release/frontend/Dockerfile` | Public HTTPS | None |

Set `/health` as the readiness check on both. The images listen on Railway's `PORT`. Both use non-root [Ubuntu Chiseled runtimes](https://github.com/dotnet/dotnet-docker/blob/main/documentation/distroless.md) without a shell. The API includes ICU and time-zone data. Run the [migration bundle directly before each API deployment](https://docs.railway.com/deployments/pre-deploy-command). A failed migration stops that deployment.

When ready, give [Railway Agent](https://docs.railway.com/ai/railway-agent) this setup request.

> Inspect the production project and show me the proposed changes and cost before making changes. Reuse existing resources. Prepare private PostgreSQL, a private photo bucket and two services named api and frontend. Use the repository root for both. Set RAILWAY_DOCKERFILE_PATH to /release/api/Dockerfile on api and /release/frontend/Dockerfile on frontend. Configure /health for both and /app/efbundle as the API’s only pre-deploy command. Keep api private. Use variable references for the API database and bucket, and set frontend ApiOrigin to the private API origin including the port. Set frontend CookbookHost to app.castironandcursive.com and the API’s Authentication__Google__PublicOrigin to https://app.castironandcursive.com before attaching castironandcursive.com and app.castironandcursive.com to frontend only. List missing settings by name only. Leave credentials for private entry. Do not connect a deployment source, deploy or enable automatic deployment yet.

Before connecting GitHub, confirm the [two-domain frontend](https://github.com/YoungCodeWorks/cast-iron-and-cursive/pull/50) is present and configure [Google sign-in](access.md). After sign-off, connect each service to `main` and enable Railway’s [Wait for CI](https://docs.railway.com/deployments/github-autodeploys) on both. Services can deploy in either order. Keep schema and API changes compatible with the previous release. Verify the public notice, app sign-in and invitation flow with synthetic accounts. A deployment rollback does not undo a database migration.

## Publish outside Docker

Follow the [development setup](development.md#start-with-aspire) for the build tools. Publish two services from the repository root. Each needs the ASP.NET Core 11 Runtime. Only the frontend build needs Node.

```sh
dotnet publish src/CastIronAndCursive.Web -c Release -o artifacts/api
npm ci --prefix src/client
dotnet publish src/CastIronAndCursive.Frontend -c Release -o artifacts/frontend
```

## Configure both hosts

1. Configure `ConnectionStrings__cookbook` with an Npgsql connection string on the backend. Apply the [migration bundle](development.md#change-the-schema) separately before starting `dotnet artifacts/api/CastIronAndCursive.Web.dll`. The API assumes the schema is ready.
2. Set `ApiOrigin` on the frontend to the API service origin including scheme and port. Start with `dotnet artifacts/frontend/CastIronAndCursive.Frontend.dll`. Expose the frontend over HTTPS. It forwards `/api`, `/auth` and `/signin-google` to the API and keeps the browser on one origin. Use the [public frontend origin for Google](access.md).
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

Use one frontend for both HTTPS names. Keep the cookbook on `app.castironandcursive.com` when the beta ends so invitation links, bookmarks, host-only sessions and the Google callback keep the same origin. Keep the API and database on private networking. Set the following **before attaching either domain**.

| Where | Setting | Value |
| --- | --- | --- |
| Frontend | `CookbookHost` | `app.castironandcursive.com` |
| API | `Authentication__Google__PublicOrigin` | `https://app.castironandcursive.com` |
| Google web OAuth client | Authorized redirect URI | `https://app.castironandcursive.com/signin-google` |

In the frontend’s **Settings → Networking → Public Networking**, add `castironandcursive.com` and `app.castironandcursive.com` to the same HTTP port. With [Railway-managed DNS](https://docs.railway.com/networking/domains/railway-domains), select the purchased domain and its subdomain. Wait for both certificates. These use both [Hobby custom domain slots](https://docs.railway.com/networking/domains/working-with-domains) for this service.

- Open `https://castironandcursive.com` and confirm the invitation-only notice. The public root and `/index.html` serve static HTML. Check that `/api/me`, `/auth/google` and `/signin-google` return 404. A generated Railway host also gets the notice.
- Open `https://app.castironandcursive.com` and verify [family access](access.md) with synthetic accounts. Create invitations here so the links use the app origin. Verify that Google returns to this host and an uninvited account cannot read family data. Keep cookies host-only and exclude private responses from shared caches.

The app hostname is internet accessible. Family membership and permissions still govern access. Leaving `CookbookHost` unset serves the normal cookbook cover on every host, as in local Aspire.
