# Local preview

## Sub-features

- Open the sample cookbook as an organizer or contributor in local Aspire development.
- Check that the preview cannot write to the regular family database.

## How to get to it (user POV)

With no Google or owner credentials, launch Aspire and open **web** on localhost. Choose **Enter as organizer**. Check the local preview label and three published recipes. Select **Breads**, search for cornmeal and open Skillet Cornbread. Return to the list and check that the recipe regains focus and both filters persist. Search for Nell in Breads and expect no results. The featured recipe and the position of the search box should stay steady. Choose **Show all recipes**, search for Nell again and expect Summer Peach Cobbler. Clear the search. Select **All**, then **View recipe** on Summer Peach Cobbler. Check that Nell and Sam have separate credits. In **Review**, check that Honey Peach Lemonade has “1 1/2 cups” of water. Select the account initials, sign out, then **Enter as contributor**. Open **My recipes** and find the same pending drink. **Review** and **Members** should be absent.

## Driving it with Playwright

Run the browser-enabled .NET suite. It launches `tests/browser/preview.spec.mjs` against the development fixture. Inspect `artifacts/preview/` on all three layouts. Check that reload retains the selected profile and sign-out restores both choices. Verify the landing page and navigation fit a phone viewport. Compare cookbook.png, cobbler.png and my-recipes.png across layouts. Check the header at 320 CSS pixels and 200% zoom. The final browser step substitutes an empty recipe list to verify the empty state without modifying the preview database. The standard .NET suite tests both roles, isolation, logout, production and Google configuration through HTTP. The standalone Playwright checks reject preview login.

## Preview email sign-in

Use the [Descope walkthrough](../../../../docs/descope.md) for a real inbox. Check that **descope-callback** finishes and registers the exact web port. Check the signed-out page for **Sign in with email** and no provider setup controls. Enter as organizer, invite a new guest and accept in another browser profile. Save a draft. Open the guest's account, choose **Link email**, verify the address and try cancelling. Repeat and confirm. Use **Sign in with email** in a fresh browser, open **My recipes** and check the draft. Remove access from **Members** and check both devices after reload.

The browser-enabled suite runs `tests/browser/email.spec.mjs` with a local OIDC provider. Inspect `artifacts/email/` for the narrow WebKit confirmation and desktop cover. The HTTP test also checks unlinked identities, duplicate links, unverified addresses, wrong audience and stale callbacks. Real inbox delivery needs a configured development project.

For a live provider check, use the [no-inbox walkthrough](../../../../docs/descope.md#test-without-an-inbox). Verify a linked identity can return in another browser and an unlinked identity is denied. Keep test codes out of screenshots and logs.

## Gotchas

Start with a fresh, disposable preview database for the initial queue. A decision changes the queue for everyone using this preview. Sign out when done. Removing the Aspire PostgreSQL container resets both databases, so only do that on a disposable test stack. Keep invitation links out of screenshots.
