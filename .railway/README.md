# Railway infrastructure

Start with the [deployment guide](../docs/deployment.md#review-railway-infrastructure).
Run `npm ci --prefix .railway --ignore-scripts` and `npm --prefix .railway test` from the repository root.
These checks need no Railway credentials. The live plan is a separate step.

## Approve infrastructure in GitHub

[Railway infrastructure](../.github/workflows/railway.yml) is **off by default**. Railway still builds the application from GitHub independently. This workflow does not authorize the public cutover or change the release gates in #31 and #34.

When enabled, the workflow previews the latest `main` after [Verify Cast Iron and Cursive](../.github/workflows/verify.yml) succeeds on a push. It ignores deployment status events, including its own approval and apply events. GitHub can still list one skipped workflow after Verify when disabled. To retry against verified `main`, choose **Actions → Railway infrastructure → Run workflow → main**.

Review pending changes promptly. Railway's [Wait for CI](https://docs.railway.com/deployments/github-autodeploys#wait-for-ci) can hold the application deploy if it sees an outstanding approval on the same commit. Check the application deployment separately.

1. Open the run's **Summary** and scroll below the jobs to **Railway infrastructure preview — Production**. Compare **Before** and **After** for each resource or setting. The totals count table rows. **Unset** means Railway reported no explicit value. **Hidden** protects variable values, arbitrary commands and unrecognized settings. For the [private API](../docs/deployment.md#stage-the-private-api), check the source, region, Dockerfile, watch paths, `/app/efbundle` and timeouts. Review the variable references in the declaration. If you cannot verify a change, reject it. A clean plan finishes immediately. Errors, deletes and destructive changes stop the run.
2. Use **Review deployments → railway-infrastructure** to approve or reject the plan. Rejection prevents the apply job from running.
3. Only the SHA-256 digest passes between jobs. After approval the workflow regenerates the plan from the same commit. If its digest matches and the commit is still current and verified, [Railway](https://docs.railway.com/cli/config) applies that exact file with `--plan`. A final plan must show no changes. No plan file is uploaded.

## Set up before enabling

One [Railway project token](https://docs.railway.com/integrations/api#project-token) covers the target environment. It can deploy even during preview. GitHub gates the apply job, so review changes to the workflow, local action and `.railway/` before merging to `main`.

1. Restrict both [GitHub environments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments) to the branch `main`. Keep `railway-plan` free of required reviewers. On `railway-infrastructure`, require only `davidallyoung`, leave **Prevent self-review** unchecked and disable administrator bypass. This approval job needs no Railway secret.
2. Rehearse approval and rejection on disposable resources. Confirm separate runners generate matching digests and rejection skips apply.
3. In Railway **Project Settings → Tokens**, create a project token scoped to production. In GitHub **Settings → Environments → railway-plan**, add it once as the environment secret `RAILWAY_TOKEN`.
4. Set repository variables `RAILWAY_PROJECT_ID` and `RAILWAY_ENVIRONMENT_ID` to the production target. Set `RAILWAY_INFRA_ENABLED` to `true` last. Clear it to stop future runs and reject pending approvals separately.

## Recover safely

If the digest differs or `main` advances, start a fresh run and review it again. Railway does not guarantee byte-identical output. Even a formatting change stops deployment. If apply or verification fails, inspect Railway activity and staged edits before retrying.

If **Apply the approved plan** succeeds but **Compare live settings after apply** fails, Railway may already have changed production. The second table compares live settings with the declaration. Check the running replicas and volume locations separately. A clean plan compares configuration only. Do not repeat a write or remove storage to clear a failed check.

Never publish CLI logs or saved plan JSON. A proposed webhook can appear in `after.value` even if the displayed diff hides it. [Seal application secrets in Railway](../docs/deployment.md#supply-application-secrets) and use `preserve()` in the declaration. Leave ordinary settings readable.
