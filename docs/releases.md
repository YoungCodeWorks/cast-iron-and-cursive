# Release the invite-only beta

The [Verify workflow](../.github/workflows/verify.yml) also handles releases. Production deployment is **off by default**. After setup, merging a reviewed change to `main` is the only routine release action.

## Prepare Railway with its dashboard agent

When ready, open [Railway Agent](https://docs.railway.com/ai/railway-agent) in the intended project. Review the proposed resources and costs before approving changes. Keep secrets out of chat.

> Plan the production environment for Cast Iron & Cursive. Inspect existing resources first. Show me the plan and cost estimate before creating or modifying anything. Reuse existing resources where possible.
>
> I need private PostgreSQL, a private photo bucket, and two empty services named api and frontend. GitHub Actions will upload each service with its own Dockerfile. Leave Git sources disconnected. Use /health with a 120-second timeout on both. Set /app/efbundle as the only pre-deploy command on api. Keep api private. Use Railway variable references for the API’s Npgsql connection and bucket access. Set frontend ApiOrigin to the private HTTP API origin including its service port.
>
> Set frontend CookbookHost to app.castironandcursive.com and the API’s Authentication__Google__PublicOrigin to https://app.castironandcursive.com. Then attach castironandcursive.com and app.castironandcursive.com to frontend only. Use Railway-managed DNS for both. List missing configuration by name only. Leave credentials and owner details for private entry. Do not deploy, enable auto-deploy, change GitHub or print secrets.

## One-time setup before enabling

1. Complete the beta and [security review](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34), including tested backups, session continuity, monitoring and recovery. Confirm the [two-domain frontend](https://github.com/YoungCodeWorks/cast-iron-and-cursive/pull/50) is on `main`. A package missing either HTML page stops before upload.
2. Follow the [deployment guide](deployment.md) for the private database, bucket and service variables. Use empty Railway services named `api` and `frontend` in the same `production` environment. Leave the Git source disconnected on both so pushes cannot bypass Verify. Use the default root Dockerfile and its start command. Each container reads Railway's assigned `PORT`.
3. Set the [pre-deploy command](https://docs.railway.com/deployments/pre-deploy-command) on **api only** to `/app/efbundle`. It runs inside Railway with the API database connection. Set both [health checks](https://docs.railway.com/deployments/healthchecks) to `/health` with a 120-second timeout. The release checks these paths, the migration hook and deployment state through the Railway API before uploading.
4. Before attaching either domain, set frontend `CookbookHost=app.castironandcursive.com`, API `Authentication__Google__PublicOrigin=https://app.castironandcursive.com` and register `https://app.castironandcursive.com/signin-google` with Google. Attach both domains to the frontend. Preserve the browser host and HTML bytes through any edge proxy. Disable shared caching of private responses.
5. Protect `main` with required review and both Verify matrix checks. Require trusted review of workflow and release code, restrict bypass and prevent force pushes. Restrict the GitHub **production** environment to the `main` branch only, excluding tags and pull requests. Assign the release owner responsibility for deployment access, pinned dependencies, advisories and failure notifications.
6. In that environment, set variable `RAILWAY_PROJECT_ID` and secret `RAILWAY_TOKEN` using a [project token](https://docs.railway.com/integrations/api) scoped to the production environment. Keep database, bucket and OAuth credentials in Railway. Confirm the release owner receives failed workflow notifications.
7. After sign-off set the **repository variable** `RAILWAY_RELEASE_ENABLED` to `true`. The next verified push to `main` starts the release. Validate the first deployment with synthetic accounts, including Google return, invitation redemption and denied access for an uninvited account.

## What runs

Pull requests and main pushes run family and preview checks on Blacksmith. Preview publishes both applications, tests them, bundles EF migrations, builds the runtime images and runs the [release tests](../release/deploy.test.mjs) with fake HTTP and CLI responses. Run `node --test release/deploy.test.mjs` locally without credentials.

Enabled main pushes upload the two published directory trees for one day. Treat those files as public. Both suites must pass before a separate GitHub runner can use the production environment. It downloads this run’s package, verifies the pinned CLI checksum and confirms that the tested SHA still heads `main` before uploading. A superseded revision stops even if the newer revision later fails verification.

Production jobs queue one at a time. Once a release starts uploading, a newer push lets it finish. The CLI sends each directory as a separate build context. Railway builds the pinned runtime image, applies the bundle before API startup and gates traffic on health. Only a successful API deployment permits the frontend upload. The final checks compare both HTTPS roots with their published HTML, require a public session request to return 404 and verify a signed-out session on the app host with Google enabled and preview off. They make no writes.

## Stop and recover

- Set the repository switch to `false` to stop new releases. Check already queued jobs separately. Avoid cancelling an active migration. A CLI timeout (10 minutes per service) or job timeout (25 minutes) can leave Railway working. Check the deployment bearing the commit SHA in Railway before retrying. The next release rejects an unfinished latest deployment.
- On migration or API failure, the frontend upload stops. Inspect the active version and migration status privately. A failed deployment can leave schema changes behind. Keep migrations compatible with the previous API. Never automatically run a down migration.
- On frontend or smoke failure, inspect both active revisions. A successful service can already be serving traffic. Use a reviewed revert on `main` when compatible, or fix forward if the schema has advanced. Rehearse recovery with disposable data. For emergency intervention, record the operator, reason, affected SHAs, recovery and verification privately. Repeat the domain checks before resuming.
- To rotate access, pause releases, replace the environment secret with a new production project token, verify the next supervised release and revoke the previous token. Revoke immediately on suspected exposure. Review the CLI checksum, action pins and runtime image digest when upgrading.

Keep the deployment and smoke checks separate from the decision to invite real relatives.
