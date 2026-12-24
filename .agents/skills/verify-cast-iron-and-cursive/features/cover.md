# Visit the family cookbook landing page

## Sub-features

- Open the home page directly on a desktop or phone and reload it.
- Read a sample recipe without signing in, learn how contributions work and expand answers about access.
- Follow an invitation, enter a local preview or reopen the signed-in cookbook.

## How to get to it (user POV)

With `CookbookHost` configured, open the public root to read the invitation-only beta notice. Follow your original invitation on the app host to join. The public notice has no sign-in or registration controls.

Open the web root. Choose **View sample recipe** to read Skillet Cornbread. Close with the close button or Escape. Choose **How it works** to see the contribution and review steps or **FAQ** to read about joining and privacy. These actions should leave any invitation link intact. In a signed-in session choose the masthead logo and **Open cookbook** to return without signing out.

## Driving it with Playwright

The published tests check the public notice at phone, desktop and 320 px widths. Inspect `beta-*.png` in the public beta result folders. Check that only the configured cookbook hostname serves the app and session proxy, and that the public notice loads without scripts or API calls. Playwright stops its temporary hosts after each test.

Run `npm --prefix tests/browser test` at the root. In each device profile check the main landmark, the level-one Cast Iron & Cursive heading, the “Recipes worth passing down.” headline and the handwritten cobbler caption. Both navigations must return 200 without page errors or horizontal overflow.

In each `artifacts/browser/cover-*/` folder, read `navigation.json`, compare `navigate.aria.yml` with `reload.aria.yml` and examine both PNGs. Check the skillet C, gingham trim and illustrated cobbler. In `sample.png` check Aunt June and Sam have separate credits, and ½ tsp salt and ¼ cup melted butter remain legible. Escape should return focus to the sample button. Expand the privacy answer after navigating to FAQ.

Run the browser-enabled Aspire suite for invitation navigation, Descope email sign-in, keyboard access to the local profiles and the signed-in return. See [family](family.md) and [preview](preview.md).

## Gotchas

The standalone frontend needs no API for this page. The sample is fictional and independent of any family account. The proxy test starts a separate API without a database, verifies its root returns 404 and checks the session through the frontend. Use the Aspire test for the database check.
