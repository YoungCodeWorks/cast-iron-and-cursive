# Deploy on Railway

These instructions are for authorized deployments of Cast Iron & Cursive. See the [full license terms](../LICENSE).

For automated releases from verified commits on `main`, follow the [release setup and recovery guide](releases.md).

Follow the [development setup](development.md#start-with-aspire) for the build tools. Publish two services from the repository root. Each needs the ASP.NET Core 11 Runtime. Only the frontend build needs Node.

```sh
dotnet publish src/CastIronAndCursive.Web -c Release -o artifacts/api
npm ci --prefix src/client
dotnet publish src/CastIronAndCursive.Frontend -c Release -o artifacts/frontend
```

1. Configure `ConnectionStrings__cookbook` with an Npgsql connection string on the backend. Apply the [migration bundle](development.md#change-the-schema) separately before starting `dotnet artifacts/api/CastIronAndCursive.Web.dll`. The API assumes the schema is ready.
2. Set `ApiOrigin` on the frontend to the API service origin including scheme and port. Start with `dotnet artifacts/frontend/CastIronAndCursive.Frontend.dll`. Expose the frontend over HTTPS. It forwards `/api`, `/auth` and `/signin-google` to the API and keeps the browser on one origin. Use the [public frontend origin for Google](access.md).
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
