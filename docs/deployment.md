# Deploy on Railway

These instructions are for authorized deployments of Cast Iron & Cursive. See the [full license terms](../LICENSE).

## Review Railway infrastructure

[`.railway/railway.ts`](../.railway/railway.ts) declares the public `frontend`, private `api`, private `cookbook` PostgreSQL service and private `photos` bucket in the **production** environment of **Cast Iron and Cursive**. [Railway Infrastructure as Code](https://docs.railway.com/infrastructure-as-code) runs separately from application builds. After applying this configuration, both applications use the same [manual GitHub release workflow](../.railway/README.md#release-one-service). A merge alone ships neither application.

For the approval workflow, follow the [GitHub setup and recovery guide](../.railway/README.md#approve-infrastructure-in-github). One Railway project token powers preview, apply and verification. Keep the workflow disabled until GitHub approval and rejection have been tested.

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

Once the declaration is applied, the plan must show **no changes** (exit 0). Exit 2 means changes are pending. Check the target and reconcile differences before proceeding. Other failures, including missing credentials, leave the comparison unverified.

To reimport live settings, run `npm --prefix .railway run pull -- --force` only in a clean checkout. This overwrites the local TypeScript file. Inspect the diff, rerun the tests and repeat the plan. The generated Railway domain is omitted on import. Verify the GitHub deployment trigger and domain target port separately after changes.

The importer uses `preserve()` to keep existing variable values in Railway. Supply these values separately for a fresh environment. With managed variables, removing a variable from the declaration can remove it from the service. Avoid `--include-variables`, `--decrypt-variables` and `--show-values` to keep secrets out of files and logs.

For later changes, edit the TypeScript file and review the diff, redacted plan and expected cost together. Only run [`railway config apply`](https://docs.railway.com/cli/config) after explicit approval for the same project, environment and changes. Verify the next plan shows no changes. Keep production credentials out of PR jobs.

### Provision private PostgreSQL

The first [database plan](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/61) moves the frontend's single replica from Amsterdam to US East (`iad`, Virginia) and creates `database.cookbook` in the same US region. Check the GitHub summary for both replica changes, PostgreSQL 18 and 5,000 MB of persistent storage in Virginia. Reject any unrelated change. The [database](https://docs.railway.com/databases/postgresql) uses private networking by default. Keep public domains and TCP proxies disabled. Leave the public notice disconnected.

After approval, check that the follow-up plan is clean, the frontend is healthy only in Virginia and the beta notice still works. Keep the future API and photo bucket in Virginia too. Check that Railway reports a healthy database with the volume mounted at `/var/lib/postgresql/data`. Verify the [template's `PGDATA`](https://github.com/railwayapp-templates/postgres/blob/main/README.md) points inside that mount before writing data. Verify there is no public database route or TCP proxy. Record the actual major version, region, capacity and [usage](https://docs.railway.com/pricing) for [#24](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/24). If provisioning fails, inspect the service and volume before retrying. Keep the volume intact.

The [private API](#stage-the-private-api) declaration supplies this **API-only** Npgsql value with Railway references. Keep the resolved value out of logs and the frontend.

```dotenv
ConnectionStrings__cookbook=Host=${{cookbook.RAILWAY_PRIVATE_DOMAIN}};Port=${{cookbook.PGPORT}};Database=${{cookbook.PGDATABASE}};Username=${{cookbook.PGUSER}};Password=${{cookbook.PGPASSWORD}};SSL Mode=Require
```

Both the frontend and PostgreSQL request [Railway Serverless](https://docs.railway.com/deployments/serverless). After approval, verify a new database deployment picked up the setting and check for sleep after 5–10 minutes without outbound traffic. The first connection can take longer. Test a cold connection during API rollout. Check whether connection pools or frequent database health probes prevent sleep before estimating savings. Storage remains billable while compute sleeps.

Check private connectivity from the API environment and confirm the database is empty before the first migration. Stop if it contains legacy data and follow the Descope cutover below. Run `/app/efbundle` only as the API pre-deploy command. Before inviting families, save a synthetic draft through the API, restart PostgreSQL and reopen the draft. Record the backup schedule and a restore rehearsal under [#25](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/25).

### Provision private photo storage

For [#62](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/62), approve only one addition, `bucket.photos` in Virginia (`iad`). [Railway buckets](https://docs.railway.com/storage-buckets) are private and the region is fixed at creation. After approval, confirm the live region and a clean follow-up plan. Track storage separately from the database volume in [#24](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/24) and include photos in the [restore rehearsal](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/25).

When the [private API](#configure-both-hosts) is available, write and read a synthetic image, verify an anonymous read of the same object fails, then delete the test object. Through the API, verify that the original and preview survive an API replacement and that signed-out users and other families cannot read either image.

### Supply application secrets

Use [sealed Railway variables](https://docs.railway.com/variables#sealed-variables) only for secrets. Supply secret values directly to the service that needs them and select **Seal** in the variable menu. Examples include the Descope client secret, session certificates containing private keys and any credential-bearing connection string you supply. Keep public settings such as `CookbookHost`, `ApiOrigin` and the Descope client ID readable.

For credentials Railway manages, use [service references](https://docs.railway.com/variables#reference-variables) such as `${{photos.SECRET_ACCESS_KEY}}` so you never copy the underlying value. In `.railway/railway.ts`, use `preserve()` for sealed variables. It keeps the value already in Railway and does not seal it. Never pass application secrets through the GitHub planning job.

Sealing is irreversible. Provision sealed values separately for each environment, including duplicates. To rotate one, use **Edit** on the individual variable and start a fresh infrastructure plan after the change.

## Deploy the public beta notice

Keep the app hostname unattached, `ApiOrigin` unset and the API, database, storage and Descope credentials out of this deployment. Use the same approval process for the notice as for the private API.

1. Use a single `frontend` service. Set `CookbookHost=app.castironandcursive.com` before exposing it. This reserves the cookbook for that hostname. Without this variable the frontend shows the regular cookbook cover.
2. Use the repository root as the build context. Set [`RAILWAY_DOCKERFILE_PATH`](https://docs.railway.com/builds/dockerfiles#custom-dockerfile-path) to `/release/frontend/Dockerfile` and set the health check to `/health` with a 60-second timeout. Leave custom build, start and pre-deploy commands empty.
3. Leave the GitHub source disconnected. For a new build [release `frontend`](../.railway/README.md#release-one-service) from verified `main`.
4. Attach a generated Railway hostname or `castironandcursive.com` to the frontend. Check that `/` and `/index.html` show “Internal beta by invitation only”, `/health` returns 200 and `/client-config`, `/api/me`, `/auth/descope` and `/auth/descope/callback` return 404.

## Stage the private API

The [#63](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/63) infrastructure change created `service.api` and disconnected `service.frontend` from GitHub. Both services now use manual uploads. The [approval workflow](../.railway/README.md#approve-infrastructure-in-github) checks both live sources separately from the plan. Expect one serverless API replica configured in Virginia, no public API domain or TCP proxy, and no change to the frontend domain, database or bucket. Review the running cost of the extra replica and possible database wake-ups with [#24](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/24) before the first release.

After approval verify the follow-up plan is clean, the API has no deployment, and the [beta notice](#deploy-the-public-beta-notice) still rejects app routes. Leave `ApiOrigin` unset. The declaration sets the database and photo references, Descope enablement and public origin. Check reference targets without printing their values. Supply the [session certificate](#protect-session-keys), [Descope settings and initial owner](access.md#configure-descope-for-the-hosted-beta) privately. A `preserve()` entry does not provision a value.

## Build directly on Railway

Keep automatic deployments disabled for both services until MVP and security sign-off under [#34](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34). Check **Settings → Source** on both services after applying the plan. Confirm the existing notice still works and no GitHub deployment trigger remains.

Use the repository root as the build context for both services. Leave custom build and start commands empty. Configure the Dockerfile path and health check on each service before release.

| Service | `RAILWAY_DOCKERFILE_PATH` | Networking | Pre-deploy command |
| --- | --- | --- | --- |
| `frontend` | `/release/frontend/Dockerfile` | Public HTTPS | None |
| `api` | `/release/api/Dockerfile` | Private | `/app/efbundle` |

The API needs no public domain. Browsers send `/api` and `/auth` requests to `app.castironandcursive.com`. The frontend forwards them to the API's [private Railway address](https://docs.railway.com/networking/private-networking) using `ApiOrigin`.

Both images listen on Railway’s `PORT`, use `/health` for readiness and run as non-root users on [Ubuntu Chiseled runtimes](https://github.com/dotnet/dotnet-docker/blob/main/documentation/distroless.md) without a shell. The API includes ICU and time-zone data. Its [pre-deploy command](https://docs.railway.com/deployments/pre-deploy-command) runs the migration bundle. A failed migration stops that deployment.

**One-time Descope cutover.** Start the beta with a fresh database. Before running the bundle against an existing database, stop the old API, take a backup and check the [identity migration limits](access.md#start-the-first-family). The migration drops a column the old API reads. Keep the cookbook offline while deploying the Descope API first and the frontend second. If you need to revert, restore the matching database backup and application versions together. Follow the [recovery checks](access.md#before-reopening-a-restored-database) before reopening access.

### First manual release

1. Complete [staging](#stage-the-private-api) and the [database checks](#provision-private-postgresql) first. Verify every required setting is present. [Release `api`](../.railway/README.md#release-one-service) from verified `main` using the same GitHub approval as the frontend. The workflow waits for a human decision and checks the revision again before upload.
2. Confirm the pre-deploy container runs only `/app/efbundle` from that image against private PostgreSQL. Railway waits for exit 0 before starting the API. The 300-second limit bounds lock waits. A timeout or nonzero exit stops the release. Check the migration history and database state before retrying the same revision. A repeat skips completed migrations. Keep production migrations out of API startup and GitHub runners.
3. Check `/alive` and `/health` over the private network on the assigned port. Verify a database-backed operation, such as looking up a nonexistent synthetic 43-character invitation with `POST /api/accept` and the [write header](development.md#work-on-the-api). Expect the invalid invitation response (400). A signed-out session alone does not exercise the schema.
4. Before connecting [both hosts](#configure-both-hosts), update the declaration and offline checks together. Keep the API private. At the [hostname cutover](#launch-the-invite-only-beta), verify sign-in and invitation acceptance with synthetic accounts. Save a draft with a photo, replace the API and reopen both with the same session. Verify revoked access stays blocked. Record redacted results and the SHA in [#14](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/14).

**Recovery.** The previous API can still be serving traffic during pre-deploy. Use backward-compatible migrations and defer destructive changes until the previous release is retired. Rolling back the image leaves applied migrations in place. If the schema is incompatible, block traffic and writes, restore the matching pre-release database and photo backup, restore compatible app versions and certificates, and [reconcile access](access.md#before-reopening-a-restored-database) before reopening.

After [#31](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/31) and [#34](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34) sign-off, connect both services to `main` with **Wait for CI** enabled. Verify [watch paths](https://docs.railway.com/deployments/monorepo#watch-paths) against deployment history. Client changes should build only the frontend, API or migration changes only the API, shared inputs both and docs alone neither.

## Publish outside Docker

Follow the [development setup](development.md#start-with-aspire) for the build tools. Publish two services from the repository root. Each needs the ASP.NET Core 11 Runtime. Only the frontend build needs Node.

```sh
dotnet publish src/CastIronAndCursive.Web -c Release -o artifacts/api
npm ci --prefix src/client
dotnet publish src/CastIronAndCursive.Frontend -c Release -o artifacts/frontend
```

## Configure both hosts

1. Configure [Descope and the initial owner](access.md#configure-descope-for-the-hosted-beta), [session keys](#protect-session-keys) and `ConnectionStrings__cookbook` on the backend. Apply the [migration bundle](development.md#change-the-schema) separately before starting `dotnet artifacts/api/CastIronAndCursive.Web.dll`. The API assumes the schema is ready.
2. Set `ApiOrigin` on the frontend to the API service origin including scheme and port. Start with `dotnet artifacts/frontend/CastIronAndCursive.Frontend.dll`. Expose the frontend over HTTPS. It forwards `/api` and `/auth` to the API and keeps the browser on one origin. Use the [public frontend origin for Descope](access.md).
3. Bind each service to its assigned port using `ASPNETCORE_HTTP_PORTS`. Check `/health` and `/alive` on each service. API readiness includes the configured database. Check `/api/me` through the frontend to verify the proxy connection. For the two-domain beta, run this check on the app hostname.
4. Verify the [private photo bucket](#provision-private-photo-storage) references on the **API only**. The references resolve to the base HTTPS endpoint and the actual S3 bucket name, including its unique suffix.

```dotenv
Photos__Endpoint=${{photos.ENDPOINT}}
Photos__Bucket=${{photos.BUCKET}}
Photos__AccessKey=${{photos.ACCESS_KEY_ID}}
Photos__SecretKey=${{photos.SECRET_ACCESS_KEY}}
Photos__Region=${{photos.REGION}}
```

The default URL style is virtual-hosted. Set `Photos__ForcePathStyle=true` only if the bucket’s Credentials tab specifies path style. Aspire sets this for local SeaweedFS. The API needs GetObject, PutObject and DeleteObject in the private bucket. Without storage configuration, uploads and authorized photo reads return 503. Typed entry still works.

Back up the bucket together with PostgreSQL. Each family, recipe and photo UUID (lowercase, without hyphens) identifies a prefix containing `original` and `preview`. Preserve keys on restore. Compare against **all** revision rows before reclaiming any unreferenced objects left by an interrupted write. Rolling back the photo migration drops photo references, so restore the matching database backup to recover them.

## Protect session keys

The family API uses ASP.NET Core Data Protection to protect browser cookies. `PersistKeysToDbContext` stores the key ring in the cookbook database’s `session_keys` table. All replicas must share that database, the certificate settings and the application name `CastIronAndCursive.Family.{EnvironmentName}`. Keep the environment name stable across releases. Local preview is isolated. Restrict table access to the API and authorized database maintenance.

Railway handles HTTPS separately. The API wraps new Data Protection keys with the slot selected by `SessionKeys__ActiveCertificate` (`A` or `B`). It can decrypt with either configured slot. Each of `SessionKeys__CertificateA` and `SessionKeys__CertificateB` holds one [sealed](#supply-application-secrets) base64 passwordless PFX containing its RSA private key. Only the private API needs these settings.

**Legacy deployments** must pause before updating the API. The new host and workflow reject `SessionKeys__Certificate` and `SessionKeys__PreviousCertificate`, even alongside new slots. Keep the existing deployment running while planning a separately approved cutover. If verified original PFXs exist, rehearse with the current certificate in A, any previous certificate in B and A selected. Verify the restored ring and sessions before stopping writes and migrating the settings together, including the active marker below. Otherwise plan a [session reset](access.md#recover-device-access). Never initialize over an existing ring or try to export a sealed slot.

Apply the migration before starting the first replica. Rolling it back drops `session_keys`, so back up the database first. Cookies issued with an earlier container’s private key ring may require a [fresh sign-in or invitation](access.md#recover-device-access). For later deployments, replace one replica at a time and [verify session continuity](development.md#rehearse-session-recovery) before retiring the old replicas.

### Prepare GitHub for session certificates

Use [API session certificates](../.github/workflows/session-certificates.yml) on verified `main`. Use the [same protected production environment](../.railway/README.md#set-up-before-enabling) as the frontend, API and infrastructure. The environment is named `production`. Every live job needs approval. Keep credentials out of repository secrets and PR checks.

Reuse `RAILWAY_PROJECT_ID`, `RAILWAY_ENVIRONMENT_ID` and the existing `RAILWAY_TOKEN`. Set `RAILWAY_API_ID` in `production` to the private `api` in **Cast Iron and Cursive → production**. The built-in read-only GitHub token checks the verified commit. Run `pwsh -NoProfile -File scripts/Test-SessionCertificates.ps1` with PowerShell 7.5 or later for the offline checks.

**Railway holds the only copy of each certificate.** Losing or retiring a slot permanently prevents recovery of database keys wrapped by it. This includes keys in older PostgreSQL backups. Allow for fresh sign-ins and replacement guest invitations when restoring. Continue backing up PostgreSQL and photos.

The workflow reads variable names, seal status and timestamps. It sets one plain marker (`SESSION_ACTIVE_A=true` or `SESSION_ACTIVE_B=true`) alongside the selector so the next run can identify the selected slot without fetching values. The API rejects a conflicting marker. Keep session settings under workflow control.

### Initialize the private API

Before using a real PFX, verify on the unused private API with a disposable, non-sensitive test variable that Railway honors sealing and preserves an occupied setting when deployment is suppressed. Check the existing setting’s identity and timestamp and confirm in the dashboard that the value cannot be revealed. Remove only that test setting under review. Stop if these checks fail or cannot be performed.

For **every operation**, first dispatch with `review_digest` blank. Read the target, occupancy, seal status, active slot, latest deployment and proposed changes in the job log. A hidden value still occupies a slot. Compare the plain selector in Railway with the active slot in the plan before and after each change. Stop on a mismatch or incomplete metadata. Verify no staged changes in Railway and coordinate exclusive access until the run finishes. Railway commits the environment's entire staged patch. Apply checks that the pending patch is empty immediately before staging and shares the production release lock. Neither check can lock dashboard editors.

**The first initialization is the live rehearsal.** Use the existing private API before its first deployment. Choose `operation=initialize`. Before approving a write, confirm the database is empty and has no prior key ring. Stop if this cannot be verified. To apply, dispatch again with the same inputs, the dry-run digest and `checks_confirmed` checked. Review and approve the job. The approved runner generates a two-year RSA certificate in memory, reimports the PFX to validate the private key and writes it directly to sealed A. The same patch selects A and suppresses deployment.

The workflow checks the committed metadata and plans initialization again. Expect sealed A, empty B, an unsealed selector and no deployment. Dispatching `initialize` again before the first release must report **Already initialized** without writing to Railway. Confirm the selector reads A and only `SESSION_ACTIVE_A` is present as the active marker. If any check fails, stop before deploying. Treat an unsealed PFX as exposed. Only discard a failed installation after confirming it has never protected a key and reviewing the exact settings to remove.

Keep the verified certificate in A. Record the installation date and approved run. Schedule rotation well before expiry. Release the API separately through [Railway infrastructure](../.railway/README.md#release-one-service) after completing its other prerequisites.

### Rotate keys and certificates

Data Protection periodically creates new keys. Keep older keys available so existing cookies remain readable. A wrapping certificate protects those keys at rest. [Changing the certificate](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/configuration/overview#unprotect-keys-with-any-certificate-unprotectkeyswithanycertificate) affects newly written keys and leaves existing rows encrypted under their original certificate.

Use the two-dispatch review above for each step. Keep deployment manual under [#34](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34). Only approve the next operation after checking the previous release. Railway deployment status alone cannot prove cookie continuity.

1. **Preload** with `operation=preload`. Starting with A selected, this generates and seals B only if B is empty. Release `api` through Railway infrastructure. Confirm every replica was replaced, loaded both certificates and can reopen a synthetic guest draft and a linked contributor's draft with their existing cookies. Wake a sleeping service and verify deployment health before continuing.
2. **Activate** with `operation=activate`. The latest deployment must have succeeded after preload. Confirm the deployment ID and session checks at approval. This switches the selector and active marker to B. Release `api` again. Check old sessions after replacement and both old and newly issued sessions after a new key activates. Record when the last replica stopped issuing or renewing cookies under keys wrapped by A. This can be much later than activation.
3. **Confirm** with `operation=confirm` only after every replica is on the new release and has stopped using A for issuance and renewal. For each replica, verify a newly issued synthetic session against a current isolated database copy configured with B alone. Check that the expected member loads at `/api/me`. Keep all cookie material private. If any check fails or the old key is still in use, wait. Approval writes the deployment and workflow run IDs to the plain Railway variable `SESSION_ROLLOVER_CONFIRMED` without deploying. Its Railway update time starts the 30-day retention period. Repeat confirmation if old-key use resumes.
4. **Retire** with `operation=retire` after at least 30 full days from confirmation. Verify required sessions and revocations on an isolated restore with only B. Removing A is irreversible. If evidence is missing, keep A. Review the retirement dry run and approve the separate removal run. Release `api` and verify again. The next preload uses A.

For single-slot checks, use a separately reviewed process on the same private API service with access to its sealed settings. Point the check at the isolated database copy and omit the old slot from that process’s configuration only. Never export certificates or change the live slots for a test. If this check is unavailable, keep both slots.

**Resume or roll back.** After either settings change, retry only the failed API release. An occupied standby after preload needs a successful release and verification before activation. After activation, retry the release with both slots or use `operation=rollback` and release again to select the previous slot. Rollback keeps both certificates and clears confirmation. Restart the retention clock after any renewed old-key use. Routine rotation preserves access. For exposure, follow the [incident procedure](access.md#recover-device-access).

If a settings write was interrupted, stop all releases. Check for a staged patch before retrying. Discard only a confirmed uncommitted maintenance patch after review. If the commit succeeded, compare the slot metadata and plain selector with the approved plan and resume at the next verification step. Stop when uncertain. Never replace an occupied certificate or delete the ring to resume.

**Recovery.** Restore PostgreSQL with traffic blocked and check the required keys against the slots still installed on the same API. If a needed certificate is gone, follow the [session reset procedure](access.md#recover-device-access) and [reconcile access](access.md#before-reopening-a-restored-database) before reopening. Never print or upload PFXs, cookies, key XML or environment dumps.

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
