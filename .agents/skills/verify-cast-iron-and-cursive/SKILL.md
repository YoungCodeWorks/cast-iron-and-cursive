---
name: verify-cast-iron-and-cursive
description: Verify Cast Iron & Cursive through Aspire, PostgreSQL, Chromium and WebKit. Use for family access, recipe submission, moderation, build, packaging or UI changes.
---

# Verify Cast Iron & Cursive

Read the [feature map](features/README.md) and select the affected journeys. Run from the repo root in a dedicated checkout. Parallel runs in the same checkout share Vite output and Playwright evidence. Keep real credentials and family data out of the run.

Choose a concrete check from the relevant [product](../../../docs/PRODUCT.md), [design](../../../docs/DESIGN.md) or [security](../../../docs/SECURITY.md) principle. For example, submit a card without a story, inspect a recipe without a photo or try opening another family’s photo by direct link. Record what the relative could see or do.

## Launch

With the .NET 11 SDK, Node 24 or 26, and Docker running Linux containers, prepare the checkout.

```sh
dotnet tool restore
npm ci --prefix src/client
npm --prefix src/client run contract -- --check
npm ci --prefix tests/browser
cd tests/browser
npx playwright install chromium webkit --only-shell
cd ../..
dotnet build CastIronAndCursive.slnx
dotnet ef migrations has-pending-model-changes --no-build --project src/CastIronAndCursive.Database
```

On a clean Linux CI runner, add `--with-deps` to the browser install. The integration suite creates a temporary database and synthetic OIDC provider. No production credentials are required. Keep real accounts and databases out of this checkout.

For automated checks the commands in Drive own launch and teardown. To inspect the stack manually, first check for an existing AppHost from this checkout. Use `aspire run --isolated --detach --format Json --non-interactive` with Aspire CLI 17. Record only the returned `appHostPid`. Keep the dashboard URL and login token private. Wait for the database and web resource, then run Doctor. Use Cleanup on failure too.

## Doctor

Check `docker info --format '{{.OSType}}'` for `linux`. For a manual run, `aspire describe` must show the intended AppHost with a successfully completed `migrations` job and healthy `postgres`, `cookbook`, `photos`, `api` and `web`. If ownership is ambiguous, stop here and isolate the checkout. Check `/openapi/v1.json` on the API and expect a 404 at the API root. Open the listed web URL, check `/health` for HTTP 200 and `Healthy`, and confirm a visible Cast Iron & Cursive heading at `/`. A successful probe alone can hide missing client files.

For an automated run, the Playwright setup reads the listening URL from its own child process. Each cover test checks frontend readiness and compares the HTML actually served with the just-published index before checking the React view. If startup fails inspect build output, Docker availability and the AppHost log for the first failed resource.

## Drive

```sh
dotnet test CastIronAndCursive.slnx -e CAST_IRON_AND_CURSIVE_BROWSER=1
npm --prefix tests/browser test
```

Require zero skipped tests in the full run. The .NET suite checks APIs and runs [the family journey](features/family.md) and [local preview](features/preview.md) through the actual Aspire web endpoint in Chromium and WebKit emulation. The npm command verifies [the landing page](features/cover.md) on the standalone frontend and verifies proxying to a separately published API. Run `dotnet test CastIronAndCursive.slnx` alone for a fast API check with mobile browsers skipped.

## Evidence

For [cookbook browsing](features/preview.md), exercise search, filtering, return from the reader and the empty state. Inspect the same recipe at phone and desktop widths.

For [recipe photos](features/photos.md), inspect the retry, entry and both review images in each family run. Confirm the test stack’s SeaweedFS container exits alongside PostgreSQL.

Inspect `artifacts/browser/cover-*/`, `artifacts/preview/preview-*/` and `artifacts/family/family-*/` after the run. Inspect the sample recipe PNG and compare the landing page PNGs and accessibility snapshots against each device's navigation record. Check the family's saved changes from the reader session and compare the fractions in the two published revisions. Retain the test summaries, actual result and any uncovered paths. Copy evidence you want to keep before another run. Omit tokens, invitation links and cookies from shared evidence.

## Cleanup

The test fixture disposes its AppHost and container. Playwright stops its own frontend and API children. Verify the recorded PID has exited and the run's PostgreSQL container is gone. After a manual launch, use `aspire stop --pid` followed by the recorded numeric AppHost PID. Never stop unrelated processes, delete shared volumes or remove proof artifacts. Check that the evidence is still readable.

## Helpers

`dotnet test CastIronAndCursive.slnx -e CAST_IRON_AND_CURSIVE_BROWSER=1` runs the [Aspire checks](../../../tests/CastIronAndCursive.Tests/AppHostTests.cs) and launches [family.spec.mjs](../../../tests/browser/family.spec.mjs) and [preview.spec.mjs](../../../tests/browser/preview.spec.mjs) with the fixture's ephemeral endpoints. `npm --prefix tests/browser test` publishes and runs the [cover harness](../../../tests/browser/cover.spec.mjs). Update this skill, its map and tests together when a journey changes.
