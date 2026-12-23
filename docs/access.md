# Family access

## Try the local sample

[Run Aspire](development.md#start-with-aspire) in Development with no Google client ID, Google client secret or owner email. On localhost, the cover offers Sam (organizer) and Lou (contributor). Choose **Sign out** to switch. All activity stays in the disposable `cookbook_preview` database, including invitations and review decisions. Use sample content only.

The preview requires the separate local database connection supplied by Aspire. The server checks the request host and peer for loopback, uses a separate preview cookie and enables only the two sample profiles for quick entry. Keep development endpoints local. Configuring any of the three settings above disables preview on restart. Production never maps the preview sign-in route.

To try email codes on a new preview invitation, follow the [Descope walkthrough](descope.md). This experiment is disabled outside local preview.

## Test Google sign-in locally

For an automated check, follow the [development setup](development.md#verify-a-change) and run `dotnet test CastIronAndCursive.slnx -e CAST_IRON_AND_CURSIVE_BROWSER=1`. The test provider runs on loopback and needs no Google account or secrets. **Enter as organizer** on the local sample skips Google entirely.

For an actual Google consent screen, use a separate development project in [Google Auth Platform](https://console.cloud.google.com/auth/overview).

1. Configure Branding with an app name, support email and developer contact. Choose **External** for personal Google accounts and keep the development project in **Testing**. Limit data access to basic identity, email and profile. [Google exempts these scopes from the test user list requirement](https://support.google.com/cloud/answer/15549945?hl=en). The cookbook still checks membership.
2. Under **Clients**, create a **Web application** OAuth client. Save its client ID and secret privately. In the API project's .NET user secrets set `Authentication:Google:ClientId`, `Authentication:Google:ClientSecret` and `Family:OwnerEmail` to your development credentials and the exact owner email. Leave `Authentication:Google:TestOrigin`, `Authentication:Google:PublicOrigin` and the frontend's `CookbookHost` unset locally.
3. Start or restart Aspire from the repo root. Copy **web**'s localhost origin including its port. In the development client, add that origin followed by `/signin-google` to **Authorized redirect URIs** and save. Keep Aspire running. Update the registration whenever the port changes. A [server-side OAuth client](https://developers.google.com/identity/protocols/oauth2/web-server) uses the redirect URI, so leave JavaScript origins empty.
4. Open **web**, select **Sign in with Google** and sign in as the owner. Check that **Members** opens. Sign out and return with the same account. In another browser profile check that an uninvited account receives no family access. If Google reports `redirect_uri_mismatch`, compare scheme, host, port, path and trailing slash. Never share the callback query or dashboard login URL.

## Configure Google for the hosted beta

Use a [separate production project](https://developers.google.com/identity/protocols/oauth2/production-readiness/policy-compliance) with an External audience and a web client. Register only `https://app.castironandcursive.com/signin-google`. Keep localhost out of this client. Set `CookbookHost` and `Authentication__Google__PublicOrigin` as shown in the [deployment guide](deployment.md#launch-the-invite-only-beta). Put the production client credentials and owner settings below on the private API. Never put the secret in Vite, the frontend or source control.

Add `castironandcursive.com` under authorized domains, verify ownership in Search Console and provide a public homepage, support address, privacy policy and applicable terms. Review [Google's branding requirements](https://developers.google.com/identity/protocols/oauth2/production-readiness/brand-verification) and Verification Center. Publish the production OAuth app under **Audience** when ready and complete any required verification. Check that the consent screen requests only basic identity details. Test the owner, a linked invitee and an uninvited account from the app hostname before sending real invitations.

## Start the first family

Use an empty PostgreSQL database and run migrations before starting the API. In production, terminate HTTPS at a trusted boundary. The public origin keeps the Google callback on the browser origin even when the frontend forwards to the API over private HTTP.

Set these values privately on the API. The frontend uses `ApiOrigin` and, for the [two-domain beta](deployment.md#launch-the-invite-only-beta), `CookbookHost`. Keep credentials out of source control and screenshots.

For Aspire development use the API project's .NET user secrets, shared by the migration job and API. Run `dotnet user-secrets set "Family:Name" "The Orchard Table" --project src/CastIronAndCursive.Web` from the repository root as an example. Set the other keys the same way, replacing double underscores with colons, or use a secrets editor to avoid putting credentials in shell history. Restart Aspire after changes so both resources select the same database.

| Environment variable | Value |
| --- | --- |
| `Authentication__Google__ClientId` | Google web client ID |
| `Authentication__Google__ClientSecret` | Secret for that client |
| `Family__OwnerEmail` | Exact verified Google email of the first owner |
| `Family__Name` | Optional book collection name, defaulting to “Our Family” |

Sign in from the home page with the configured owner account. Only that verified address can create the first family, and only while the database contains no families. After setup, authentication uses the Google subject linked to the profile. Changing the configured owner address does not transfer ownership. Preserve the database and ASP.NET Core Data Protection keys across production restarts to retain family records and device sessions.

Without Google credentials the application disables Google access. The standalone cover without a configured database cannot create accounts.

## Invite a contributor

1. An owner or organizer enters the relative's display name. Share the resulting link directly with that person. Anyone holding it before redemption can join as that contributor.
2. The recipient opens the link while signed out and accepts it. Opening a preview alone does not redeem the link. The invitation secret belongs in the URL fragment and the acceptance request body. Exclude both, along with cookies and OAuth callback parameters, from logs.
3. The recipient can contribute immediately without Google. The device cookie has a sliding 30-day lifetime. They can optionally link Google before signing out to return on their own.
4. If an unlinked contributor loses access, issue a replacement link for the same profile. Replacement invalidates earlier links and sessions for that profile. Revoking a pending link only cancels that link. Linked profiles return through Google.

Links expire after seven days and are single-use. The database stores a digest of each pending invitation. Invitations always create contributors. Owners and organizers must have a linked Google identity. A Google account can be linked to one profile in this release. No public registration or self-service role changes are available.

## Remove or restore a contributor

Open **Members** as the owner or an organizer. Check the name and status carefully, especially if two relatives share a name. **Revoke link** only cancels a pending invitation. If someone may have used a forwarded link, choose **Remove access** and confirm. This cancels outstanding invitations, disconnects Google and ends access on the next request from every device. It cannot erase material already viewed or copied. Drafts, credits, approved recipes and photos stay in the family. Handle takedown and erasure requests separately.

For a mistake, contact the intended contributor through a known private channel. Confirm who they are and that the profile and existing drafts really belong to them. If unsure, leave access removed. Otherwise select **Invite back**, confirm the verification and share the new single-use link directly. Only acceptance starts a new session. The contributor can then link Google again. For a guest who simply changed phones, **Replace link** gives them another way in without Google.

### Before reopening a restored database

A backup from before removal contains old permissions. Keep traffic blocked and the restored API isolated. Apply migrations and verify the owner and organizer accounts against current private records before allowing any sign-in. Discard compromised session keys. Key rotation alone cannot block old Google associations or invitations.

Use the verified owner's session to replay removals against the restored directory, using member IDs from a private record kept separately from the backup. If records are incomplete, remove access for every contributor and re-invite only after verification. Check every affected profile is removed, confirm stale links, sessions and Google sign-ins fail with synthetic accounts and verify unrelated work is intact. Keep the site closed if you cannot reconcile privileged accounts. Never roll back to an API or schema that ignores removals.

## Exercise access locally

Run the integration suite from the [verification instructions](development.md#verify-a-change). Tests use a synthetic owner and an isolated database. Only in Development can the test harness point `Authentication__Google__TestOrigin` at an HTTP loopback provider implementing `/authorize`, `/token` and `/userinfo`. Use synthetic OAuth credentials and an isolated database for this mode. Leave the override unset for real sign-ins.

To verify membership manually, use two separate browser profiles. Redeem once, confirm another attempt fails in a signed-out profile, link Google, sign out and sign back in. The same member should return. A different, uninvited Google user should see no family data.
