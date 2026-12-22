# Family access

## Try the local sample

[Run Aspire](development.md#start-with-aspire) in Development with no Google client ID, Google client secret or owner email. On localhost, the cover offers Sam (organizer) and Lou (contributor). Choose **Sign out** to switch. All activity stays in the disposable `cookbook_preview` database, including invitations and review decisions. Use sample content only.

The preview requires the separate local database connection supplied by Aspire. The server checks the request host and peer for loopback, uses a separate preview cookie and enables only the two sample profiles for quick entry. Keep development endpoints local. Configuring any of the three settings above disables preview on restart. Production never maps the preview sign-in route.

## Start the first family

Use an empty PostgreSQL database and configure the **api** and **migrations** resources before starting it. For a local Aspire launch, open the web address in the dashboard and copy its origin, including the port. In Google's web OAuth client settings register that exact origin followed by `/signin-google` as a redirect URI. If the Aspire port changes, update the registration. Local development can use HTTP on localhost. In production, terminate HTTPS at a trusted boundary. Set `Authentication__Google__PublicOrigin` on the API to the public HTTPS frontend origin. Register that origin plus `/signin-google` with Google. This keeps the callback on the browser origin even when the frontend forwards to the API over private HTTP.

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
3. The recipient can contribute immediately. The device cookie has a sliding 30-day lifetime. Connect Google during this session before signing out to enable future sign-ins.
4. If an unlinked contributor loses access, issue a replacement link for the same profile. Replacement invalidates earlier links and sessions for that profile. Revoking a pending link only cancels that link. Linked profiles return through Google.

Links expire after seven days and are single-use. The database stores a digest of each pending invitation. Invitations always create contributors. Owners and organizers must have a linked Google identity. A Google account can be linked to one profile in this release. No public registration or self-service role changes are available.

## Exercise access locally

Run the integration suite from the [verification instructions](development.md#verify-a-change). Tests use a synthetic owner and an isolated database. Only in Development can the test harness point `Authentication__Google__TestOrigin` at an HTTP loopback provider implementing `/authorize`, `/token` and `/userinfo`. Use synthetic OAuth credentials and an isolated database for this mode. Leave the override unset for real sign-ins.

To verify membership manually, use two separate browser profiles. Redeem once, confirm another attempt fails in a signed-out profile, link Google, sign out and sign back in. The same member should return. A different, uninvited Google user should see no family data.
