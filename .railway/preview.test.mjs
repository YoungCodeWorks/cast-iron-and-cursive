import assert from 'node:assert/strict'
import { spawnSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import test from 'node:test'
import { createRailwayContext, project } from 'railway/iac'
import configure from './railway.ts'

function plan(changes = []) {
  return { kind: 'railway.config.plan', environmentId: 'test', destructive: false, changeSet: { changes } }
}

function run(t, data, status = 2, ...args) {
  const dir = mkdtempSync(join(tmpdir(), 'railway-summary-'))
  t.after(() => rmSync(dir, { recursive: true, force: true }))
  const summary = join(dir, 'summary')
  const output = join(dir, 'output')
  writeFileSync(summary, '')
  writeFileSync(output, '')
  const input = typeof data === 'string' ? data : JSON.stringify(data) + '\n'
  const result = spawnSync(process.execPath, ['preview.mjs', String(status), ...args], {
    cwd: import.meta.dirname, input, encoding: 'utf8',
    env: { ...process.env, RAILWAY_ENVIRONMENT_ID: 'test', GITHUB_SHA: 'abc123',
      GITHUB_STEP_SUMMARY: summary, GITHUB_OUTPUT: output },
  })
  assert.ifError(result.error)
  const markdown = readFileSync(summary, 'utf8')
  const outputs = readFileSync(output, 'utf8')
  assert.doesNotMatch(markdown + outputs + result.stderr + result.stdout, /PRIVATE|654321|<script>|injected/)
  return { markdown, outputs, status: result.status, input, stderr: result.stderr }
}

test('Serverless is a reviewable setting and only the initial preview can request approval', t => {
  const data = plan([{ kind: 'resource.update', address: 'database.cookbook', field: 'deploy',
    details: ['deploy.sleepApplication (null → true)'] }])
  const result = run(t, data)
  assert.match(result.outputs, /^digest=/)
  assert.ok(result.markdown.includes('`deploy.sleepApplication` | Unset | On'))
  const drift = run(t, data, 2, '--after-apply')
  assert.equal(drift.status, 1)
  assert.equal(drift.outputs, '')
  assert.match(drift.markdown, /accepted the apply, but differences remain/)
  assert.doesNotMatch(drift.markdown, /Review deployments/)
})

test('follow-up shows remaining region changes and never suggests another apply', t => {
  const data = plan([{ kind: 'resource.update', address: 'database.cookbook', field: 'volume',
    details: ['volume.region ("ams" → "iad")'], after: { value: 'PRIVATE' } }])
  data.destructive = true
  const drift = run(t, data, 2, '--after-apply')
  assert.equal(drift.status, 1)
  assert.equal(drift.outputs, '')
  assert.ok(drift.markdown.includes('| Amsterdam | Virginia, US |'))
  assert.doesNotMatch(drift.markdown, /No deployment will run|Review deployments/)
  const clean = run(t, plan(), 0, '--after-apply')
  assert.equal(clean.status, 0)
  assert.equal(clean.outputs, '')
  assert.match(clean.markdown, /matches the approved revision/)
  const broken = run(t, 'PRIVATE', 1, '--after-apply')
  assert.equal(broken.status, 1)
  assert.match(broken.stderr, /accepted the apply but verification failed/)
})

test('clean production needs no deployment or approval', t => {
  const result = run(t, plan(), 0)
  assert.equal(result.status, 0)
  assert.match(result.markdown, /0 additions · 0 modifications · 0 deletions/)
  assert.match(result.markdown, /No deployment required/)
  assert.doesNotMatch(result.markdown, /Review deployments|Before/)
  assert.equal(result.outputs, '')
})

test('each setting has its own row and only the exact file digest passes to approval', t => {
  const result = run(t, plan([
    { kind: 'resource.create', address: 'database.example', resource: { type: 'database', engine: 'postgres' } },
    { kind: 'resource.update', address: 'service.frontend', field: 'deploy', details: [
      'deploy.healthcheckTimeout (60 → 65)', 'regions.ams (1 → 2)', 'deploy.sleepApplication (true → null)',
      'deploy.healthcheckPath ("/health" → "/PRIVATE")',
    ] },
  ]))
  assert.equal(result.status, 0)
  assert.match(result.markdown, /1 addition · 4 modifications · 0 deletions/)
  assert.ok(result.markdown.includes('| Add | `database.example` | Absent | PostgreSQL |'))
  assert.ok(result.markdown.includes('| Modify | `service.frontend` · `deploy.healthcheckTimeout` | 60 s | 65 s |'))
  assert.ok(result.markdown.includes('| 1 | 2 |'))
  assert.ok(result.markdown.includes('| On | Unset |'))
  assert.ok(result.markdown.includes('| `/health` | Hidden |'))
  const digest = createHash('sha256').update(result.input).digest('hex')
  assert.equal(result.outputs, `digest=${digest}\n`)
  assert.ok(result.markdown.includes(digest))
})

test('US move shows the frontend replica changes and new database, volume and image', t => {
  const result = run(t, plan([
    { kind: 'resource.update', address: 'service.frontend', field: 'deploy',
      details: ['regions.ams (1 → null)', 'regions.iad (null → 1)'] },
    { kind: 'resource.create', address: 'database.example', resource: {
      type: 'database', engine: 'postgres', deploy: { multiRegionConfig: { iad: { numReplicas: 1 } } },
    } },
    { kind: 'resource.update', address: 'database.example', field: 'volume', before: null,
      after: { region: 'iad', sizeMB: 5000 } },
    { kind: 'resource.update', address: 'database.example', field: 'source', before: null,
      after: { image: 'ghcr.io/railwayapp-templates/postgres-ssl:18' } },
  ]))
  assert.match(result.markdown, /3 additions · 2 modifications · 0 deletions/)
  assert.ok(result.markdown.includes('Amsterdam replicas | 1 | Unset'))
  assert.ok(result.markdown.includes('Virginia, US replicas | Unset | 1'))
  assert.ok(result.markdown.includes('`database.example` | Absent | PostgreSQL (Virginia, US)'))
  assert.ok(result.markdown.includes('`volume` | Absent | 5000 MB (Virginia, US)'))
  assert.ok(result.markdown.includes('`source` | Unset | PostgreSQL 18 (SSL)'))
})

test('the private photo bucket is the only addition in its approval preview', t => {
  const result = run(t, plan([
    { kind: 'resource.create', address: 'bucket.photos', resource: { type: 'bucket', config: { region: 'iad' } } },
  ]))
  assert.equal(result.status, 0)
  assert.match(result.outputs, /^digest=/)
  assert.ok(result.markdown.includes('1 addition · 0 modifications · 0 deletions'))
  assert.ok(result.markdown.includes('| Add | `bucket.photos` | Absent | Private bucket (Virginia, US · iad) |'))
})

test('the frontend source change shows removal of the GitHub trigger without displaying arbitrary repos', t => {
  const { markdown } = run(t, plan([{ kind: 'resource.update', address: 'service.frontend', field: 'source',
    details: ['source.checkSuites (true → null)', 'source.repo ("YoungCodeWorks/cast-iron-and-cursive" → null)',
      'source.type ("github" → "empty")', 'source.repo ("PRIVATE" → null)'],
  }]))
  assert.ok(markdown.includes('GitHub | Manual upload'))
  assert.ok(markdown.includes('`YoungCodeWorks/cast-iron-and-cursive` | Unset'))
  assert.ok(markdown.includes('`source.checkSuites` | On | Unset'))
})

test('the API plan shows the approved bundle and image paths while hiding arbitrary commands and variables', async t => {
  const { resources } = await configure(createRailwayContext({ environment: 'production' }), project)
  const api = resources.find(resource => resource.address === 'service.api')
  const frontend = resources.find(resource => resource.address === 'service.frontend')
  api.variables.SessionKeys__CertificateA = { type: 'literal', value: 'PRIVATE' }
  const data = plan([
    { kind: 'resource.create', address: api.address, resource: api },
    { kind: 'resource.update', address: frontend.address, field: 'build',
      details: [`build.watchPatterns (null → ${JSON.stringify(frontend.build.watchPatterns)})`] },
  ])
  const { markdown } = run(t, data)
  assert.match(markdown, /1 addition · 1 modification · 0 deletions/)
  assert.match(markdown, /Private API .*no source/)
  assert.match(markdown, /Pre-deploy `\/app\/efbundle` · 300 s/)
  assert.match(markdown, /Readiness `\/health` · 60 s/)
  for (const path of [...frontend.build.watchPatterns, ...api.build.watchPatterns]) {
    assert.ok(markdown.includes('`' + path + '`'))
  }
  api.source = { type: 'github', repo: 'PRIVATE' }
  assert.doesNotMatch(run(t, data).markdown, /no source/)
  delete api.source
  api.deploy.preDeployCommand.push('PRIVATE')
  api.build.watchPatterns.push('/PRIVATE')
  assert.match(run(t, data).markdown, /Pre-deploy Hidden/)
  api.networking = { customDomains: { 'example.test': {} } }
  assert.doesNotMatch(run(t, data).markdown, /Private API/)
})

test('raw plans, variable values, commands and Markdown never reach the summary or logs', t => {
  const data = plan([
    { kind: 'variable.set', address: 'service.frontend', variable: 'EXAMPLE', after: { value: 'PRIVATE' } },
    { kind: 'resource.update', address: 'database.example', field: 'volume', before: null,
      after: { region: 'iad', sizeMB: 'PRIVATE' } },
    { kind: 'variable.set', address: 'service.frontend', variable: 'SECOND',
      before: { value: 'PRIVATE' }, details: ['source.branch ("PRIVATE" → "PRIVATE")'] },
    { kind: 'resource.update', address: 'service.frontend', field: 'deploy',
      details: ['deploy.startCommand (123456 → 654321)', 'PRIVATE', 'deploy.healthcheckPath ("<script>" → "PRIVATE|x")'] },
    { kind: 'resource.update', address: 'x|injected', field: 'x\n<script>', summary: 'PRIVATE' },
  ])
  data.diff = 'PRIVATE'
  const result = run(t, data)
  assert.equal(result.status, 0)
  assert.ok(result.markdown.includes('`EXAMPLE` | Unset | Hidden'))
  assert.ok(result.markdown.includes('`SECOND` | Hidden | Hidden'))
  assert.ok(result.markdown.includes('`deploy.startCommand` | Hidden | Hidden'))
})

test('a deletion or destructive flag displays the block without emitting a digest', t => {
  for (const data of [plan([{ kind: 'resource.delete', address: 'service.frontend' }]),
    { ...plan([{ kind: 'resource.update', address: 'service.frontend' }]), destructive: true }]) {
    const result = run(t, data)
    assert.equal(result.status, 1)
    assert.match(result.markdown, /Blocked/)
    assert.equal(result.outputs, '')
    if (!data.destructive) assert.match(result.markdown, /1 deletion\*\*[\s\S]*Present \| Absent/)
  }
})

test('unreadable, mismatched and oversized plans cannot prompt approval', t => {
  const data = plan([{ kind: 'resource.create', address: 'service.example' }])
  for (const [input, status] of [['broken PRIVATE', 2], [plan(), 2], [data, 0], [data, 1],
    [{ ...data, environmentId: 'other' }, 2], [{ ...data, kind: 'other' }, 2],
    [plan(Array(30000).fill(data.changeSet.changes[0])), 2]]) {
    const result = run(t, input, status)
    assert.equal(result.status, 1)
    assert.equal(result.outputs + result.markdown, '')
  }
})
