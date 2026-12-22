---
name: verify-flour-and-ink
description: Launch Flour & Ink through Aspire, check its PostgreSQL connection and verify the published React cover in mobile and desktop Chromium. Use for build, startup, deployment packaging or browser changes.
---

# Verify Flour & Ink

Read the [feature map](features/README.md) and select the affected journeys. Run from the repo root in a dedicated checkout. Parallel runs in the same checkout share Vite output and Playwright evidence. Keep real credentials and family data out of the run.

## Launch

With the .NET 11 SDK, Node 24 or 26, and Docker running Linux containers, prepare the checkout.

```sh
npm ci --prefix src/client
npm ci --prefix tests/browser
cd tests/browser
npx playwright install chromium --only-shell
cd ../..
dotnet build FlourAndInk.slnx
```

On a clean Linux CI runner, add `--with-deps` to the browser install. No sign-in or seed data applies to the cover.

For automated checks the commands in Drive own launch and teardown. To inspect the stack manually, first check for an existing AppHost from this checkout. Use `aspire run --isolated --detach --format Json --non-interactive` with Aspire CLI 17. Record only the returned `appHostPid`. Keep the dashboard URL and login token private. Wait for the database and web resource, then run Doctor. Use Cleanup on failure too.

## Doctor

Check `docker info --format '{{.OSType}}'` for `linux`. For a manual run, `aspire describe` must show the intended AppHost with healthy `postgres`, `cookbook` and `web`. If ownership is ambiguous, stop here and isolate the checkout. Open the listed web URL, check `/health` for HTTP 200 and `Healthy`, and confirm a visible Flour & Ink heading at `/`. A successful probe alone can hide missing client files.

For an automated run, the Playwright setup reads the listening URL from its own child process. Each test checks readiness and compares the HTML actually served with the just-published index before checking the React view. If startup fails inspect build output, Docker availability and the AppHost log for the first failed resource.

## Drive

```sh
dotnet test FlourAndInk.slnx
npm --prefix tests/browser test
```

Require the Aspire database query and web check plus both browser journeys. The browser suite exercises standalone published output. It cannot prove the Aspire connection by itself. Follow [the cover journey](features/cover.md) to interpret the results.

## Evidence

Inspect `artifacts/browser/cover-*/` after the run. Compare both PNGs and accessibility snapshots against each device's navigation record. Retain the test summaries, actual result and any uncovered paths. Copy evidence you want to keep before another run. For future writes, prove the user action and a separate read of saved state after reload. Keep real app behavior intact and isolate paid providers at their boundaries.

## Cleanup

The test fixture disposes its AppHost and container. Playwright stops its own web child. Verify the recorded PID has exited and the run's PostgreSQL container is gone. After a manual launch, use `aspire stop --pid` followed by the recorded numeric AppHost PID. Never stop unrelated processes, delete shared volumes or remove proof artifacts. Check that the evidence is still readable.

## Helpers

`dotnet test FlourAndInk.slnx` runs the [Aspire probe](../../../tests/FlourAndInk.Tests/AppHostTests.cs). `npm --prefix tests/browser test` publishes and runs the [browser harness](../../../tests/browser/cover.spec.mjs). Update this skill, its map and tests together when the public journey changes.
