import assert from 'node:assert/strict'
import { spawn } from 'node:child_process'
import { once } from 'node:events'
import { readFile } from 'node:fs/promises'
import { createInterface } from 'node:readline'
import test from 'node:test'
import { api } from '../../src/client/src/api.ts'

test('the published frontend serves the built client without an API', { timeout: 30000 }, async t => {
  const cwd = new URL('../../artifacts/frontend/', import.meta.url)
  const host = spawn('dotnet', [
    'CastIronAndCursive.Frontend.dll', '--urls=http://127.0.0.1:0', '--ApiOrigin=',
    '--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information',
  ], { cwd, stdio: ['ignore', 'pipe', 'inherit'], signal: t.signal })
  t.after(async () => {
    if (host.exitCode !== null || host.signalCode !== null) return
    const exited = once(host, 'exit')
    host.kill()
    await exited
  })
  const lines = createInterface({ input: host.stdout })
  const origin = await new Promise((resolve, reject) => {
    host.once('error', reject)
    host.once('exit', code => reject(new Error(`Frontend exited during startup (${code})`)))
    lines.on('line', line => {
      const match = line.match(/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/)
      if (match) resolve(match[1])
    })
  })
  const fetchFromHost = fetch
  t.mock.method(globalThis, 'fetch', (url, options) => fetchFromHost(new URL(url, origin), options))
  assert.deepEqual(await api.config(), { hasApi: false })
  assert.equal((await fetch('/api/me')).status, 404)
  const index = await readFile(new URL('wwwroot/index.html', cwd), 'utf8')
  assert.equal(await (await fetch('/')).text(), index)
  const assets = [...index.matchAll(/(?:href|src)="(\/assets\/[^"]+)"/g)]
  assert.ok(assets.length > 0)
  for (const [, path] of assets) assert.equal((await fetch(path)).status, 200, path)
})
