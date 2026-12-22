import { spawn } from 'node:child_process'
import { createHash } from 'node:crypto'
import { once } from 'node:events'
import { readFile, writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { createInterface } from 'node:readline'
import { devices, expect, test } from '@playwright/test'

const frontend = resolve(import.meta.dirname, '../../artifacts/frontend')
const api = resolve(import.meta.dirname, '../../artifacts/api')
const servers = []

async function start(cwd, assembly, apiOrigin = '') {
  const server = spawn('dotnet', [
    assembly,
    '--urls=http://127.0.0.1:0',
    '--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information',
    '--ConnectionStrings:cookbook=',
    '--ApiOrigin=' + apiOrigin,
  ], { cwd, stdio: ['ignore', 'pipe', 'inherit'] })
  servers.push(server)

  const output = createInterface({ input: server.stdout })
  const origin = await new Promise((resolve, reject) => {
    server.once('error', reject)
    server.once('exit', code => reject(new Error(`${assembly} exited during startup (${code})`)))
    output.on('line', line => {
      const match = line.match(/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/)
      if (match) resolve(match[1])
    })
  })
  return { origin, pid: server.pid }
}

test.afterEach(async () => {
  for (const server of servers.splice(0).reverse()) {
    if (!server.pid || server.exitCode !== null || server.signalCode !== null) continue
    const exited = once(server, 'exit')
    server.kill()
    await exited
  }
})

test('the frontend proxies session requests to an independently published API', async ({ page, request }) => {
  const backend = await start(api, 'CastIronAndCursive.Web.dll')
  expect((await request.get(`${backend.origin}/`)).status()).toBe(404)
  expect(await (await request.get(`${backend.origin}/health`)).text()).toBe('Healthy')
  const { origin } = await start(frontend, 'CastIronAndCursive.Frontend.dll', backend.origin)
  const session = page.waitForResponse(`${origin}/api/me`)
  await page.goto(origin)
  expect(await (await session).json()).toEqual({ member: null, familyName: null, googleEnabled: false, preview: false })
  expect((await request.post(`${origin}/api/preview/organizer`, { headers: { 'X-Cast-Iron-Cursive': '1' } })).status()).toBe(404)
  await expect(page.getByRole('alert')).toHaveCount(0)
})

for (const [layout, device] of [['desktop', 'Desktop Chrome'], ['mobile', 'Pixel 5']]) {
  test.describe(layout, () => {
    const { viewport, userAgent, isMobile, hasTouch, deviceScaleFactor } = devices[device]
    test.use({ viewport, userAgent, isMobile, hasTouch, deviceScaleFactor })

    test('the published cookbook cover survives reload', async ({ page, request }, info) => {
      const { origin, pid } = await start(frontend, 'CastIronAndCursive.Frontend.dll')
      const health = await request.get(`${origin}/health`)
      expect(health.status()).toBe(200)
      expect(await health.text()).toBe('Healthy')
      expect((await request.get(`${origin}/api/me`)).status()).toBe(404)

      const index = await readFile(resolve(frontend, 'wwwroot/index.html'), 'utf8')
      const errors = []
      const navigation = []
      page.on('pageerror', error => errors.push(error.message))
      page.on('response', response => {
        if (response.status() >= 400) errors.push(`${response.status()} ${response.url()}`)
      })

      for (const action of ['navigate', 'reload']) {
        const response = action === 'navigate' ? await page.goto(origin) : await page.reload()
        expect(response.status()).toBe(200)
        expect(await response.text()).toBe(index)
        await expect(page).toHaveURL(`${origin}/`)
        await expect(page).toHaveTitle('Cast Iron & Cursive')

        const main = page.getByRole('main')
        await expect(main.getByRole('heading', { level: 1, name: 'Cast Iron & Cursive', exact: true })).toBeVisible()
        await expect(main.getByText('Family cookbook', { exact: true })).toBeVisible()
        await expect(main.getByText('Recipes worth passing down', { exact: true })).toBeVisible()
        await expect(main.locator('img')).toHaveCount(2)
        await main.locator('img').evaluateAll(images => Promise.all(images.map(image => image.decode())))
        await page.evaluate(() => document.fonts.ready)
        expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)

        const type = await page.evaluate(() => performance.getEntriesByType('navigation')[0].type)
        expect(type).toBe(action)
        navigation.push({ type, url: response.url(), status: response.status() })
        await page.screenshot({ path: info.outputPath(`${action}.png`), fullPage: true })
        await writeFile(info.outputPath(`${action}.aria.yml`), await main.ariaSnapshot())
      }

      await writeFile(info.outputPath('navigation.json'), JSON.stringify({
        device, viewport: page.viewportSize(), pid, health: await health.text(),
        indexSha256: createHash('sha256').update(index).digest('hex'), navigation,
      }, null, 2))
      expect(errors).toEqual([])
    })
  })
}
