import assert from 'node:assert/strict'
import test from 'node:test'
import { managementApi } from '../../scripts/descope-management.mjs'

test('request a fresh Descope email code directly for a cookbook test login', async () => {
  const calls = []
  const api = managementApi('PTest', 'synthetic-key', async (url, options) => {
    calls.push({ url, options })
    return Response.json({ code: '012345' })
  })
  assert.equal(await api.testCode('june'), '012345')
  await assert.rejects(api.testCode('someone@example.org'))
  assert.equal(calls.length, 1)
  const [{ url, options }] = calls
  assert.equal(url, 'https://api.descope.com/v1/mgmt/tests/generate/otp')
  assert.equal(options.headers.Authorization, 'Bearer PTest:synthetic-key')
  assert.equal(options.redirect, 'error')
  assert.equal(options.method, 'POST')
  assert.deepEqual(JSON.parse(options.body), { loginId: 'june@example.test', deliveryMethod: 'email' })
})

test('read the project and application and update only the OIDC endpoint', async () => {
  const requests = []
  const api = managementApi('PTest', 'synthetic-key', async (url, options) => {
    requests.push([options.method, url, options.body])
    return Response.json({})
  })
  await api.loadProject()
  await api.loadApps()
  const update = { id: 'preview', approvedRedirectUrls: ['http://localhost:12345/auth/descope/callback'] }
  await api.updateApp(update)
  assert.deepEqual(requests, [
    ['GET', 'https://api.descope.com/v1/mgmt/project', undefined],
    ['GET', 'https://api.descope.com/v1/mgmt/sso/idp/apps/load', undefined],
    ['POST', 'https://api.descope.com/v1/mgmt/sso/idp/app/oidc/update', JSON.stringify(update)],
  ])
})

test('reject missing settings and avoid leaking response content in errors', async () => {
  assert.throws(() => managementApi('PTest', ''), /DESCOPE_MANAGEMENT_KEY/)
  assert.throws(() => managementApi('', 'synthetic-key'), /DESCOPE_PROJECT_ID/)
  const api = managementApi('PTest', 'synthetic-key', async () => new Response('private data', { status: 403 }))
  await assert.rejects(api.testCode('sam'), error => /403/.test(error.message) && !/private|synthetic/.test(error.message))
})
