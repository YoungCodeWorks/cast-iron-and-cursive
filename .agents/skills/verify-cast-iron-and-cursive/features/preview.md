# Local preview

## Sub-features

- Open the sample cookbook as an organizer or contributor in local Aspire development.
- Check that the preview cannot write to the regular family database.

## How to get to it (user POV)

With no Google or owner credentials, launch Aspire and open **web** on localhost. Choose **Enter as organizer**. Check the local preview label and three published recipes. Select **Breads** and confirm the list shows Skillet Cornbread. Select **All**, then **View recipe** on Summer Peach Cobbler. Check that Nell and Sam have separate credits. In **Review**, check that Honey Peach Lemonade has “1 1/2 cups” of water. Select the account initials, sign out, then **Enter as contributor**. Open **My recipes** and find the same pending drink. **Review** and **Members** should be absent.

## Driving it with Playwright

Run the browser-enabled .NET suite. It launches `tests/browser/preview.spec.mjs` against the development fixture. Inspect `artifacts/preview/` on all three layouts. Check that reload retains the selected profile and sign-out restores both choices. Verify the cover and navigation fit a phone viewport. The standard .NET suite tests both roles, isolation, logout, production and Google configuration through HTTP. The standalone Playwright checks reject preview login.

## Gotchas

Start with a fresh, disposable preview database for the initial queue. A decision changes the queue for everyone using this preview. Sign out when done. Removing the Aspire PostgreSQL container resets both databases, so only do that on a disposable test stack. Keep invitation links out of screenshots.
