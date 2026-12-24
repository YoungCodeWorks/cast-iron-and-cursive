import assert from 'node:assert/strict'
import { existsSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import test from 'node:test'
import { exportPKCS8, exportSPKI, generateKeyPair } from 'jose'
import { run } from './deploy.mjs'
import { digestOf } from './plan.mjs'

const keys = await generateKeyPair('RSA-OAEP-256', { extractable: true })
const viewer = { RAILWAY_VIEWER_TOKEN: 'viewer', PLAN_PUBLIC_KEY: await exportSPKI(keys.publicKey) }
const writer = { RAILWAY_TOKEN: 'writer', PLAN_PRIVATE_KEY: await exportPKCS8(keys.privateKey) }
const sha = 'a'.repeat(40), tree = 'b'.repeat(40)
const privateValue = 'private-example'

function scenario(t) {
  const dir = mkdtempSync(join(tmpdir(), 'railway-test-'))
  t.after(() => rmSync(dir, { recursive: true, force: true }))
  const env = {
    GITHUB_REF: 'refs/heads/main', GITHUB_SHA: sha, GITHUB_RUN_ATTEMPT: '1', GITHUB_RUN_ID: '123',
    RAILWAY_PROJECT_ID: 'project', RAILWAY_ENVIRONMENT_ID: 'env', GH_TOKEN: 'github',
    RUNNER_TEMP: dir, GITHUB_STEP_SUMMARY: join(dir, 'summary'), GITHUB_OUTPUT: join(dir, 'output'),
  }
  const changes = [{
    kind: 'resource.update', address: 'service.frontend', field: 'deploy', severity: 'safe',
    before: { healthcheckTimeout: 60 }, after: { healthcheckTimeout: 65, startCommand: privateValue },
  }]
  const f = {
    dir, env, envelope: join(dir, 'reviewed.jwe'), main: sha, result: 'success',
    rules: [{ type: 'required_reviewers', reviewers: [{}] }],
    plan: { kind: 'railway.config.plan', version: 1, cliVersion: '5.91.2', environmentId: 'env',
      sourceTree: tree, configEtag: 'initial', changeSet: { changes }, diff: privateValue },
    role: 'VIEWER', etag: 'initial', staged: false, code: 2, commands: [],
  }
  const request = async (url, options) => {
    if (url.startsWith('https://backboard.railway.com/')) {
      const { query, variables } = JSON.parse(options.body)
      if (query.includes('me {')) assert.equal(options.headers.Authorization, 'Bearer viewer')
      else assert.equal(options.headers['Project-Access-Token'], 'writer')
      const more = f.staged && !variables.after
      return Response.json({ data: {
        me: { id: 'reader' }, project: { name: 'Cast Iron and Cursive', members: [{ id: 'reader', role: f.role }] },
        environment: { id: 'env', name: 'production', projectId: 'project', configEtag: f.etag },
        environmentPatches: { edges: [{ node: { status: variables.after ? 'STAGED' : 'COMMITTED' } }],
          pageInfo: { hasNextPage: more, endCursor: 'next' } },
      } })
    }
    assert.equal(options.headers.Authorization, 'Bearer github')
    if (url.endsWith('/git/ref/heads/main')) return Response.json({ object: { sha: f.main } })
    if (url.endsWith('/verify.yml/runs?branch=main&event=push&head_sha=' + sha))
      return Response.json({ workflow_runs: [{ head_sha: sha, head_branch: 'main', event: 'push',
        status: 'completed', conclusion: f.result }] })
    if (url.endsWith('/environments/railway-infrastructure'))
      return Response.json({ protection_rules: f.rules })
    assert.fail('Unexpected GitHub request')
  }
  const cli = (args, credentials) => {
    f.commands.push(args[0])
    assert.deepEqual(args.slice(1, 5), ['--project', 'project', '--environment', 'env'])
    if (args[0] === 'plan') {
      assert.deepEqual(credentials, { RAILWAY_API_TOKEN: 'viewer' })
      assert.deepEqual(args.slice(5), ['--out', args[6], '--detailed-exit-code'])
      if (f.plan) writeFileSync(args[6], JSON.stringify(f.plan))
      return f.code
    }
    assert.deepEqual(credentials, { RAILWAY_TOKEN: 'writer' })
    assert.deepEqual(args.slice(5), ['--plan', args[6], '--yes'])
    f.applied = readFileSync(args[6], 'utf8')
    return 0
  }
  f.run = mode => run(mode, { ...(mode === 'apply' ? writer : viewer), ...env }, tree, request, cli)
  f.preview = async () => {
    await f.run('plan')
    env.PLAN_DIGEST = readFileSync(env.GITHUB_OUTPUT, 'utf8').trim().split('=')[1]
  }
  return f
}

test('apply uses the exact encrypted plan and checks for drift even after a new merge', async t => {
  const f = scenario(t)
  const webhook = 'https://example.invalid/hook/FAKE-WEBHOOK-123'
  f.plan.changeSet.changes.push({
    kind: 'variable.set', address: 'service.frontend', variable: 'EXAMPLE_WEBHOOK', after: { value: webhook },
  })
  const original = JSON.stringify(f.plan)
  await f.preview()
  assert.equal(f.env.PLAN_DIGEST, digestOf(original))
  const summary = readFileSync(f.env.GITHUB_STEP_SUMMARY, 'utf8')
  assert(summary.includes('[View current production settings in Railway](https://railway.com/project/project?environmentId=env)'))
  assert.match(summary, /healthcheckTimeout.*60.*65/)
  assert.match(summary, /variable.set/)
  assert.deepEqual(readdirSync(f.dir).sort(), ['output', 'reviewed.jwe', 'summary'])
  for (const name of readdirSync(f.dir)) {
    const contents = readFileSync(join(f.dir, name), 'utf8')
    assert(!contents.includes(privateValue))
    assert(!contents.includes('FAKE-WEBHOOK-123'))
  }
  await f.run('apply')
  assert.equal(f.applied, original)
  f.main = 'c'.repeat(40) // Another merge must not skip the read-only check of the applied commit.
  await assert.rejects(f.run('verify'), /Changes remain/)
  f.plan.changeSet.changes = []
  f.code = 0
  await f.run('verify')
  assert.deepEqual(f.commands, ['plan', 'apply', 'plan', 'plan'])
})

test('no change skips approval, artifact and apply', async t => {
  const f = scenario(t)
  f.plan.changeSet.changes = []
  f.code = 0
  await f.run('plan')
  assert.deepEqual(readdirSync(f.dir), ['summary'])
  assert.deepEqual(f.commands, ['plan'])
})

for (const [name, change, error] of [
  ['failed verification', f => { f.result = 'failure' }, /Verify/],
  ['write-capable planner', f => { f.role = 'ADMIN' }, /Viewer/],
  ['CLI failure', f => { f.code = 1 }, /plan failed/],
  ['usage error with exit 2', f => { f.plan = null }, /ENOENT/],
  ['inconsistent exit code', f => { f.code = 0 }, /Unexpected/],
  ['wrong target', f => { f.plan.environmentId = 'other' }, /Unexpected/],
  ['destructive change', f => { f.plan.changeSet.changes[0].kind = 'resource.delete' }, /Destructive/],
  ['missing reviewer rule', f => { f.rules = [] }, /reviewer/],
]) {
  test(name + ' cannot schedule an apply', async t => {
    const f = scenario(t)
    change(f)
    await assert.rejects(f.run('plan'), error)
    assert(!existsSync(f.env.GITHUB_OUTPUT) && !existsSync(f.envelope))
  })
}

for (const [name, change, error] of [
  ['removed reviewers', f => { f.rules[0].reviewers = [] }, /reviewer/],
  ['new commit', f => { f.main = 'c'.repeat(40) }, /Superseded/],
  ['failed Verify rerun', f => { f.result = 'failure' }, /Verify/],
  ['changed production', f => { f.etag = 'new' }, /Production changed/],
  ['staged edits on next page', f => { f.staged = true }, /outstanding/],
  ['rerun', f => { f.env.GITHUB_RUN_ATTEMPT = '2' }, /fresh run/],
  ['digest mismatch', f => { f.env.PLAN_DIGEST = 'changed' }, /Plan changed/],
  ['corrupt artifact', f => { writeFileSync(f.envelope, 'invalid') }, /Invalid Compact JWE/],
]) {
  test(name + ' blocks apply even with an existing plan', async t => {
    const f = scenario(t)
    await f.preview()
    change(f)
    await assert.rejects(f.run('apply'), error)
    assert.deepEqual(f.commands, ['plan'])
  })
}
