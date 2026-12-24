# Local preview

## Sub-features

- Open the sample cookbook as an organizer or contributor in local Aspire development.
- Check that the preview cannot write to the regular family database.

## How to get to it (user POV)

With no public origin or owner email, launch Aspire and open **web** on localhost. Follow the [Descope walkthrough](../../../../docs/descope.md). Sign in with email as Sam and choose **The Orchard Table**. Check the local preview label and three published recipes. Select **Breads**, search for cornmeal and open Skillet Cornbread. Return to the list and check that the recipe regains focus and both filters persist. Search for Nell in Breads and expect no results. The featured recipe and the position of the search box should stay steady. Choose **Show all recipes**, search for Nell again and expect Summer Peach Cobbler. Clear the search. Select **All**, then **View recipe** on Summer Peach Cobbler. Check that Nell and Sam have separate credits. In **Review**, check that Honey Peach Lemonade has “1 1/2 cups” of water. Select your initials in the top right, then choose **The Garden Table** under **Switch cookbook**. Expect an empty cookbook. Open **My recipes** and verify Orchard submissions are absent. **Review** and **Members** should be absent.

## Driving it with Playwright

Run the browser-enabled .NET suite. It launches `tests/browser/preview.spec.mjs` against the development fixture. Inspect `artifacts/preview/` on all three layouts. The fixture uses the local API to start each profile. Check that reload retains the selected profile and sign-out restores the cover without role buttons. Verify the landing page and navigation fit a phone viewport. Compare cookbook.png, cobbler.png and my-recipes.png across layouts. Check the header at 320 CSS pixels and 200% zoom. The final browser step substitutes an empty recipe list to verify the empty state without modifying the preview database. The standard .NET suite tests both roles, isolation, logout, production and Descope configuration through HTTP. The standalone Playwright checks reject preview login.

## Switch cookbooks

Sign in as Sam and open **The Orchard Table**. Select your initials. Check that the drawer opens directly below your profile icon without moving the page. Check the current cookbook and each role. Press Escape and check that focus returns to the button and search filters remain intact. Open **Add recipe** and enter a title. Open the drawer, choose **The Garden Table**, decline the discard prompt and close the drawer. Check that the title remains. Repeat and confirm to switch. Check the new name, contributor permissions and empty list after reload. A guest with one cookbook should see no switcher.

The email suite also simulates a failed switch and checks the draft survives. Inspect the desktop and phone cookbook screenshots, the 320 px drawer and 200% zoom in `artifacts/email/`. The fixture disposes both cookbooks.

## Preview email sign-in

Use the [Descope walkthrough](../../../../docs/descope.md) for a real inbox. Check that **descope-callback** finishes and registers the exact web port. Check the signed-out page for **Sign in with email** and no provider setup controls. Sign in as Sam, choose **The Orchard Table**, invite a new guest and accept in another browser profile. Save a draft. Open the guest's account, choose **Link email**, verify the address and try cancelling. Repeat and confirm. Use **Sign in with email** in a fresh browser, open **My recipes** and check the draft. Remove access from **Members** and check both devices after reload.

The browser-enabled suite runs `tests/browser/email.spec.mjs` with a local OIDC provider. Inspect `artifacts/email/` for the cookbook picker, narrow WebKit confirmation and desktop cover. The HTTP test also checks stale tab rejection, independent device selection, unlinked identities, duplicate links, unverified addresses, wrong audience and stale callbacks. Real inbox delivery needs a configured development project.

For a live provider check, use the [no-inbox walkthrough](../../../../docs/descope.md#test-without-an-inbox). Verify a linked identity can return in another browser and an unlinked identity is denied. Keep test codes out of screenshots and logs.

## Gotchas

Start with a fresh, disposable preview database for the initial queue. A decision changes the queue for everyone using this preview. Sign out when done. Removing the Aspire PostgreSQL container resets both databases, so only do that on a disposable test stack. Keep invitation links out of screenshots.
