# Try Descope email sign-in locally

In the local Aspire preview, sign in once to choose among your cookbooks. Each membership has its own role. Invited contributors can link an email and return to their drafts on another device. The [hosted cookbook](access.md) uses a separate Descope project.

## Set up a test project

Use one Descope project for local and non-production sign-in. Identify it by its project ID in the issuer URL, even if the company and project share a display name. Reserve a separate project for production with its own users, issuer, credentials and approved callbacks. Keep localhost callbacks in the non-production project only.

1. In the [Descope console](https://app.descope.com/), use a separate development project. Open **Applications** and select the default [OIDC application](https://docs.descope.com/identity-federation/applications/oidc-apps). Set **Client Authentication** to **Confidential**. Use Descope's standard issuer domain.
2. Check the **Flow Hosting URL**. In **Flows**, edit the flow it names (usually `sign-up-or-in`). Choose [Sign Up or In / OTP](https://docs.descope.com/auth-methods/otp) with email delivery and a code verification step. Save and test the flow with a test inbox. For an email-only test, remove other sign-in choices from that flow.
3. Allow `openid` and `email`. Check the [attribute scopes](https://docs.descope.com/resources/attribute-scopes) if you customized them. The app needs a signed ID token for this client containing `sub`, `email` and `email_verified=true`. Copy the **Issuer URL** (usually `https://api.descope.com/<project-id>`), **Client ID** and **Client Secret** from the OIDC application. Use the issuer without the discovery suffix. Keep keys, codes, callback queries and invitations private.

## Start the cookbook

Follow the [development prerequisites](development.md#start-with-aspire). Run Docker with Linux containers. Leave `Authentication:Descope:PublicOrigin` and `Family:OwnerEmail` unset. Either switches off sample mode.

From the repo root in PowerShell, run the following. You only need the first two commands on a fresh checkout.

```powershell
dotnet tool restore
npm ci --prefix src/client
./scripts/Set-DescopePreview.ps1
./scripts/Set-DescopeManagementKey.ps1
dotnet run --project src/CastIronAndCursive.AppHost
```

If the issuer and client ID are already in local user secrets, use `./scripts/Set-DescopePreview.ps1 -UseSavedProject` instead of the setup command above. Verify the displayed issuer belongs to the development project before entering the confidential application's client secret.

The script normally prompts for the three application values and masks the secret. It sets `Authentication:Descope:Enabled`, `Issuer`, `ClientId` and `ClientSecret` under the same prefix in .NET user secrets. These are unencrypted files outside the repo, shared by local checkouts with this user secrets ID. Only use development credentials. The API handles the code exchange with PKCE. The frontend has no provider secret.

### Local management access

In **Company Settings → Management Keys**, create a [project-level management key](https://docs.descope.com/management) scoped only to **CastIronCursive-NonProd**. Use **User Testing** for generating codes and **Infra Management – Read & Write** for loading the project and updating the OIDC application. Use a short expiry. Keep this credential separate from the OIDC client secret.

Run `./scripts/Set-DescopeManagementKey.ps1` in each PowerShell session that needs management access. It reads the saved local issuer, prompts privately for the raw key and sets `DESCOPE_PROJECT_ID` and `DESCOPE_MANAGEMENT_KEY` for the current process and its children. If your terminal already has `DESCOPE_MANAGEMENT_KEY`, skip this step. Aspire discovers the project ID from the login redirect. The code helper uses `DESCOPE_PROJECT_ID` when provided or reads the ID saved after successful callback registration in this checkout. Never put the key in Vite settings, source control or a command line. Close the terminal to clear session-only values. Run `aspire run --detach` if you want to use the same terminal to generate codes.

### Register the callback

Start one checkout at a time when sharing an OIDC client. Descope accepts a replacement redirect list, so concurrent registrations can overwrite each other. The helper only retires URLs it added itself.

During a local Development run, Aspire starts **descope-callback** after **web** is healthy. It checks that the sample uses Descope and reads the exact redirect from the web sign-in challenge. It checks the project, client ID and issuer, then updates the non-production application's **Approved Redirect URLs** directly through the Descope API. Wait for **descope-callback** to finish successfully. It skips an unchanged URL, preserves other redirects and retires stopped localhost callbacks recorded for this checkout in `artifacts/descope-callback.json`. If you clear that file, remove any obsolete entries manually.

If the key is unavailable or the application has additional settings the helper cannot preserve, **web** still starts. Check **descope-callback** logs and use the displayed URL (`http://localhost:<web-port>/auth/descope/callback`) in **Approved Redirect URLs** manually. Avoid wildcards. You can retry registration without restarting by setting `$env:COOKBOOK_WEB_ORIGIN` to the **web** origin from Aspire and running `node scripts/descope-callback.mjs`.

## Choose a cookbook

Choose **Sign in with email** and use `sam@example.test` with the [test code helper](#test-without-an-inbox). On first verified sign-in, this reserved preview address claims the sample organizer and gets a second membership. Later sign-ins must match the original Descope issuer and subject.

- Choose **The Orchard Table** to organize recipes, review submissions and manage invitations.
- Choose **The Garden Table** to contribute to a separate, initially empty cookbook.

Select your initials in the top right. Under **Switch cookbook**, the account drawer shows your current cookbook and your role in each book. Choose another cookbook to open it, or tap outside the drawer to stay on the current page. If you have unsaved recipe changes, you’ll be asked before discarding them.

A single active membership opens directly and has no switcher. The selected cookbook is shared across tabs in this browser. Reload a stale tab before editing. Another browser can have a different cookbook open.

## Try a round trip

1. Choose **The Orchard Table** → **Members**. Enter a sample name such as June, then **Create invitation**. Open the private link in another browser profile and select **Accept invitation**. The built-in sample contributor already has a linked identity, so create a fresh guest.
2. Save a sample draft. Choose the account initials → **Link email**. Enter a test address and the code in Descope. Back in the cookbook, check the address and profile, then choose **Confirm email** within five minutes. **Cancel** leaves the guest unlinked.
3. In a fresh signed-out browser profile, open the same **web** URL and use **Sign in with email** with the same address. Check **My recipes** for the draft. A new Descope user alone gets no cookbook access.
4. As the organizer, choose **Remove access** for June. Refresh both guest windows and try signing in again. Neither should show family content. The organizer keeps the submitted material.

## Test without an inbox

The local Descope project is `CastIronCursive-NonProd`. Under **Project Settings → Test Users**, the login ID pattern is `^(june|nell|sam)@example\.test$`. Leave **Static OTP Code** off. These three addresses are reserved for synthetic tests. Descope applies the pattern to new users. It does not convert existing accounts. See [Descope test users](https://docs.descope.com/test-users) for limits and behavior.

1. Open **web** from the running Aspire stack. Choose **Sign in with email** for Sam. For a new guest, first accept an invitation in a separate browser profile and choose **Link email**.
2. Use `sam@example.test` for the sample organizer and `june@example.test` for the guest. Leave `nell@example.test` unlinked to check denied access.
3. When Descope asks for the code, run `node scripts/descope-code.mjs sam` from the repo root in a private terminal. Use `june` or `nell` for the other addresses. Enter the fresh code on the hosted page. First-time users may also see a name form. Complete **Confirm email** if linking.
4. Use a new code for each attempt. Avoid pasting codes or invitations into chat, logs or issues. A verified Descope identity still needs a link to a cookbook profile.

The Node helper calls the [Generate OTP API](https://docs.descope.com/api/management/users/test-users/generate-otp) directly using the non-production project ID and management key. Descope generates a fresh verification code for the test address and returns it to the terminal. There is no inbox access or Codex dependency.

## Limits and troubleshooting

- If **Sign in with email** is missing, open the **web** root in a signed-out browser without an invitation. Check that `Authentication:Descope:Enabled` is true, restart Aspire after configuration changes and confirm you opened the current stack.
- If sign-in works but the sample cookbooks are missing, check `Authentication:Descope:PublicOrigin` and `Family:OwnerEmail`. Either setting switches Aspire to [family mode](access.md#start-the-first-family). Leave both unset and restart Aspire to return to preview.
- A redirect error usually means the registered URL differs from the current **web** URL. For a sign-in failure, check the flow first, then the `email` scope and verified email claim, then whether this identity has actually been linked. Avoid sharing tokens or full callback URLs.
- The app stores the issuer and subject on each membership. In preview, only the one-time Sam setup grants access by verified email. The email is temporarily held in a protected confirmation cookie. App sign-out ends the local session. It does not delete the Descope account. Resetting the disposable database loses links and drafts, even if the Descope user still exists.
- Email verification proves inbox control. Someone who redeems a forwarded invitation could link their own address. Before using real family data, decide how the organizer verifies recipients, how recovery works and how to protect privileged accounts.
- To remove the four local settings, run `./scripts/Set-DescopePreview.ps1 -Disable` and restart Aspire. Remove unused callback URLs and test users from Descope when finished.
- Use a fresh disposable test database when upgrading an old preview or rolling back the CookbookMemberships migration. The earlier schema cannot represent a Descope organizer or two memberships for one identity.

For an offline provider check after [browser test setup](development.md#verify-a-change), run `dotnet test CastIronAndCursive.slnx -e CAST_IRON_AND_CURSIVE_BROWSER=1 --filter FullyQualifiedName~PreviewEmail`. These tests use a local OIDC provider and never send email.
