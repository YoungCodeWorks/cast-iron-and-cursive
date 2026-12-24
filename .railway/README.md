# Railway infrastructure

Start with the [deployment guide](../docs/deployment.md#review-railway-infrastructure).
Run `npm ci --prefix .railway --ignore-scripts` and `npm --prefix .railway test` from the repository root.
These checks need no Railway credentials. The live plan is a separate step.

## Approve infrastructure in GitHub

[Railway infrastructure](../.github/workflows/railway.yml) is **off by default**. Railway still builds the application from GitHub independently. This workflow does not authorize the public cutover or change the release gates in #31 and #34.

After the app deploys, the [Railway success event](../.github/workflows/railway-deployed.yml) starts a preview on verified `main`. This keeps approval outside [Wait for CI](https://docs.railway.com/deployments/github-autodeploys#wait-for-ci). For a retry after a completed or failed deployment, choose **Actions → Railway infrastructure → Run workflow → main**. Revisit this trigger when #63 introduces watch paths.

1. Read the proposed changes in GitHub. The dashboard link opens the current Railway environment. A clean plan finishes immediately. Errors, deletes and destructive changes stop the run.
2. Use **Review deployments → railway-infrastructure** to approve or reject the plan. GitHub alone enforces the environment rules. Rejection withholds the deployment credentials.
3. After approval, the workflow checks the saved file digest and current verified commit. [Railway](https://docs.railway.com/cli/config) applies that file only if the source tree and live version still match. A read-only follow-up plan must show no changes.

## Set up before enabling

1. In a disposable project, prove that a dedicated [Viewer](https://docs.railway.com/projects/project-members) can run a clean plan and preview a harmless change without losing preserved variables. Confirm that it cannot deploy. This access is still unverified. Never use an admin or project token for planning.
2. Create two [GitHub environments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments), each restricted to the branch `main`. Keep the Railway integration’s existing environment separate.

   | Environment | Protection | Environment secrets |
   | --- | --- | --- |
   | `railway-plan` | No approval required | `RAILWAY_VIEWER_TOKEN` for the dedicated Viewer |
   | `railway-infrastructure` | Only `davidallyoung` as required reviewer. Leave **Prevent self-review** unchecked. Disable administrator bypass. | `RAILWAY_TOKEN` scoped to the production project environment and `RAILWAY_PLAN_PRIVATE_KEY` |

3. Verify the GitHub rules with a disposable deployment before adding production credentials. Check that rejection blocks the job and only David can approve it. Removing the reviewer rule in GitHub would remove the approval requirement.
4. Keep saved plans private. Generate a dedicated certificate outside the checkout. Set repository variables `RAILWAY_PLAN_CERT` (public PEM), `RAILWAY_PROJECT_ID` and `RAILWAY_ENVIRONMENT_ID`. Store the private PEM only in the protected environment.

   ```sh
   openssl req -x509 -newkey rsa:3072 -nodes -subj /CN=railway-plan -days 365 -keyout private.pem -out public.pem
   ```

5. Set the repository variable `RAILWAY_INFRA_ENABLED` to `true` last. Clear it to stop future runs and reject pending approvals separately.

## Recover safely

The encrypted plan expires after one day. For a missing artifact, changed environment or newer commit, start a new run. If apply or verification fails, inspect Railway activity and staged edits before retrying. Correct the declaration through a PR if needed.

Never publish CLI logs or saved plan JSON. A proposed webhook can appear in `after.value` even if the displayed diff hides it. [Seal application secrets in Railway](../docs/deployment.md#supply-application-secrets) and use `preserve()` in the declaration. Leave ordinary settings readable.
