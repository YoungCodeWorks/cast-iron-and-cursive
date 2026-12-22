# Deploy on Railway

These instructions are for authorized deployments of Cast Iron & Cursive. See the [full license terms](../LICENSE).

Follow the [development setup](development.md#start-with-aspire) for the build tools. Publish two services from the repository root. Each needs the ASP.NET Core 11 Runtime. Only the frontend build needs Node.

```sh
dotnet publish src/CastIronAndCursive.Web -c Release -o artifacts/api
npm ci --prefix src/client
dotnet publish src/CastIronAndCursive.Frontend -c Release -o artifacts/frontend
```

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
