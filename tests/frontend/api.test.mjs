import assert from 'node:assert/strict'
import test from 'node:test'
import { api, setActiveMember } from '../../src/client/src/api.ts'

test('send the current cookbook membership on reads and writes, even when selecting the next one', async t => {
  setActiveMember('orchard')
  t.after(() => setActiveMember(undefined))
  const sent = []
  t.mock.method(globalThis, 'fetch', async (url, options) => {
    sent.push([url, options.headers['X-Cookbook-Member']])
    return new Response(null, { status: 204 })
  })
  await api.session()
  await api.recipes()
  await api.change('cakes', { action: 'save', version: 2 })
  await api.selectCookbook({ memberId: 'garden' })
  await api.logout()
  assert.deepEqual(sent, [
    ['/api/me', undefined],
    ['/api/recipes', 'orchard'],
    ['/api/recipes/cakes', 'orchard'],
    ['/api/me/cookbook', 'orchard'],
    ['/api/logout', undefined],
  ])
})

test('a recipe edit sends its observed version and the write header', async t => {
  const change = { action: 'save', version: 2, title: 'Skillet corn cakes' }
  t.mock.method(globalThis, 'fetch', async (url, options) => {
    assert.equal(url, '/api/recipes/cakes')
    assert.equal(options.method, 'PUT')
    assert.equal(options.headers['X-Cast-Iron-Cursive'], '1')
    assert.equal(options.headers['Content-Type'], 'application/json')
    assert.deepEqual(JSON.parse(options.body), change)
    return Response.json({ version: 3 })
  })
  assert.deepEqual(await api.change('cakes', change), { version: 3 })
})

test('a conflicting edit reports the server message to the caller', async t => {
  t.mock.method(globalThis, 'fetch', async () =>
    Response.json({ error: 'Reload the recipe before saving.' }, { status: 409 }))
  await assert.rejects(api.change('cakes', { action: 'save', version: 1 }), /Reload the recipe before saving/)
})
