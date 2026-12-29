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
assert.equal(frontend.deploy.sleepApplication, true)
assert.deepEqual(frontend.deploy.multiRegionConfig, { iad: { numReplicas: 1 } })
assert.equal(frontend.build?.dockerfilePath, 'release/frontend/Dockerfile')
await access(new URL('../' + frontend.build.dockerfilePath, import.meta.url))

// Only the public notice is approved for automatic deployment before #34.
assert.deepEqual(Object.keys(frontend.networking?.customDomains ?? {}), ['castironandcursive.com'])
assert(isDeepStrictEqual(frontend.variables, {
  CookbookHost: preserve(),
  RAILWAY_DOCKERFILE_PATH: preserve(),
}), 'Keep the public frontend variables in Railway and leave ApiOrigin unset')

const cookbook = resources.find(resource => resource.address === 'database.cookbook')
assert.equal(cookbook?.engine, 'postgres')
assert.equal(cookbook.source.image, 'ghcr.io/railwayapp-templates/postgres-ssl:18')
assert.deepEqual(cookbook.deploy.multiRegionConfig, { iad: { numReplicas: 1 } })
assert.equal(cookbook.deploy.sleepApplication, true)
assert.equal(cookbook.defaultMountPath, '/var/lib/postgresql/data')
assert.deepEqual(cookbook.volume, { region: 'iad', sizeMB: 5000 })
assert.equal(cookbook.networking, undefined, 'Keep PostgreSQL private without a public domain or TCP proxy')

const photos = resources.find(resource => resource.address === 'bucket.photos')
assert.deepEqual(photos?.config, { region: 'iad' }, 'Keep photos in Virginia without browser or expiry rules')
