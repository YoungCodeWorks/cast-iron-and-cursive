import { chromium, devices, expect, test, webkit } from '@playwright/test'
import { writeFile } from 'node:fs/promises'

const origin = process.env.CAST_IRON_AND_CURSIVE_ORIGIN
const provider = process.env.CAST_IRON_AND_CURSIVE_PROVIDER
const button = (page, name) => page.getByRole('button', { name, exact: true })
const field = (page, name) => page.getByRole('textbox', { name, exact: true })
const click = (page, name) => button(page, name).click()

async function proof(page, info, name) {
  await expect(page.getByRole('heading', { level: 1, name: 'Cast Iron & Cursive', exact: true })).toBeVisible()
  await page.evaluate(() => document.fonts.ready)
  await page.locator('img').evaluateAll(images => Promise.all(images.map(image => image.decode())))
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  await page.screenshot({ path: info.outputPath(name + '.png'), fullPage: true, scale: 'css' })
  await writeFile(info.outputPath(name + '.aria.yml'), await page.getByRole('main').ariaSnapshot())
}

for (const [engine, phone] of [[chromium, 'Pixel 5'], [webkit, 'iPhone 13']]) {
  test(phone + ' family submission and review', async ({ browser }, info) => {
    test.setTimeout(60000)
    const mobile = await engine.launch()
    const organizer = await browser.newPage()
    const author = await mobile.newPage(devices[phone])
    const reader = await browser.newPage()
    const title = phone === 'Pixel 5'
      ? 'Sunday Peach Cobbler with Buttermilk Biscuits and Wildflower Honey'
      : 'Buttermilk biscuits'
    const ingredients = '1 1/2 c flour\n½ tsp salt\n1 tbsp sugar'
    const errors = []

    for (const page of [organizer, author, reader]) {
      page.on('pageerror', error => errors.push(error.message))
      await page.route('**/*', route => {
        const url = new URL(route.request().url())
        return [new URL(origin).origin, provider].includes(url.origin) ? route.continue() : route.abort()
      })
    }

    async function invite(page, name) {
      await click(organizer, 'Members')
      await field(organizer, 'Name').fill(name)
      await click(organizer, 'Create invitation')
      const url = await field(organizer, 'Invitation link').inputValue()
      await page.goto(url)
      await page.reload()
      await expect(button(page, 'Accept invitation')).toBeVisible()
      if (page === author) await proof(page, info, 'invitation')
      await click(page, 'Accept invitation')
      await expect(button(page, 'Add recipe')).toBeVisible()
      expect(new URL(page.url()).hash).toBe('')
      await expect(button(page, 'Review')).toHaveCount(0)
    }

    try {
      await organizer.goto(origin)
      await expect(organizer.getByRole('link', { name: 'Sign in with Google' })).toBeVisible()
      await proof(organizer, info, 'sign-in')
      await organizer.getByRole('link', { name: 'Sign in with Google' }).click()
      await click(organizer, 'Members')
      await expect(organizer.getByText('Family directory')).toBeVisible()
      await proof(organizer, info, 'members')
      await invite(reader, 'Cousin C')
      await invite(author, 'Cousin B')
      await click(author, 'Add recipe')
      await expect(field(author, 'Recipe by')).toHaveValue('Cousin B')
      for (const [name, value] of Object.entries({
        Title: title, 'Recipe by': 'Aunt A', Ingredients: ingredients, Directions: 'Mix gently.\nBake 350 till done.',
        Section: phone === 'Pixel 5' ? 'Desserts' : 'Breads', Yield: '8 biscuits', 'Family story': 'We made these together on Sundays.',
      })) await field(author, name).fill(value)
      await proof(author, info, 'entry')
      await click(author, 'Save draft')
      await expect(button(author, title)).toContainText('Draft')
      await proof(author, info, 'my-recipes')
      await author.reload()
      await click(author, 'My recipes')
      await click(author, title)
      await expect(field(author, 'Ingredients')).toHaveValue(ingredients)
      await click(author, 'Submit for review')
      await expect(button(author, title)).toContainText('Pending')
      await reader.reload()
      await expect(reader.getByRole('heading', { name: 'Cookbook', exact: true })).toBeVisible()
      await expect(button(reader, title)).toHaveCount(0)
      await expect(reader.getByRole('heading', { name: title, exact: true })).toHaveCount(0)

      await click(organizer, 'Review')
      await expect(field(organizer, 'Title')).toHaveValue(title)
      await expect(field(organizer, 'Ingredients')).toHaveValue(ingredients)
      await proof(organizer, info, 'review')
      await expect.poll(() => field(organizer, 'Title').evaluate(el => el.scrollHeight <= el.clientHeight + 1)).toBe(true)
      await field(organizer, 'Directions').fill('Mix gently.\nBake at 350 till done.')
      await click(organizer, 'Approve')
      await expect(organizer.getByText('Recipe approved.')).toBeVisible()

      await reader.reload()
      await expect(button(reader, title)).toBeVisible()
      if (phone === 'Pixel 5') await expect(reader.getByRole('heading', { name: title, exact: true })).toBeVisible()
      await proof(reader, info, 'cookbook')
      await click(reader, title)
      await expect(reader.getByText('Submitted by Cousin B')).toBeVisible()
      await expect(reader.getByText('Recipe by Aunt A')).toBeVisible()
      await expect(reader.getByText('Bake at 350 till done.', { exact: false })).toBeVisible()
      await click(author, 'Cookbook')
      await expect(button(author, title)).toBeVisible()
      await proof(author, info, 'mobile-cookbook')
      await click(author, title)
      await expect(author.getByText('½ tsp salt', { exact: false })).toBeVisible()
      await proof(author, info, 'approved')
      await click(author, 'Back to recipes')
      await click(author, 'Cast Iron & Cursive')
      await click(author, 'Open cookbook')
      await expect(button(author, title)).toBeVisible()

      await click(author, 'My recipes')
      await click(author, title)
      await field(author, 'Ingredients').fill(ingredients.replace('½', '¼'))
      await click(author, 'Submit for review')
      await expect(button(author, title)).toContainText('Pending')
      await reader.reload()
      await click(reader, title)
      await expect(reader.getByText('½ tsp salt', { exact: false })).toBeVisible()
      await click(organizer, 'Review')
      await expect(field(organizer, 'Ingredients')).toHaveValue(ingredients.replace('½', '¼'))
      await click(organizer, 'Approve')
      await expect(organizer.getByText('Recipe approved.')).toBeVisible()
      await reader.reload()
      await click(reader, title)
      await expect(reader.getByText('¼ tsp salt', { exact: false })).toBeVisible()
      await proof(reader, info, 'revised')
      expect(errors).toEqual([])
    } finally {
      await mobile.close()
      await organizer.close()
      await reader.close()
    }
  })
}
