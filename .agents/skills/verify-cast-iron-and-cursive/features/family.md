# From invitation to an approved recipe

## Sub-features

- Bootstrap the first owner, invite contributors and link a Google account for a return visit.
- Save and resume a recipe, credit a different cook and submit for review.
- Approve, return or archive a submission. Retain the last published recipe through revisions.

## How to get to it (user POV)

Sign in as the owner. In **Members**, create an invitation. Open it in a separate signed-out browser and choose **Accept invitation**. Select **Add recipe** and save a draft. Return through **My recipes** to submit it. As the owner open **Review**, make a correction and approve. Reload **Cookbook** as another relative and open the recipe. Repeat with an edited amount.

## Driving it with Playwright

Run `dotnet test CastIronAndCursive.slnx -e CAST_IRON_AND_CURSIVE_BROWSER=1` from the root. The fixture launches the app with a loopback Google substitute. Each phone emulation has a separate owner, contributor and reader browser session. The contributor reopens a saved draft. The reader must see no pending recipe, then ½ tsp salt, still ½ tsp while a revision awaits approval, and finally ¼ tsp. Check wrapping of the long biscuit title and all fractions. The newly approved dish photo and cook credit should appear together in the featured recipe. Earlier approved dishes may already be in the cookbook. Inspect the sign-in, invitation, members, entry, review, cookbook, approved and revised PNGs and accessibility snapshots in `artifacts/family/`.

Direct API tests compare `/openapi/v1.json` with the published contract. Aspire builds and runs the EF migration bundle before the API starts. Database tests apply the deployment script twice. On a separate empty database, they run two copies of the bundle concurrently, repeat the update with `--connection` pointing to a different port from the configured preview, then roll back to zero and migrate forward again. Verify that no sample family or recipes appear on the overridden connection. The production profile test targets migration zero to verify that the API starts with pending migrations. The suite also exercises simultaneous decisions and invitation acceptance, expired and revoked invitations, Google linking, account isolation, return, resubmission and archive. For content changes apply [verify-recipe-fidelity](../../verify-recipe-fidelity/SKILL.md).

## Gotchas

The browser tests run through the .NET fixture and require both browser engines. A standalone cover has no family session. A mobile browser emulation does not verify real device behavior. Test credentials cannot establish live Google consent or callback configuration. Keep screenshots away from open invitation links.
