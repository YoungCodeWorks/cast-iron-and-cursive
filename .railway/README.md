# Railway infrastructure

Start with the [deployment guide](../docs/deployment.md#review-railway-infrastructure).
Run `npm ci --prefix .railway --ignore-scripts` and `npm --prefix .railway test` from the repository root.
These checks need no Railway credentials. The live plan is a separate step.

## Approve infrastructure in GitHub

[Railway infrastructure](../.github/workflows/railway.yml) is **off by default**. Railway still builds the application from GitHub independently. This workflow does not authorize the public cutover or change the release gates in #31 and #34.

Once enabled, the [Railway success event](../.github/workflows/railway-deployed.yml) for each deployed `main` revision starts a preview. This keeps the approval wait out of [Railway's application CI checks](https://docs.railway.com/deployments/github-autodeploys#wait-for-ci) and catches earlier infrastructure changes when merges overlap. Before introducing watch paths in #63, revisit how commits without a frontend build signal readiness. For a retry or drift check after a completed application deployment, choose **Actions → Railway infrastructure → Run workflow → main**. Manual runs also allow a failed deployment so you can repair infrastructure drift. If the status is pending or unavailable, the preview skips. A new run requires a successful Verify on the same commit. PRs only run offline tests.

1. Read the proposed changes in the plan job summary. Use **View current production settings in Railway** to compare them with the live environment. The link includes the project and environment IDs and opens the dashboard using your own Railway access. The proposal stays in GitHub. Review the commit for omitted settings and reject anything you cannot account for.
2. A clean plan (exit 0) finishes immediately. An actionable plan (exit 2 with a valid saved plan) waits for **Review deployments → railway-infrastructure**. Only `davidallyoung` can approve. CLI errors, deletes and destructive changes stop before approval. Handle destructive work separately with a recovery plan.
3. Approval releases the write credential to the apply job. It rechecks the policy, approval history, latest verified commit, Railway version and outstanding dashboard edits. It downloads the specific encrypted artifact from this run and checks the plan digest, run, attempt, commit, source tree and target before applying those exact bytes. A final read-only plan must return 0.

## Set up before enabling

1. Prove the planner's permissions in a disposable Railway project first. Use a dedicated account with only the [Viewer role](https://docs.railway.com/projects/project-members), no higher workspace access and an [account API token](https://docs.railway.com/integrations/api). Confirm that it can read membership, environment history and the configuration version. With the pinned CLI, check a clean plan and a saved nonempty plan for a harmless timeout change. Confirm preserved variables stay intact and that the account cannot deploy. **Viewer access to a complete preview is unproven.** If any check fails, keep the workflow disabled. Never give the planner a project token or a personal admin token.
2. In **Settings → Environments**, create two dedicated [GitHub environments](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments). For each, select **Selected branches and tags** and add only the branch `main`. Keep the Railway integration's existing environment separate.

   | Environment | Protection | Environment secrets |
   | --- | --- | --- |
   | `railway-plan` | No approval required | `RAILWAY_VIEWER_TOKEN` for the dedicated Viewer |
   | `railway-infrastructure` | Only `davidallyoung` as required reviewer. Leave **Prevent self-review** unchecked. Disable administrator bypass. | `RAILWAY_TOKEN` scoped to the production project environment and `RAILWAY_PLAN_PRIVATE_KEY` |

3. Before adding any write credentials, verify the protection rules. Run the following from the repository root after installing dependencies and signing in with GitHub CLI. It must exit successfully. The workflow repeats the same check before requesting approval and again before apply.

   ```powershell
   gh auth token | node --input-type=module -e "import {readFileSync} from 'node:fs'; import {checkApproval} from './.railway/approval.mjs'; await checkApproval(fetch,readFileSync(0,'utf8').trim())"
   ```

4. Generate a dedicated RSA key pair in a private location outside the checkout. Store the PKCS#8 private PEM only in the protected environment. Use the SPKI public PEM for the repository Actions variable `RAILWAY_PLAN_PUBLIC_KEY`. Set `RAILWAY_PROJECT_ID` and `RAILWAY_ENVIRONMENT_ID` to the IDs for **Cast Iron and Cursive** and **production**. Keep all tokens out of repository secrets and variables.

   ```sh
   openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out private.pem
   openssl pkey -in private.pem -pubout -out public.pem
   ```

5. Set the repository Actions variable `RAILWAY_INFRA_ENABLED` to `true` last. Start with a manual run on unchanged infrastructure and confirm the summary shows no changes. Clear the variable to stop future runs. Reject pending approvals separately.

## Recover safely

- Reject stale or unexpected proposals promptly. Only one apply can run at a time. Rejection and expiry leave production alone. The encrypted artifact is retained for one day. A missing artifact, changed configuration, superseded commit or invalid approval requires a **new** workflow dispatch. Re-running old jobs is blocked.
- If apply starts and then fails, or verification reports drift, check Railway activity and staged changes before proceeding. Reconcile the declaration or revert the infrastructure commit through a PR. Run a fresh plan on verified `main` and approve only the intended recovery. Avoid concurrent dashboard edits.
- Never publish CLI output or saved plan JSON. For example, a proposed webhook URL can appear in `variable.set` under `after.value` in the saved plan even when the readable diff hides it. [Seal application secrets in Railway](../docs/deployment.md#supply-application-secrets) and use `preserve()` in the declaration. Leave ordinary settings readable. Share only the filtered job summary and run link. Rotate the key pair together and discard pending proposals if the private key is exposed.
