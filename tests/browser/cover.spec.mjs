import { spawn } from 'node:child_process'
import { createHash } from 'node:crypto'
import { once } from 'node:events'
import { readFile, writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { createInterface } from 'node:readline'
import { devices, expect, test } from '@playwright/test'

const publish = resolve(import.meta.dirname, '../../artifacts/publish')
let server
let origin

test.beforeAll(async () => {
  server = spawn('dotnet', [
    'CastIronAndCursive.Web.dll',
    '--urls=http://127.0.0.1:0',
    '--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information',
  ], { cwd: publish, stdio: ['ignore', 'pipe', 'inherit'] })

  const output = createInterface({ input: server.stdout })
  origin = await new Promise((resolve, reject) => {
    server.once('error', reject)
    server.once('exit', code => reject(new Error(`Web exited during startup (${code})`)))
    output.on('line', line => {
      const match = line.match(/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/)
      if (match) resolve(match[1])
    })
  })
})

test.afterAll(async () => {
  if (server?.pid && server.exitCode === null && server.signalCode === null) {
    const exited = once(server, 'exit')
    server.kill()
    await exited
  }
})

for (const [layout, device] of [['desktop', 'Desktop Chrome'], ['mobile', 'Pixel 5']]) {
  test.describe(layout, () => {
    const { viewport, userAgent, isMobile, hasTouch, deviceScaleFactor } = devices[device]
    test.use({ viewport, userAgent, isMobile, hasTouch, deviceScaleFactor })

    test('the published cookbook cover survives reload', async ({ page, request }, info) => {
      const health = await request.get(`${origin}/health`)
      expect(health.status()).toBe(200)
      expect(await health.text()).toBe('Healthy')
      expect((await (await request.get(`${origin}/api/me`)).json()).preview).toBe(false)
      expect((await request.post(`${origin}/api/preview/organizer`, { headers: { 'X-Cast-Iron-Cursive': '1' } })).status()).toBe(404)

      const index = await readFile(resolve(publish, 'wwwroot/index.html'), 'utf8')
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
        device, viewport: page.viewportSize(), pid: server.pid, health: await health.text(),
        indexSha256: createHash('sha256').update(index).digest('hex'), navigation,
      }, null, 2))
      expect(errors).toEqual([])
    })
  })
}
