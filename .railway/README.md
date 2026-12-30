# Railway infrastructure

Start with the [deployment guide](../docs/deployment.md#review-railway-infrastructure).
Run `npm ci --prefix .railway --ignore-scripts` and `npm --prefix .railway test` from the repository root.
These checks need no Railway credentials. The live plan is a separate step.

## Approve infrastructure in GitHub

[Railway infrastructure](../.github/workflows/railway.yml) has three targets. The default `infrastructure` target previews settings when `RAILWAY_INFRA_ENABLED` is true. The separate `frontend` and `api` targets require a manual run and approval. A push never selects an application. Keep both Railway sources disconnected so GitHub pushes cannot bypass approval.

Railway CLI 5.91.2 stores a disconnected source as absent. Declaring `source: empty()` can disconnect a repository, but each subsequent plan proposes the same change from `null` to `empty`. Omit `source` in steady state. Since this leaves existing sources unmanaged, the workflow checks both services directly with `railway status` before preview, before and after apply, and before an application upload. If this check fails, inspect **Settings → Source** on both services and confirm the project and environment before proceeding.

When enabled, the infrastructure workflow previews the latest `main` after [Verify Cast Iron and Cursive](../.github/workflows/verify.yml) succeeds on a push. It ignores deployment status events, including its own approval and apply events. To retry against verified `main`, choose **Actions → Railway infrastructure → Run workflow → main → infrastructure**.

1. Use **Review deployments → production** to allow the preview to read production. Open the run's **Summary** and scroll to **Railway infrastructure preview — Production**. Compare **Before** and **After** for each resource or setting. The totals count table rows. **Unset** means Railway reported no explicit value. **Hidden** protects variable values, arbitrary commands and unrecognized settings. For the [private API](../docs/deployment.md#stage-the-private-api), check the source, region, Dockerfile, watch paths, `/app/efbundle` and timeouts. Review the variable references in the declaration. If you cannot verify a change, reject it. A clean plan finishes immediately. Errors, deletes and destructive changes stop the run.
2. When a plan has reviewable changes, review the pending apply job in the same environment. Rejection prevents the apply job from running.
3. Only the SHA-256 digest passes between jobs. After approval the workflow regenerates the plan from the same commit. If its digest matches and the commit is still current and verified, [Railway](https://docs.railway.com/cli/config) applies that exact file with `--plan`. A final plan must show no changes. No plan file is uploaded.

## Release one service

1. Check the prerequisites for the [frontend notice](../docs/deployment.md#deploy-the-public-beta-notice) or [private API](../docs/deployment.md#first-manual-release). Choose **Actions → Railway infrastructure → Run workflow** on `main`. Select `frontend` or `api`. Each run releases only that service.
2. The workflow checks that the selected SHA is still the tip of `main` and its push run of Verify succeeded. Review the service and SHA in the run title before approving the release job in `production`. Approval covers that service and revision only.
3. After approval the upload job shares a production lock with infrastructure changes. It requires a clean plan and no staged Railway edits, checks Verify and the branch tip again, then runs [`railway up`](https://docs.railway.com/cli/up) from a clean checkout. It requires an explicit success result. Check deployment status in Railway if the job fails or times out. An upload may continue after GitHub stops waiting. Start a fresh run for a new approval.

The infrastructure switch controls previews only. Restrict direct Railway uploads and dashboard changes to authorized operators because those paths bypass GitHub.

## Set up before enabling

One [Railway project token](https://docs.railway.com/integrations/api#project-token) covers the target environment. It can deploy even during preview. GitHub gates the apply job, so review changes to the workflow, local action and `.railway/` before merging to `main`.

1. Use one [GitHub environment](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments), `production`, for production infrastructure, both service releases and [session certificates](../docs/deployment.md#prepare-github-for-session-certificates). Restrict it to the branch `main`, require `davidallyoung` as reviewer, leave **Prevent self-review** unchecked and disable administrator bypass. Approval is required even for live previews.
2. Rehearse approval and rejection on disposable resources. Confirm separate runners generate matching digests and rejection skips apply.
3. Before switching workflows, save the existing production-scoped `RAILWAY_TOKEN` in `production`. GitHub does not transfer secrets between environments. Keep the old credential and approval environments protected until all earlier runs have completed or been canceled and the first approved preview in `production` succeeds. For a new installation, add the token once from Railway **Project Settings → Tokens**.
4. Set repository variables `RAILWAY_PROJECT_ID` and `RAILWAY_ENVIRONMENT_ID` to the production target. Set `RAILWAY_INFRA_ENABLED` to `true` last. Clear it to stop future infrastructure previews and reject pending approvals separately.

## Recover safely

Reject or cancel stale approvals before starting another operation. Apply, release and certificate jobs share the production lock.

If the digest differs or `main` advances, start a fresh run and review it again. Railway does not guarantee byte-identical output. Even a formatting change stops deployment. If apply or verification fails, inspect Railway activity and staged edits before retrying.

If **Apply the approved plan** succeeds but **Compare live settings after apply** fails, Railway may already have changed production. The second table compares live settings with the declaration. Check the running replicas and volume locations separately. A clean plan compares configuration only. Do not repeat a write or remove storage to clear a failed check.

Never publish CLI logs or saved plan JSON. A proposed webhook can appear in `after.value` even if the displayed diff hides it. [Seal application secrets in Railway](../docs/deployment.md#supply-application-secrets) and use `preserve()` in the declaration. Leave ordinary settings readable.
