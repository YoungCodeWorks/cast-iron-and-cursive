import assert from 'node:assert/strict'
import test from 'node:test'
import { previewClient, syncCallback } from '../../scripts/descope-callback.mjs'

const origin = 'http://localhost:41111'
const client = { projectId: 'PTest', clientId: 'preview', callback: origin + '/auth/descope/callback' }
const old = client.callback.replace('41111', '41112')
const active = client.callback.replace('41111', '41113')
const other = 'https://example.test/callback'

function provider(redirects = []) {
  const project = { id: client.projectId, name: 'CastIronCursive-NonProd' }
  const app = {
    id: 'oidc', name: 'Test', enabled: true,
    oidcSettings: {
      clientId: client.clientId, clientType: 'confidential', issuer: 'https://api.descope.com/PTest',
      loginPageUrl: 'https://example.test/login', approvedRedirectUrls: redirects,
    },
  }
  const writes = []
  const call = {
    loadProject: async () => project,
    loadApps: async () => ({ apps: [structuredClone(app)] }),
    updateApp: async args => {
      assert.equal(args.id, app.id)
      writes.push(args)
      app.oidcSettings.approvedRedirectUrls = args.approvedRedirectUrls
    },
  }
  return { project, app, writes, call }
}

test('only register the local preview origin from the real OIDC redirect', async () => {
  const auth = new URL('https://api.descope.com/oauth2/v1/PTest/authorize')
  auth.searchParams.set('redirect_uri', client.callback)
  auth.searchParams.set('client_id', client.clientId)
  let enabled = false
  const request = async (url, options) => {
    assert.equal(url.origin, origin)
    assert.equal(options.redirect, 'manual')
    if (url.pathname === '/api/me') return Response.json({ preview: true, descopeEnabled: enabled })
    assert.equal(url.pathname, '/auth/descope')
    return Response.redirect(auth, 302)
  }
  assert.equal(await previewClient(origin, request), undefined)
  enabled = true
  assert.deepEqual(await previewClient(origin, request), client)
  await assert.rejects(previewClient('http://localhost:41111@other.test', request))
  auth.searchParams.set('redirect_uri', other)
  await assert.rejects(previewClient(origin, request))
  auth.searchParams.set('redirect_uri', client.callback)
  auth.hostname = 'example.test'
  await assert.rejects(previewClient(origin, request))
})

test('retire only stopped callbacks recorded by this checkout and skip repeat writes', async () => {
  const untracked = client.callback.replace('41111', '41114')
  const { call, writes } = provider([old, active, other, untracked])
  const previous = { clientId: client.clientId, callbacks: [old, active, other] }
  const state = await syncCallback(call, client.projectId, client, previous, async url => url === old)
  assert.deepEqual(writes[0].approvedRedirectUrls, [active, other, untracked, client.callback])
  assert.deepEqual(state.callbacks, [active, other, client.callback])
  await syncCallback(call, client.projectId, client, state, async () => false)
  assert.equal(writes.length, 1)
})

test('keep a manually registered callback after using it and moving to another port', async () => {
  const { call, writes } = provider([old])
  const state = await syncCallback(call, client.projectId, { ...client, callback: old })
  assert.deepEqual(state.callbacks, [])
  await syncCallback(call, client.projectId, client, state, async () => true)
  assert.deepEqual(writes[0].approvedRedirectUrls, [old, client.callback])
})

test('recognize empty Descope defaults and preserve the scope policy when changing ports', async () => {
  const { app, writes, call } = provider()
  Object.assign(app, { logo: '', samlSettings: null, trustedAppIds: [] })
  Object.assign(app.oidcSettings, {
    claims: [], clientSecret: '', forcePkce: false, jwtBearerSettings: { issuers: {}, jwtBearerGrantTypeAudienceToUse: '' },
    noScopeBehavior: 'legacyNoScopePolicy',
  })
  const state = await syncCallback(call, client.projectId, client)
  assert.equal(state.projectId, client.projectId)
  assert.equal(writes[0].noScopeBehavior, 'legacyNoScopePolicy')
  assert.equal('clientSecret' in writes[0], false)
})

test('preserve unknown settings and refuse production or another application', async () => {
  const { project, app, writes, call } = provider()
  const sync = () => syncCallback(call, client.projectId, client)
  await assert.rejects(syncCallback(call, 'PAnother', client))
  project.tags = ['production']
  await assert.rejects(sync())
  project.tags = []
  app.oidcSettings.clientId = 'another'
  await assert.rejects(sync())
  app.oidcSettings.clientId = client.clientId
  app.oidcSettings.forcePkce = true
  await assert.rejects(sync())
  assert.equal(writes.length, 0)
})
