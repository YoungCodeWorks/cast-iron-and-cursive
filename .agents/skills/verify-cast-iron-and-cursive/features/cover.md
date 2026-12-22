# Open the family cookbook cover

## Sub-features

- Open the home page directly on a desktop or phone.
- Reload the page with the same title, artwork, and caption.

## How to get to it (user POV)

Open the root URL of the web application. The cover should appear immediately without a login. Reload using the browser. No form submission or data change is expected.

## Driving it with Playwright

Run `npm --prefix tests/browser test` at the repository root. In each device profile the harness navigates to `/`, then reloads. Check for the main landmark, the level-one heading “Cast Iron & Cursive”, “Family cookbook” and “Recipes worth passing down”. Both navigations must return 200 with no page errors or horizontal overflow.

In each `artifacts/browser/cover-*/` folder, read `navigation.json`, compare `navigate.aria.yml` with `reload.aria.yml`, and examine `navigate.png` and `reload.png`. Check the skillet with a cursive C, the live title, the cobbler illustration and the handwritten caption inside the taped card. In a signed-in session, select the masthead logo and **Open cookbook** to return without signing out.

## Gotchas

Both illustrations are decorative and absent from the accessibility tree. A visible page title alone does not prove React rendered the cover. The standalone frontend can show this screen without an API. The proxy check starts a separate API with no database, verifies that its root returns 404 and checks the session through the frontend. Use the Aspire test for the database check.
