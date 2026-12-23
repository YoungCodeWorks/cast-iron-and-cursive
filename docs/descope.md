# Try Descope email sign-in locally

This experiment lets an invited contributor return to their own drafts on another device using an email code. The organizer still uses the sample account. The experiment only runs in the local Aspire preview. It leaves hosted Google sign-in unchanged.

## Set up a test project

Use one Descope project for local and non-production sign-in. Identify it by its project ID in the issuer URL, even if the company and project share a display name. Reserve a separate project for production with its own users, issuer, credentials and approved callbacks. Keep localhost callbacks in the non-production project only.

1. In the [Descope console](https://app.descope.com/), use a separate development project. Open **Applications** and select the default [OIDC application](https://docs.descope.com/identity-federation/applications/oidc-apps). Set **Client Authentication** to **Confidential**. Use Descope's standard issuer domain.
2. Check the **Flow Hosting URL**. In **Flows**, edit the flow it names (usually `sign-up-or-in`). Choose [Sign Up or In / OTP](https://docs.descope.com/auth-methods/otp) with email delivery and a code verification step. Save and test the flow with a test inbox. For an email-only test, remove other sign-in choices from that flow. You don't need Google credentials.
3. Allow `openid` and `email`. Check the [attribute scopes](https://docs.descope.com/resources/attribute-scopes) if you customized them. The app needs a signed ID token for this client containing `sub`, `email` and `email_verified=true`. Copy the **Issuer URL** (usually `https://api.descope.com/<project-id>`), **Client ID** and **Client Secret** from the OIDC application. Use the issuer without the discovery suffix. Keep keys, codes, callback queries and invitations private.

## Start the cookbook

Follow the [development prerequisites](development.md#start-with-aspire). Run Docker with Linux containers. Leave `Authentication:Google:ClientId`, `Authentication:Google:ClientSecret` and `Family:OwnerEmail` unset for this preview. Any one of them switches off sample mode. If you have saved Google settings, keep a secure copy before changing them.

From the repo root in PowerShell, run the following. You only need the first two commands on a fresh checkout.

```powershell
dotnet tool restore
npm ci --prefix src/client
./scripts/Set-DescopePreview.ps1
dotnet run --project src/CastIronAndCursive.AppHost
```

If the issuer and client ID are already in local user secrets, use `./scripts/Set-DescopePreview.ps1 -UseSavedProject` instead of the setup command above. Verify the displayed issuer belongs to the development project before entering the confidential application's client secret.

The script normally prompts for the three application values and masks the secret. It sets `Authentication:Descope:Enabled`, `Issuer`, `ClientId` and `ClientSecret` under the same prefix in .NET user secrets. These are unencrypted files outside the repo, shared by local checkouts with this user secrets ID. Only use development credentials. The API handles the code exchange with PKCE. The frontend has no provider secret.

1. Open **web** from the Aspire dashboard. On the signed-out page, expand **Descope setup**. Copy **Approved redirect URL**.
2. In the same Descope application, paste that exact URL into **Approved Redirect URLs** and save before starting authentication. It looks like `http://localhost:<web-port>/auth/descope/callback`. Use the web port, keep the same hostname and avoid wildcards. Update the entry whenever Aspire assigns a new port.

## Try a round trip

1. Choose **Enter as organizer** → **Members**. Enter a sample name such as June, then **Create invitation**. Open the private link in another browser profile and select **Accept invitation**. The built-in sample contributor already has a linked identity, so create a fresh guest.
2. Save a sample draft. Choose the account initials → **Link email**. Enter a test address and the code in Descope. Back in the cookbook, check the address and profile, then choose **Confirm email** within five minutes. **Cancel** leaves the guest unlinked.
3. In a fresh signed-out browser profile, open the same **web** URL and use **Sign in with email** with the same address. Check **My recipes** for the draft. A new Descope user alone gets no cookbook access.
4. As the organizer, choose **Remove access** for June. Refresh both guest windows and try signing in again. Neither should show family content. The organizer keeps the submitted material.

## Test without an inbox

The local Descope project is `CastIronCursive-NonProd`. Under **Project Settings → Test Users**, the login ID pattern is `^(june|nell|sam)@example\.test$`. Leave **Static OTP Code** off. These three addresses are reserved for synthetic tests. Descope applies the pattern to new users. It does not convert existing accounts. See [Descope test users](https://docs.descope.com/test-users) for limits and behavior.

1. Open **web** from the running Aspire stack. On a new database, accept an invitation first and choose **Link email**. If you have already linked the test address in this database, choose **Sign in with email**.
2. Enter `june@example.test`, `nell@example.test` or `sam@example.test` and choose **Continue**. The sample organizer and contributor buttons are independent of these test identities.
3. When Descope asks for the code, run `node scripts/descope-code.mjs june` from the repo root in a private terminal. Use `nell` or `sam` for the other addresses. Enter the fresh code on the hosted page. First-time users may also see a name form. Complete **Confirm email** if linking.
4. Use a new code for each attempt. Avoid pasting codes or invitations into chat, logs or issues. A verified Descope identity still needs a link to a cookbook profile.

The helper uses your signed-in Codex CLI and the [Descope MCP server](https://docs.descope.com/mcp/mcp-server). It checks the project name and test pattern before calling `GenerateOTPForTestUser`. It depends on the experimental Codex app-server interface. It opens no model turn and needs no management key. If it cannot connect, check `codex mcp list` and run `codex mcp login descope` if OAuth needs renewing.

## Limits and troubleshooting

- Missing **Descope setup** usually means the API needs a restart, a Google or owner setting is present, or you opened a different Aspire stack. Check for **Enter as organizer**.
- A redirect error usually means the registered URL differs from the current **web** URL. For a sign-in failure, check the flow first, then the `email` scope and verified email claim, then whether this identity has actually been linked. Avoid sharing tokens or full callback URLs.
- The app stores the issuer and subject on the guest. It never matches family members by email. The email is temporarily held in a protected confirmation cookie. App sign-out ends the local session. It does not delete the Descope account. Resetting the disposable database loses links and drafts, even if the Descope user still exists.
- Email verification proves inbox control. Someone who redeems a forwarded invitation could link their own address. Before using real family data, decide how the organizer verifies recipients, how recovery works and how to protect privileged accounts.
- To remove the four local settings, run `./scripts/Set-DescopePreview.ps1 -Disable` and restart Aspire. Remove unused callback URLs and test users from Descope when finished.

For an offline provider check after [browser test setup](development.md#verify-a-change), run `dotnet test CastIronAndCursive.slnx -e CAST_IRON_AND_CURSIVE_BROWSER=1 --filter FullyQualifiedName~PreviewEmail`. These tests use a local OIDC provider and never send email.
