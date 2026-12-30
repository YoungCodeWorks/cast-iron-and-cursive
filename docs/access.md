# Family access

## Try the local sample

[Run Aspire](development.md#start-with-aspire) in Development with no Descope public origin or owner email. Use the [Descope walkthrough](descope.md) to sign in as Sam and switch between cookbooks. Each cookbook grants its own permissions. All activity stays in the disposable `cookbook_preview` database, including invitations and review decisions. Use sample content only.

The preview requires the separate local database connection supplied by Aspire. The server checks the request host and peer for loopback. It uses a separate preview cookie. Keep development endpoints local. Configuring either setting above disables preview on restart. Production never maps the preview sign-in route.

The cover has no role shortcuts. The provider-free Development test fixture can still start sample sessions through the API. Enabling Descope disables those routes and rejects old sample sessions.

## Configure Descope for the hosted beta

Use a separate production project and its [confidential OIDC application](https://docs.descope.com/identity-federation/applications/oidc-apps). Configure a hosted email code flow with the `openid` and `email` scopes. The signed ID token must include the subject, email and a true `email_verified` claim. Restrict approved domains to the app and register only `https://app.castironandcursive.com/auth/descope/callback` as the redirect. Disable unused sign-in methods, test users and static codes. Keep localhost registrations, test code helpers and management credentials out of production. Check [Descope's deployment guidance](https://docs.descope.com/how-to-deploy-to-production) before release.

Follow the [deployment guide](deployment.md#launch-the-invite-only-beta) for the HTTPS frontend and private API. Configure the [session key certificate](deployment.md#protect-session-keys) and these values on the API only. Use the standard project issuer without the discovery suffix. The API uses the public origin for the challenge and code exchange even when the proxy connects over HTTP. A hosted, database-backed API rejects disabled or incomplete authentication configuration. The standalone cover needs no sign-in settings.

| Environment variable | Value |
| --- | --- |
| `Authentication__Descope__Enabled` | `true` |
| `Authentication__Descope__Issuer` | `https://api.descope.com/<production-project-id>` |
| `Authentication__Descope__ClientId` | Production application client ID |
| `Authentication__Descope__ClientSecret` | Store the confidential client secret as a [sealed Railway variable](deployment.md#supply-application-secrets) |
| `Authentication__Descope__PublicOrigin` | `https://app.castironandcursive.com` |
| `Family__OwnerEmail` | Verified address of the first owner |
| `Family__OwnerName` | Optional display name for the first owner’s recipe credits, up to 100 characters. Defaults to “Owner”. |
| `Family__Name` | Optional collection name, defaulting to “Our Family” |

## Start the first family

Use a fresh database and apply the migration bundle first. The DescopeOnly migration drops the former Google subject column. It cannot convert prior accounts or restore those identifiers on rollback. An owner or organizer without a Descope identity prevents the migration. Start a fresh disposable preview for old sample data. Keep any existing family database with legacy identities offline and backed up until a separate migration is arranged.

From the app host, choose **Sign in with email** and verify the configured owner address while signed out. Only that verified address can create the first family, and only while the database contains no families. Check **Members**, sign out, and verify the owner can return. Subsequent access requires the same Descope issuer and subject. Changing the configured address or verifying the same inbox with a different identity cannot transfer ownership.

For a synthetic family in local Aspire, use the non-production settings from the [walkthrough](descope.md), leave `Authentication:Descope:PublicOrigin` unset and set `Family:OwnerEmail` privately in the shared API and migration user secrets. Restart Aspire and manually register the exact web origin plus `/auth/descope/callback` on that non-production application. Automatic callback registration is for sample mode only. Remove the local owner setting to return to sample mode.

## Invite a contributor

1. An owner or organizer enters the relative's display name. Share the resulting link directly with that person. Anyone holding it before redemption can join as that contributor.
2. The recipient opens the link while signed out and accepts it. Opening a preview alone does not redeem the link. The invitation secret belongs in the URL fragment and the acceptance request body. Exclude both, along with cookies and OIDC callback parameters, from logs.
3. The recipient can contribute immediately without linking an email. The device cookie has a sliding 30-day lifetime. To return on another device, open the account menu, choose **Link email**, verify the address and select **Confirm email** within five minutes. Cancelling keeps the guest profile unchanged.
4. If an unlinked contributor loses access, issue a replacement link for the same profile. Replacement invalidates earlier links and sessions for that profile. Revoking a pending link only cancels that link. Linked profiles return through **Sign in with email**.

Links expire after seven days and are single-use. The database stores a digest of each pending invitation. Invitations always create contributors. Owners and organizers must have a linked Descope identity. Each identity can link to one profile per family. Select the intended cookbook when there are several. Signing in alone grants no family membership.

## Remove or restore a contributor

Open **Members** as the owner or an organizer. Check the name and status carefully, especially if two relatives share a name. **Revoke link** only cancels a pending invitation. If someone may have used a forwarded link, choose **Remove access** and confirm. This cancels outstanding invitations, disconnects the linked identity for this family and ends access on the next request from every device. It cannot erase material already viewed or copied. Drafts, credits, approved recipes and photos stay in the family. Handle takedown and erasure requests separately.

For a mistake, contact the intended contributor through a known private channel. Confirm who they are and that the profile and existing drafts really belong to them. If unsure, leave access removed. Otherwise select **Invite back**, confirm the verification and share the new single-use link directly. Only acceptance starts a new session. The contributor can then link an email again. For a guest who simply changed phones, **Replace link** gives them another way in without linking an email.

## Recover device access

For a lost guest device, verify the contributor privately and choose **Replace link** on the existing profile. This ends the old device’s access and preserves drafts. A linked contributor can sign in again with email. If the lost device might still be signed in, use **Remove access** in each affected family and verify the person before inviting them back. Signing out on another device or disabling a Descope account alone leaves existing cookbook sessions in place.

If session keys or a private certificate are lost, block traffic. A database restore can recover the [key ring](deployment.md#protect-session-keys) only while the required certificates remain installed in Railway. There is no separate certificate backup. If recovery is impossible or compromise is suspected, stop every replica, preserve evidence privately and have the operator establish a fresh key ring and certificate in isolation. Exclude compromised keys from future restores. [Revocations can take time to reach running replicas](https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-management), so restart all instances before testing. Verify old cookies fail, require fresh email sign-in and replace guest links after identity checks. There is no self-service key reset or owner recovery.

### Before reopening a restored database

A backup can restore earlier permissions, valid cookies and unused invitations. Keep traffic blocked and the restored API isolated. Apply migrations and verify the owner and organizer accounts against current private records before allowing any sign-in. Reconcile removals, changed identity links and replaced or revoked invitations since the backup. Cancel superseded pending invitations and replace guest links to invalidate restored guest sessions. Key rotation alone cannot block old identity links or invitations.

Use the verified owner's session to replay removals against the restored directory, using member IDs from a private record kept separately from the backup. If records are incomplete, remove access for every contributor and re-invite only after verification. Check every affected profile is removed, confirm stale links, sessions and Descope sign-ins fail with synthetic accounts and verify unrelated work is intact. Keep the site closed if you cannot reconcile privileged accounts. Never roll back to an API or schema that ignores removals.

## Verify access

Run the [integration suite](development.md#verify-a-change) with its isolated database and loopback OIDC provider. Only Development accepts an HTTP loopback issuer. Use two browser profiles to check single-use redemption, explicit linking, sign-out and return. Verify another uninvited identity sees no family data. Test actual email delivery and real phones separately.

Before inviting real families, [rehearse recovery](development.md#rehearse-session-recovery), verify owner recovery and provider revocation, and complete the [beta security review](https://github.com/YoungCodeWorks/cast-iron-and-cursive/issues/34).
