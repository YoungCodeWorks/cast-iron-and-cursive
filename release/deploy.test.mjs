import assert from 'node:assert/strict'
import { test } from 'node:test'
import { release } from './deploy.mjs'

const env = {
  GITHUB_EVENT_NAME: 'push', GITHUB_REF: 'refs/heads/main',
  GITHUB_REPOSITORY: 'YoungCodeWorks/cast-iron-and-cursive',
  VERIFY_RESULT: 'success', RELEASE_ENABLED: 'true', GITHUB_SHA: 'candidate',
  GH_TOKEN: 'synthetic-github', RAILWAY_TOKEN: 'synthetic-railway', RAILWAY_PROJECT_ID: 'project',
}
const pages = { index: 'cookbook', beta: 'notice' }

function rehearsal({ overrides, head = 'candidate', fail, wrongHost, api, frontend } = {}) {
  const events = []
  const deploy = release({ ...env, ...overrides }, pages, async (url, options) => {
    const { hostname, pathname } = new URL(url)
    if (hostname === 'backboard.railway.com') {
      assert.equal(options.headers['Project-Access-Token'], env.RAILWAY_TOKEN)
      const edges = [
        { node: { serviceName: 'api', healthcheckPath: '/health', preDeployCommand: ['/app/efbundle'], ...api } },
        { node: { serviceName: 'frontend', healthcheckPath: '/health', ...frontend } },
      ]
      return Response.json({ data: { projectToken: {
        projectId: 'project', environment: { name: 'production', serviceInstances: { edges } },
      } } })
    }
    if (hostname === 'api.github.com') {
      assert.equal(pathname, '/repos/YoungCodeWorks/cast-iron-and-cursive/git/ref/heads/main')
      return Response.json({ object: { sha: head } })
    }
    assert.equal(options.headers, undefined)
    assert.equal(options.redirect, 'manual')
    events.push(hostname + pathname)
    if (hostname === 'castironandcursive.com') {
      if (pathname === '/') return new Response(wrongHost ? pages.index : pages.beta)
      return new Response(null, { status: 404 })
    }
    if (pathname === '/') return new Response(pages.index)
    return Response.json({ member: null, familyName: null, googleEnabled: true, preview: false })
  }, (command, args, options) => {
    assert.equal(command, 'railway')
    assert.equal(options.env.GH_TOKEN, undefined)
    assert.equal(options.env.RAILWAY_TOKEN, env.RAILWAY_TOKEN)
    const service = args[args.indexOf('--service') + 1]
    assert.equal(args[1], service)
    assert.ok(args.includes('--path-as-root'))
    assert.ok(args.includes('--json'))
    events.push(service)
    if (service === fail) return { status: 1 }
    if (fail === 'queued') return { status: 0, stdout: '{"status":"queued"}' }
    return { status: 0, stdout: '{"message":"building"}\n{"status":"success"}\n' }
  })
  return { events, deploy }
}

for (const [reason, options] of Object.entries({
  'production disabled': { overrides: { RELEASE_ENABLED: '' } },
  'untrusted pull request': { overrides: { GITHUB_EVENT_NAME: 'pull_request' } },
  'different branch': { overrides: { GITHUB_REF: 'refs/heads/topic' } },
  'fork': { overrides: { GITHUB_REPOSITORY: 'other/cast-iron-and-cursive' } },
  'failed verification': { overrides: { VERIFY_RESULT: 'failure' } },
  'superseded revision': { head: 'newer' },
  'missing token': { overrides: { RAILWAY_TOKEN: '' } },
  'wrong project': { overrides: { RAILWAY_PROJECT_ID: 'elsewhere' } },
  'missing migration hook': { api: { preDeployCommand: null } },
  'missing health probe': { frontend: { healthcheckPath: null } },
  'independent Git deploys': { api: { source: { repo: 'another' } } },
  'deployment still in progress': { frontend: { latestDeployment: { status: 'DEPLOYING' } } },
})) {
  test('no deployments for ' + reason, async () => {
    const { events, deploy } = rehearsal(options)
    await assert.rejects(deploy)
    assert.deepEqual(events, [])
  })
}

test('only a healthy API unlocks the frontend and both domains are checked', async () => {
  const { events, deploy } = rehearsal()
  await deploy
  assert.deepEqual(events, ['api', 'frontend', 'castironandcursive.com/', 'castironandcursive.com/api/me',
    'internal.castironandcursive.com/', 'internal.castironandcursive.com/api/me'])
})

test('an unsuccessful API deployment or queued build stops before frontend', async () => {
  for (const fail of ['api', 'queued']) {
    const { events, deploy } = rehearsal({ fail })
    await assert.rejects(deploy, /confirm api/)
    assert.deepEqual(events, ['api'])
  }
})

test('frontend failure stops before smoke checks', async () => {
  const { events, deploy } = rehearsal({ fail: 'frontend' })
  await assert.rejects(deploy, /confirm frontend/)
  assert.deepEqual(events, ['api', 'frontend'])
})

test('serving the cookbook on the public host fails the release', async () => {
  await assert.rejects(rehearsal({ wrongHost: true }).deploy, /Unexpected response/)
})
