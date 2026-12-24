import assert from 'node:assert/strict'
import { access } from 'node:fs/promises'
import { isDeepStrictEqual } from 'node:util'
import { createRailwayContext, preserve, project } from 'railway/iac'
import configure from './railway.ts'

const context = createRailwayContext({ command: 'plan', environment: 'production' })
const { resources } = await configure(context, project)
const frontend = resources.find(resource => resource.address === 'service.frontend')
assert(frontend, 'Missing production frontend')
assert.equal(frontend.source?.repo, 'YoungCodeWorks/cast-iron-and-cursive')
assert.equal(frontend.source?.branch, 'main')
assert.equal(frontend.source?.checkSuites, true, 'Enable Wait for CI on the frontend')
assert.equal(frontend.build?.dockerfilePath, 'release/frontend/Dockerfile')
await access(new URL('../' + frontend.build.dockerfilePath, import.meta.url))

// Only the public notice is approved for automatic deployment before #34.
assert.deepEqual(Object.keys(frontend.networking?.customDomains ?? {}), ['castironandcursive.com'])
assert(isDeepStrictEqual(frontend.variables, {
  CookbookHost: preserve(),
  RAILWAY_DOCKERFILE_PATH: preserve(),
}), 'Keep the public frontend variables in Railway and leave ApiOrigin unset')
