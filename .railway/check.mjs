import assert from 'node:assert/strict'
import { readFile } from 'node:fs/promises'
import { isDeepStrictEqual } from 'node:util'
import { createRailwayContext, preserve, project, ref } from 'railway/iac'
import configure from './railway.ts'

const context = createRailwayContext({ command: 'plan', environment: 'production' })
const { resources, variables } = await configure(context, project)
assert.deepEqual(variables, { managed: true })
const frontend = resources.find(resource => resource.address === 'service.frontend')
assert(frontend, 'Missing production frontend')
assert.equal(frontend.source?.repo, 'YoungCodeWorks/cast-iron-and-cursive')
assert.equal(frontend.source?.branch, 'main')
assert.equal(frontend.source?.checkSuites, true, 'Enable Wait for CI on the frontend')
assert.equal(frontend.deploy.sleepApplication, true)
assert.deepEqual(frontend.deploy.multiRegionConfig, { iad: { numReplicas: 1 } })
assert.equal(frontend.build?.dockerfilePath, 'release/frontend/Dockerfile')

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

const api = resources.find(resource => resource.address === 'service.api')
assert.equal(api?.kind, 'empty')
assert.equal(api.source, undefined, 'Keep the API disconnected from GitHub until release approval')
assert.equal(api.networking, undefined, 'Do not expose the API via public domains or TCP proxies')
assert.equal(api.build.dockerfilePath, 'release/api/Dockerfile')
assert.deepEqual(api.deploy, {
  multiRegionConfig: { iad: { numReplicas: 1 } },
  sleepApplication: true,
  preDeployCommand: ['/app/efbundle'],
  preDeployTimeoutSeconds: 300,
  healthcheckPath: '/health',
  healthcheckTimeout: 60,
})
assert(isDeepStrictEqual(api.variables, {
  RAILWAY_DOCKERFILE_PATH: { type: 'literal', value: '/' + api.build.dockerfilePath },
  ConnectionStrings__cookbook: {
    type: 'literal',
    value: 'Host=${{cookbook.RAILWAY_PRIVATE_DOMAIN}};Port=${{cookbook.PGPORT}};Database=${{cookbook.PGDATABASE}};Username=${{cookbook.PGUSER}};Password=${{cookbook.PGPASSWORD}};SSL Mode=Require',
  },
  Photos__Endpoint: ref(photos, 'ENDPOINT'),
  Photos__Bucket: ref(photos, 'BUCKET'),
  Photos__AccessKey: ref(photos, 'ACCESS_KEY_ID'),
  Photos__SecretKey: ref(photos, 'SECRET_ACCESS_KEY'),
  Photos__Region: ref(photos, 'REGION'),
  Authentication__Descope__Enabled: { type: 'literal', value: 'true' },
  Authentication__Descope__PublicOrigin: { type: 'literal', value: 'https://app.castironandcursive.com' },
  Authentication__Descope__Issuer: preserve(),
  Authentication__Descope__ClientId: preserve(),
  Authentication__Descope__ClientSecret: preserve(),
  Family__OwnerEmail: preserve(),
  Family__OwnerName: preserve(),
  Family__Name: preserve(),
  SessionKeys__Certificate: preserve(),
  SessionKeys__PreviousCertificate: preserve(),
}), 'Keep credentials in Railway and use the private database and photo references')

// Compare watch paths with the repository inputs of each image, excluding stage copies.
for (const { build, source } of [frontend, api]) {
  assert.equal(source?.rootDirectory, undefined)
  assert.equal(build.builder, 'DOCKERFILE')
  const dockerfile = await readFile(new URL('../' + build.dockerfilePath, import.meta.url), 'utf8')
  const inputs = new Set(['/.dockerignore', '/' + build.dockerfilePath])
  for (const [, args] of dockerfile.matchAll(/^COPY (?!.*--from=)(.+)$/gm)) {
    for (const path of args.trim().split(/\s+/).slice(0, -1)) {
      if (path === 'src/client/package*.json') continue // covered by the full client directory
      inputs.add('/' + path + (path.endsWith('/') ? '**' : ''))
    }
  }
  assert.deepEqual(new Set(build.watchPatterns), inputs, build.dockerfilePath)
}
