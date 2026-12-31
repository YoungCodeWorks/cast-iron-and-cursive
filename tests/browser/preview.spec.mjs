import { chromium, devices, expect, test, webkit } from '@playwright/test'
import { launch } from './launch.mjs'

const origin = process.env.CAST_IRON_AND_CURSIVE_ORIGIN
const cobbler = 'Summer Peach Cobbler'

test.describe.configure({ mode: 'parallel' })

for (const [engine, device] of [[chromium, 'Desktop Chrome'], [chromium, 'Pixel 5'], [webkit, 'iPhone 13']]) {
  test(device + ' local recipe box', async ({ connectOptions }, info) => {
    const browser = await launch(engine, connectOptions)
    const page = await browser.newPage(devices[device])
    const button = name => page.getByRole('button', { name, exact: true })
    const errors = []
    page.on('pageerror', e => errors.push(e.message))

    async function enterSample(role) {
      const response = await page.request.post(new URL('/api/preview/' + role, origin).href, {
        headers: { 'X-Cast-Iron-Cursive': '1' }
      })
      expect(response.status()).toBe(204)
      await page.reload()
    }

    async function capture(view) {
      await page.evaluate(() => document.fonts.ready)
      await page.locator('img').evaluateAll(images => Promise.all(images.map(image => image.decode())))
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
      await page.screenshot({ path: info.outputPath(view + '.png'), fullPage: true, scale: 'css' })
    }

    try {
      // WebKit may require Option-Tab for buttons depending on macOS keyboard settings.
      let tab = 'Tab'
      if (engine === webkit) {
        await page.setContent('<button>Check keyboard navigation</button>')
        await page.keyboard.press('Tab')
        if (!await page.locator('button:focus').count()) tab = 'Alt+Tab'
      }
      await Promise.all([page.waitForResponse('**/api/me'), page.goto(origin)])
      await expect(button('View sample recipe')).toBeVisible()
      await expect(page.getByRole('button', { name: /Enter as (organizer|contributor)/ })).toHaveCount(0)
      await capture('cover')
      for (const label of ['How it works', 'FAQ', 'View sample recipe']) {
        await page.keyboard.press(tab)
        await expect(button(label)).toBeFocused()
      }
      await expect(button('View sample recipe')).toHaveCSS('outline-style', 'solid')
      await enterSample('organizer')
      await expect(button(cobbler)).toBeVisible()
      await page.reload()
      await expect(button(cobbler)).toBeVisible()
      await capture('cookbook')
      if (device === 'Pixel 5') {
        await button('Cast Iron & Cursive').press('Tab')
        await expect(button('Add recipe')).toBeFocused()
        await page.keyboard.press('Tab')
        await expect(page.getByRole('button', { name: /Account for/ })).toBeFocused()
        await page.keyboard.press('Tab')
        await expect(button('Cookbook')).toBeFocused()
      }
      await button('Cast Iron & Cursive').click()
      await button('Open cookbook').click()
      await expect(button(cobbler)).toBeVisible()
      const search = page.getByRole('searchbox', { name: 'Search recipes' })
      const searchTop = () => search.evaluate(input => input.getBoundingClientRect().top + window.scrollY)
      const initialTop = await searchTop()
      await button('Breads').click()
      await expect(button('Skillet Cornbread')).toBeVisible()
      await expect(page.getByRole('heading', { name: cobbler })).toBeVisible()
      await expect(button(cobbler)).toHaveCount(0)
      await search.fill('cornmeal')
      await button('Skillet Cornbread').press('Enter')
      await expect(button('Back to recipes')).toBeFocused()
      await page.keyboard.press('Enter')
      await expect(button('Skillet Cornbread')).toBeFocused()
      await expect(button('Breads')).toHaveAttribute('aria-pressed', 'true')
      await expect(search).toHaveValue('cornmeal')
      await search.fill('Nell')
      await expect(page.getByText('No recipes match your search.')).toBeVisible()
      expect(Math.abs(await searchTop() - initialTop)).toBeLessThan(1)
      await expect(search).toBeFocused()
      await button('Show all recipes').click()
      await expect(search).toHaveValue('')
      await expect(button('All')).toHaveAttribute('aria-pressed', 'true')
      await search.fill('nell')
      await expect(button(cobbler)).toBeVisible()
      await expect(button('Skillet Cornbread')).toHaveCount(0)
      await search.clear()
      await button('All').click()
      if (device === 'Desktop Chrome') {
        await page.evaluate(() => { document.documentElement.style.zoom = '200%' })
        await capture('zoom-cookbook')
        const account = await page.getByRole('button', { name: /Account for/ }).boundingBox()
        const nav = await page.getByRole('navigation').boundingBox()
        expect(account.y + account.height).toBeLessThanOrEqual(nav.y)
        await page.evaluate(() => { document.documentElement.style.zoom = '' })
        await page.setViewportSize({ width: 320, height: 640 })
        await capture('narrow-cookbook')
        const avatar = await page.getByRole('button', { name: /Account for/ }).boundingBox()
        const add = await button('Add recipe').boundingBox()
        expect(avatar.y).toBeLessThan(add.y + add.height)
        await page.setViewportSize(devices[device].viewport)
      }
      await button('View recipe').click()
      await expect(page.getByText('Recipe by Nell')).toBeVisible()
      await expect(page.getByText('Submitted by Sam')).toBeVisible()
      await expect(page.getByText(/¾ cup milk/)).toBeVisible()
      await capture('cobbler')
      await button('Back to recipes').click()
      await expect(button('View recipe')).toBeFocused()
      await button('Review').click()
      await expect(page.getByLabel('Ingredients')).toHaveValue(/1 1\/2 cups cold water/)
      await page.getByRole('button', { name: /Account for/ }).click()
      await button('Sign out').click()
      await expect(button('View sample recipe')).toBeVisible()
      await enterSample('contributor')
      await button('My recipes').click()
      await expect(button('Honey Peach Lemonade')).toContainText('Pending')
      await capture('my-recipes')
      await expect(button('Review')).toHaveCount(0)
      await expect(button('Members')).toHaveCount(0)
      await page.route('**/api/recipes', route => route.fulfill({ json: { published: [], mine: [], pending: [] } }))
      await button('Cookbook').click()
      await expect(page.getByText('Approved recipes will appear here.')).toBeVisible()
      await expect(page.getByRole('region', { name: 'Featured recipe' })).toHaveCount(0)
      await capture('empty-cookbook')
      expect(errors).toEqual([])
    } finally {
      await browser.close()
    }
  })
}
