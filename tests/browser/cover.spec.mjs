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

async function start(cwd, assembly, apiOrigin = '', cookbookHost = '') {
  const server = spawn('dotnet', [
    assembly,
    '--urls=http://127.0.0.1:0',
    '--Logging:LogLevel:Microsoft.Hosting.Lifetime=Information',
    '--ConnectionStrings:cookbook=',
    '--ApiOrigin=' + apiOrigin,
    '--CookbookHost=' + cookbookHost,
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

test('only the cookbook host serves the app and forwards requests', async ({ request }) => {
  const backend = await start(api, 'CastIronAndCursive.Web.dll')
  const { origin } = await start(frontend, 'CastIronAndCursive.Frontend.dll', backend.origin, 'app.example.com')
  const get = (host, path) => request.get(origin + path, { headers: { Host: host }, maxRedirects: 0 })
  for (const host of ['example.com', 'internal.example.com', 'other.example.com']) {
    for (const path of ['/', '/index.html']) {
      expect(await (await get(host, path)).text()).toBe(await readFile(resolve(frontend, 'wwwroot/beta.html'), 'utf8'))
    }
    for (const path of ['/client-config', '/api/me', '/auth/google', '/signin-google', '/auth/descope', '/auth/descope/callback']) {
      expect((await get(host, path)).status()).toBe(404)
    }
    expect(await (await get(host, '/health')).text()).toBe('Healthy')
    expect(await (await get(host, '/alive')).text()).toBe('Healthy')
  }
  const host = 'App.Example.com:443'
  const cover = await get(host, '/')
  expect(cover.headers()['x-robots-tag']).toContain('noindex')
  expect(await cover.text()).toBe(await readFile(resolve(frontend, 'wwwroot/index.html'), 'utf8'))
  expect(await (await get(host, '/client-config')).json()).toEqual({ hasApi: true })
  expect((await get(host, '/api/me')).status()).toBe(200)
})

test('the frontend proxies session requests to an independently published API', async ({ page, request }) => {
  const backend = await start(api, 'CastIronAndCursive.Web.dll')
  expect((await request.get(`${backend.origin}/`)).status()).toBe(404)
  expect(await (await request.get(`${backend.origin}/health`)).text()).toBe('Healthy')
  const { origin } = await start(frontend, 'CastIronAndCursive.Frontend.dll', backend.origin)
  const session = page.waitForResponse(`${origin}/api/me`)
  await page.goto(origin)
  expect(await (await session).json()).toEqual({
    member: null, familyName: null, googleEnabled: false, preview: false, descopeEnabled: false, pendingEmail: null, cookbooks: null,
  })
  expect((await request.post(`${origin}/api/preview/organizer`, { headers: { 'X-Cast-Iron-Cursive': '1' } })).status()).toBe(404)
  await expect(page.getByRole('alert')).toHaveCount(0)
})

for (const [layout, device] of [['desktop', 'Desktop Chrome'], ['mobile', 'Pixel 5']]) {
  test.describe(layout, () => {
    const { viewport, userAgent, isMobile, hasTouch, deviceScaleFactor } = devices[device]
    test.use({ viewport, userAgent, isMobile, hasTouch, deviceScaleFactor })

    test('public beta notice works without a session or scripts', async ({ page }, info) => {
      const { origin } = await start(frontend, 'CastIronAndCursive.Frontend.dll', '', 'app.example.com')
      const requests = []
      page.on('request', request => requests.push(request.resourceType()))
      await page.goto(origin)
      await expect(page.getByRole('heading', { level: 1 })).toHaveText('Cast Iron & Cursive')
      await expect(page.getByText(/under development/i)).toBeVisible()
      await expect(page.getByText(/internal beta/i)).toBeVisible()
      await expect(page.getByText(/invitation only/i)).toBeVisible()
      await expect(page.locator('button, a, form, script')).toHaveCount(0)
      await page.locator('img').evaluateAll(images => Promise.all(images.map(image => image.decode())))
      await page.evaluate(() => document.fonts.ready)
      expect(requests.filter(type => ['script', 'xhr', 'fetch'].includes(type))).toEqual([])
      for (const width of [viewport.width, 320]) {
        await page.setViewportSize({ width, height: viewport.height })
        expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
        await page.screenshot({ path: info.outputPath(`beta-${width}.png`), fullPage: true, scale: 'css' })
      }
    })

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
        await expect(main.getByRole('heading', { name: 'Recipes worth passing down.' })).toBeVisible()
        await expect(main.getByRole('figure', { name: "Mammaw Arlene's Peach Cobbler", exact: true })).toBeVisible()
        await expect(main.locator('img:visible')).toHaveCount(2)
        await main.locator('img').evaluateAll(images => Promise.all(images.map(image => image.decode())))
        await page.evaluate(() => document.fonts.ready)
        expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)

        const type = await page.evaluate(() => performance.getEntriesByType('navigation')[0].type)
        expect(type).toBe(action)
        navigation.push({ type, url: response.url(), status: response.status() })
        await page.screenshot({ path: info.outputPath(`${action}.png`), fullPage: true, scale: 'css' })
        await writeFile(info.outputPath(`${action}.aria.yml`), await main.ariaSnapshot())
      }

      const sample = page.getByRole('button', { name: 'View sample recipe' })
      await sample.click()
      const dialog = page.getByRole('dialog', { name: 'Skillet Cornbread' })
      await expect(dialog).toBeVisible()
      await expect(dialog.getByText('Recipe by Aunt June')).toBeVisible()
      await expect(dialog.getByText('Submitted by Sam')).toBeVisible()
      await expect(dialog.getByRole('listitem')).toHaveText([
        '1 cup cornmeal', '1 cup flour', '1 tbsp baking powder', '½ tsp salt',
        '1 cup milk', '1 egg', '¼ cup melted butter',
      ])
      await expect(dialog).toContainText('400°F')
      await expect(dialog).toContainText('20–25 minutes')
      expect(await dialog.evaluate(element => element.scrollWidth <= element.clientWidth)).toBe(true)
      await page.screenshot({ path: info.outputPath('sample.png'), scale: 'css' })
      await page.keyboard.press('Escape')
      await expect(sample).toBeFocused()
      await sample.click()
      await dialog.getByText(/June always saved/).scrollIntoViewIfNeeded()
      await expect(dialog.getByText(/June always saved/)).toBeInViewport()
      await dialog.getByRole('button', { name: 'Close sample recipe' }).click()
      await expect(dialog).toBeHidden()
      await page.getByRole('button', { name: 'FAQ' }).click()
      await expect(page.getByRole('region', { name: 'Frequently asked questions' })).toBeFocused()
      await page.getByText('Who can see my recipes?').click()
      await expect(page.getByText(/Your drafts are private/)).toBeVisible()

      await writeFile(info.outputPath('navigation.json'), JSON.stringify({
        device, viewport: page.viewportSize(), pid, health: await health.text(),
        indexSha256: createHash('sha256').update(index).digest('hex'), navigation,
      }, null, 2))
      expect(errors).toEqual([])
    })
  })
}
