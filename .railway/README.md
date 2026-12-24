# Railway infrastructure

Start with the [deployment guide](../docs/deployment.md#review-railway-infrastructure).
Run `npm ci --prefix .railway --ignore-scripts` and `npm --prefix .railway test` from the repository root.
These checks need no Railway credentials. The live plan is a separate step.

## Approve infrastructure in GitHub

[Railway infrastructure](../.github/workflows/railway.yml) is **off by default**. Railway still builds the application from GitHub independently. This workflow does not authorize the public cutover or change the release gates in #31 and #34.

After the app deploys, the [Railway success event](../.github/workflows/railway-deployed.yml) starts a preview on verified `main`. This keeps approval outside [Wait for CI](https://docs.railway.com/deployments/github-autodeploys#wait-for-ci). For a retry after a completed or failed deployment, choose **Actions → Railway infrastructure → Run workflow → main**.

1. Read Railway’s redacted diff in the GitHub job summary. The dashboard link opens the current environment. A clean plan finishes immediately. Errors, deletes and destructive changes stop the run.
2. Use **Review deployments → railway-infrastructure** to approve or reject the plan. GitHub alone enforces the environment rules. Rejection withholds the deployment credentials.
3. Only the SHA-256 digest of the full plan passes between jobs. After approval the same Viewer regenerates the file from the same commit. If its digest matches and the commit is still current and verified, [Railway](https://docs.railway.com/cli/config) applies that exact file with `--plan`, checking the source tree and live version. A read-only follow-up plan must show no changes. No plan file is uploaded.

## Set up before enabling

1. In a disposable project, prove that a dedicated [Viewer](https://docs.railway.com/projects/project-members) can run a clean plan and preview a harmless change without losing preserved variables. Confirm that it cannot deploy. This access is still unverified. Never use an admin or project token for planning.
2. Check the two [GitHub environments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments), each restricted to the branch `main`. Keep the Railway integration’s existing environment separate.

   | Environment | Protection | Environment secrets |
   | --- | --- | --- |
   | `railway-plan` | No approval required | `RAILWAY_VIEWER_TOKEN` for the dedicated Viewer |
   | `railway-infrastructure` | Only `davidallyoung` as required reviewer. Leave **Prevent self-review** unchecked. Disable administrator bypass. | The same `RAILWAY_VIEWER_TOKEN` plus `RAILWAY_TOKEN` scoped to the production project environment |

3. Verify the GitHub rules with a disposable deployment before adding production credentials. Check that rejection blocks the job and only David can approve it. Removing the reviewer rule in GitHub would remove the approval requirement.
4. Set the repository variables `RAILWAY_PROJECT_ID` and `RAILWAY_ENVIRONMENT_ID` to the production target. Verify that separate runners produce matching digests for an unchanged proposal.
5. Set the repository variable `RAILWAY_INFRA_ENABLED` to `true` last. Clear it to stop future runs and reject pending approvals separately.

## Recover safely

If the digest differs or `main` advances, start a fresh run and review it again. Railway does not guarantee byte-identical output. Even a formatting change stops deployment. If mismatches persist, check both Viewer credentials and the pinned CLI version. If apply or verification fails, inspect Railway activity and staged edits before retrying.

Never publish CLI logs or saved plan JSON. A proposed webhook can appear in `after.value` even if the displayed diff hides it. [Seal application secrets in Railway](../docs/deployment.md#supply-application-secrets) and use `preserve()` in the declaration. Leave ordinary settings readable.
