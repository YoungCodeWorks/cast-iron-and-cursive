# From invitation to an approved recipe

## Sub-features

- Sign in with the configured owner email and invite contributors. Confirm an unverified email and a second identity with the same email cannot take ownership. Check that the invitation and guest account explain how to participate without linking an email and how to return after signing out.
- Save and resume a recipe, credit a different cook and submit for review.
- Approve, return or archive a submission. Retain the last published recipe through revisions.

## How to get to it (user POV)

Sign in as the owner. In **Members**, create an invitation. Open it in a separate signed-out browser and choose **Accept invitation**. Select **Add recipe** and save a draft. Return through **My recipes** to submit it. As the owner open **Review**, make a correction and approve. Reload **Cookbook** as another relative and open the recipe. Repeat with an edited amount.

## Driving it with Playwright

Run `dotnet test CastIronAndCursive.slnx -e CAST_IRON_AND_CURSIVE_BROWSER=1` from the root. The fixture launches the app with a loopback OIDC substitute for Descope. Each phone emulation has a separate owner, contributor and reader browser session. The contributor links an email, confirms it and reopens a saved draft in a new session. Inspect the verified address and profile in link-email.png. Check that the regular family view has no preview label. The reader must see no pending recipe, then ½ tsp salt, still ½ tsp while a revision awaits approval, and finally ¼ tsp. Check wrapping of the long biscuit title and all fractions. The newly approved dish photo and cook credit should appear together in the featured recipe. Earlier approved dishes may already be in the cookbook. Inspect the sign-in, invitation, members, entry, review, cookbook, approved and revised PNGs and accessibility snapshots in `artifacts/family/`.

Direct API tests compare `/openapi/v1.json` with the published contract. Aspire builds and runs the EF migration bundle before the API starts. Database tests apply the deployment script twice. On a separate empty database, they run two copies of the bundle concurrently, repeat the update with `--connection` pointing to a different port from the configured preview, then roll back to zero and migrate forward again. Verify that no sample family or recipes appear on the overridden connection. The production profile test targets migration zero to verify that the API starts with pending migrations. Verify the configured owner display name appears as the submitter when the recipe credits another cook. The suite also exercises simultaneous decisions and invitation acceptance, expired and revoked invitations, explicit email confirmation, account isolation, return, resubmission and archive. For content changes apply [verify-recipe-fidelity](../../verify-recipe-fidelity/SKILL.md).

## Remove and restore access

From **Members**, invite a synthetic contributor and confirm their row changes from pending to active after acceptance and a directory refresh. Start an unsaved draft on the contributor's device. Open the account menu and check that it asks them to save before linking an email. On the organizer's phone open **Remove access**, cancel with Escape, then reopen and confirm. Check the name and consequences fit at 320 CSS pixels. The removed row offers **Invite back** and no replacement link. Saving the old draft should return the contributor to the signed-out cover without a navigation prompt.

Check that **Create new link** stays disabled until the organizer confirms private identity verification. Redeem the new link. Inspect the remove and restore PNGs in the contributor access runs in `artifacts/family/`. Keep invitations out of screenshots. The fixture tears down all synthetic profiles.

The direct API checks cover two devices with a copied guest cookie and two independent Descope sign-ins, access to both photo sizes, a callback in flight, other relatives, retained drafts and published credits. They simulate restoring pre-removal member rows and reapplying the private removal record before allowing access. A full hosted backup restore still requires the operator rehearsal in [family access](../../../../docs/access.md#before-reopening-a-restored-database).

## Session continuity

Run `dotnet test CastIronAndCursive.slnx --filter FullyQualifiedName~KeyRotationPreservesDraftAccess`. The Aspire fixture supplies disposable certificates in A and B. A second instance reads the old key and writes a new one under B. After the API restarts, the original guest and email-linked contributor should each see their own draft. After guest link replacement and contributor removal, both old sessions must stay blocked through the switch back to A and a second restart. The replacement session should reopen the original guest draft. A fresh instance with just the selected certificate must read the new cookie in each direction. The fixture disposes of the test resources. Keep the certificates, cookies and key XML private. See [session recovery](../../../../docs/development.md#rehearse-session-recovery) for the isolated restore rehearsal.

Run `pwsh -NoProfile -File scripts/Test-SessionCertificates.ps1` for offline sealing, rollback and rotation checks. Use [initialization on the existing private API](../../../../docs/deployment.md#initialize-the-private-api) to rehearse sealing and repeat initialization before its first deployment.

## Gotchas

The browser tests run through the .NET fixture and require both browser engines. A standalone cover has no family session. A mobile browser emulation does not verify real device behavior. Test credentials cannot establish live Descope email delivery or callback configuration. Keep screenshots away from open invitation links.
