# Local preview

## Sub-features

- Open the sample cookbook as an organizer or contributor in local Aspire development.
- Check that the preview cannot write to the regular family database.

## How to get to it (user POV)

With no Google or owner credentials, launch Aspire and open **web** on localhost. Choose **Enter as organizer**. Check the local preview label, both published recipes and the **Review** queue. Open Honey Peach Lemonade and check that the water amount reads “1 1/2 cups”. Sign out, then **Enter as contributor**. Open **My recipes** and find the same pending drink. **Review** and **Members** should be absent.

## Driving it with Playwright

Use button roles and the labels above against the web endpoint from Aspire. Check that reload retains the selected profile and sign-out restores both choices. Verify the cover and navigation fit a phone viewport. The standard .NET suite tests both roles, isolation, logout, production and Google configuration through HTTP. The standalone Playwright checks reject preview login.

## Gotchas

Start with a fresh, disposable preview database for the initial queue. A decision changes the queue for everyone using this preview. Sign out when done. Removing the Aspire PostgreSQL container resets both databases, so only do that on a disposable test stack. Keep invitation links out of screenshots.
