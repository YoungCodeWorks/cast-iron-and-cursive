import { chromium, devices, expect, test, webkit } from '@playwright/test'
import { writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { launch } from './launch.mjs'

const origin = process.env.CAST_IRON_AND_CURSIVE_ORIGIN
const provider = process.env.CAST_IRON_AND_CURSIVE_PROVIDER
const button = (page, name) => page.getByRole('button', { name, exact: true })
const field = (page, name) => page.getByRole('textbox', { name, exact: true })
const click = (page, name) => button(page, name).click()

async function card(page, name, lines) {
  const image = await page.evaluate(async text => {
    await document.fonts.load('500 52px Caveat')
    const canvas = document.createElement('canvas')
    canvas.width = 1000
    canvas.height = 600
    const ctx = canvas.getContext('2d')
    ctx.fillStyle = '#fff9db'
    ctx.fillRect(0, 0, 1000, 600)
    ctx.fillStyle = '#b94838'
    ctx.fillRect(0, 132, 1000, 4)
    ctx.fillRect(0, 140, 1000, 2)
    ctx.fillStyle = '#99b7be'
    for (let y = 242; y < 600; y += 96) ctx.fillRect(0, y, 1000, 2)
    text.forEach((line, i) => {
      ctx.fillStyle = i ? '#23475e' : '#993a2c'
      ctx.font = i ? '500 58px Caveat' : '500 72px Caveat'
      ctx.fillText(line, 62, i ? 136 + i * 96 : 98)
    })
    return canvas.toDataURL('image/png').split(',')[1]
  }, lines)
  return { name, mimeType: 'image/png', buffer: Buffer.from(image, 'base64') }
}

async function proof(page, info, name) {
  await expect(page.getByRole('heading', { level: 1, name: 'Cast Iron & Cursive', exact: true })).toBeVisible()
  await page.evaluate(() => document.fonts.ready)
  await page.locator('img').evaluateAll(images => Promise.all(images.map(image => image.decode())))
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
  const modal = await page.getByRole('dialog').isVisible()
  await page.screenshot({ path: info.outputPath(name + '.png'), fullPage: !modal, scale: 'css' })
  await writeFile(info.outputPath(name + '.aria.yml'), await page.getByRole('main').ariaSnapshot())
}

for (const [engine, phone] of [[chromium, 'Pixel 5'], [webkit, 'iPhone 13']]) {
  test(phone + ' contributor access', async ({ browser, connectOptions }, info) => {
    const mobile = engine === chromium ? browser : await launch(engine, connectOptions)
    const organizer = await mobile.newPage(devices[phone])
    const guest = await browser.newPage()
    const name = 'June ' + phone
    async function acceptLink(url) {
      const response = guest.waitForResponse(r => new URL(r.url()).pathname === '/api/accept')
      await guest.goto(url)
      await click(guest, 'Accept invitation')
      expect((await response).status()).toBe(200)
      await expect(button(guest, 'Add recipe')).toBeVisible()
    }
    const entry = organizer.getByRole('listitem').filter({ has: organizer.getByText(name, { exact: true }) })
    const dialog = organizer.getByRole('dialog')
    try {
      await organizer.goto(origin)
      await organizer.getByRole('link', { name: 'Sign in with email' }).click()
      await click(organizer, 'Members')
      await field(organizer, 'Name').fill(name)
      await click(organizer, 'Create invitation')
      const url = await field(organizer, 'Invitation link').inputValue()
      await expect(entry).toContainText('pending')
      await acceptLink(url)
      await click(guest, 'Account for ' + name)
      await expect(guest.getByText(/Link your email to sign in/)).toBeVisible()
      await expect(guest.getByRole('link', { name: 'Link email' })).toBeVisible()
      await click(guest, 'Add recipe')
      await field(guest, 'Title').fill('Unsaved title')
      await click(guest, 'Account for ' + name)
      await expect(guest.getByText('Save your draft before linking your email.')).toBeVisible()
      await expect(guest.getByRole('link', { name: 'Link email' })).toHaveCount(0)
      await click(guest, 'Account for ' + name)
      await click(organizer, 'Members')
      await expect(entry).toContainText('active')
      await button(entry, 'Remove access').tap()
      await expect(dialog).toContainText(name)
      await expect(button(dialog, 'Cancel')).toBeFocused()
      await organizer.keyboard.press('Escape')
      await expect(dialog).toHaveCount(0)
      await button(entry, 'Remove access').tap()
      await organizer.setViewportSize({ width: 320, height: 640 })
      await expect(dialog).toBeVisible()
      await proof(organizer, info, 'remove')
      await button(dialog, 'Remove access').tap()
      await expect(entry).toContainText('removed')
      await expect(button(entry, 'Replace link')).toHaveCount(0)
      await click(guest, 'Save draft')
      await expect(guest.getByRole('link', { name: 'Sign in with email' })).toBeVisible()
      await expect(field(guest, 'Title')).toHaveCount(0)
      await button(entry, 'Invite back').tap()
      await expect(button(dialog, 'Create new link')).toBeDisabled()
      await dialog.getByRole('checkbox').check()
      await proof(organizer, info, 'restore')
      await button(dialog, 'Create new link').tap()
      const fresh = await field(organizer, 'Invitation link').inputValue()
      await expect(entry).toContainText('pending')
      await acceptLink(fresh)
    } finally {
      await guest.close()
      await organizer.close()
      if (mobile !== browser) await mobile.close()
    }
  })

  test(phone + ' family submission and review', async ({ browser, connectOptions }, info) => {
    test.setTimeout(60000)
    const mobile = engine === chromium ? browser : await launch(engine, connectOptions)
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
      await click(page, 'How it works')
      await expect(page.getByRole('region', { name: 'How it works' })).toBeFocused()
      expect(await page.evaluate(() => location.hash.startsWith('#invite='))).toBe(true)
      await page.evaluate(() => window.scrollTo(0, 0))
      if (page === author) {
        await expect(page.getByText(/Join as a guest on this device/)).toBeVisible()
        await proof(page, info, 'invitation')
      }
      await click(page, 'Accept invitation')
      await expect(button(page, 'Add recipe')).toBeVisible()
      expect(new URL(page.url()).hash).toBe('')
      await expect(button(page, 'Review')).toHaveCount(0)
    }

    try {
      await organizer.goto(origin)
      await expect(organizer.getByRole('link', { name: 'Sign in with email' })).toBeVisible()
      await proof(organizer, info, 'sign-in')
      await organizer.getByRole('link', { name: 'Sign in with email' }).click()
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
      const heading = phone === 'Pixel 5' ? 'Peach cobbler biscuits' : title
      const front = await card(author, 'front.png', [heading, ...ingredients.split('\n'), '— Aunt A'])
      const back = await card(author, 'back.png', [heading + '   ·   back', 'mix everthing gently.', 'bake 350 till done'])
      let attempts = 0
      await author.route('**/uploads/**', async route => {
        if (++attempts !== 2) return route.continue()
        if (engine === chromium) {
          const result = await route.fetch()
          expect(result.ok()).toBe(true)
        }
        await route.abort()
      })
      const picker = author.waitForEvent('filechooser')
      await click(author, 'Choose photos')
      await (await picker).setFiles([back, front])
      await expect(author.getByRole('alert')).toContainText('1 awaiting confirmation', { timeout: 15000 })
      await expect(button(author, 'Submit for review')).toBeDisabled()
      await expect(button(author, 'Save draft')).toBeDisabled()
      const navigation = author.waitForEvent('dialog').then(dialog => dialog.dismiss())
      await Promise.all([navigation, click(author, 'Cookbook')])
      await expect(author.getByRole('combobox')).toHaveCount(1)
      await proof(author, info, 'retry')
      await author.getByRole('region', { name: 'Recipe photos' }).screenshot({ path: info.outputPath('interruption.png'), scale: 'css' })
      await click(author, 'Retry upload')
      await expect(author.getByRole('combobox')).toHaveCount(2)
      expect(attempts).toBe(3)
      await author.reload()
      await click(author, 'My recipes')
      await click(author, title)
      await expect(author.getByRole('combobox')).toHaveCount(2)
      await click(author, 'Move photo 2 up')
      const camera = author.waitForEvent('filechooser')
      await click(author, 'Take photo')
      const capture = await camera
      expect(await capture.element().getAttribute('capture')).toBe('environment')
      await capture.setFiles(resolve(import.meta.dirname, '../../src/client/src/artwork/biscuits.webp'))
      await expect(author.getByRole('status')).toHaveText('Photos saved to your draft.')
      await expect(author.getByRole('combobox')).toHaveCount(3)
      await author.getByRole('combobox').nth(2).selectOption('dish')
      await field(author, 'Caption').nth(2).fill('Still warm from the oven')
      await proof(author, info, 'entry')
      await author.getByRole('region', { name: 'Recipe photos' }).screenshot({ path: info.outputPath('photos.png'), scale: 'css' })
      await click(author, 'Save draft')
      await expect(button(author, title)).toContainText('Draft')
      await proof(author, info, 'my-recipes')
      const subject = engine === chromium ? 'pixel' : 'iphone'
      await author.context().addCookies([{
        url: provider + '/authorize', name: 'test-identity', value: subject, sameSite: 'Lax',
      }])
      await click(author, 'Account for Cousin B')
      await author.getByRole('link', { name: 'Link email' }).click()
      await expect(author.getByText(subject + '@example.test', { exact: true })).toBeVisible()
      await expect(button(author, 'Confirm email')).toBeVisible()
      await expect(author.getByText('Local preview')).toHaveCount(0)
      await proof(author, info, 'link-email')
      await click(author, 'Confirm email')
      await click(author, 'Account for Cousin B')
      await expect(author.getByRole('link', { name: 'Link email' })).toHaveCount(0)
      await click(author, 'Sign out')
      await author.getByRole('link', { name: 'Sign in with email' }).click()
      await click(author, 'My recipes')
      await click(author, title)
      await expect(field(author, 'Ingredients')).toHaveValue(ingredients)
      await expect(author.getByRole('combobox').nth(2)).toHaveValue('dish')
      await expect(field(author, 'Caption').nth(2)).toHaveValue('Still warm from the oven')
      await click(author, 'Submit for review')
      await expect(button(author, title)).toContainText('Pending')
      await reader.reload()
      await expect(reader.getByRole('heading', { name: 'Cookbook', exact: true })).toBeVisible()
      await expect(button(reader, title)).toHaveCount(0)
      await expect(reader.getByRole('heading', { name: title, exact: true })).toHaveCount(0)

      await click(organizer, 'Review')
      await expect(field(organizer, 'Title')).toHaveValue(title)
      await expect(field(organizer, 'Ingredients')).toHaveValue(ingredients)
      const original = organizer.getByRole('link', { name: 'Open original', exact: false }).first()
      async function compare(source) {
        const response = await organizer.request.get(new URL(await original.getAttribute('href'), origin).href)
        expect(await response.body()).toEqual(source.buffer)
      }
      await compare(front)
      await proof(organizer, info, 'review')
      await organizer.screenshot({ path: info.outputPath('comparison.png'), scale: 'css' })
      await click(organizer, 'Next photo')
      await compare(back)
      await proof(organizer, info, 'review-back')
      await expect.poll(() => field(organizer, 'Title').evaluate(el => el.scrollHeight <= el.clientHeight + 1)).toBe(true)
      await field(organizer, 'Directions').fill('Mix gently.\nBake at 350 till done.')
      await click(organizer, 'Approve')
      await expect(organizer.getByText('Recipe approved.')).toBeVisible()

      await reader.reload()
      await expect(button(reader, title)).toBeVisible()
      const feature = reader.getByRole('region', { name: 'Featured recipe' })
      await expect(feature.getByRole('heading', { name: title, exact: true })).toBeVisible()
      await expect(feature.getByText('Recipe by Aunt A')).toBeVisible()
      await expect(feature.getByRole('img', { name: 'Still warm from the oven' })).toBeVisible()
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
      await expect(author.getByText('1 of 3')).toBeVisible()
      await proof(author, info, 'approved')
      await click(author, 'Next photo')
      await click(author, 'Next photo')
      await expect(author.getByText('Still warm from the oven')).toBeVisible()
      await click(author, 'Back to recipes')
      await click(author, 'Cast Iron & Cursive')
      await click(author, 'Open cookbook')
      await expect(button(author, title)).toBeVisible()

      await click(author, 'My recipes')
      await click(author, title)
      await field(author, 'Ingredients').fill(ingredients.replace('½', '¼'))
      await author.getByRole('combobox').nth(2).selectOption('family')
      await field(author, 'Caption').nth(2).fill('Sunday breakfast with Aunt A')
      await click(author, 'Submit for review')
      await expect(button(author, title)).toContainText('Pending')
      await reader.reload()
      await click(reader, title)
      await expect(reader.getByText('½ tsp salt', { exact: false })).toBeVisible()
      await click(reader, 'Next photo')
      await click(reader, 'Next photo')
      await expect(reader.getByText('Still warm from the oven')).toBeVisible()
      await click(organizer, 'Review')
      await expect(field(organizer, 'Ingredients')).toHaveValue(ingredients.replace('½', '¼'))
      await click(organizer, 'Approve')
      await expect(organizer.getByText('Recipe approved.')).toBeVisible()
      await reader.reload()
      await click(reader, title)
      await expect(reader.getByText('¼ tsp salt', { exact: false })).toBeVisible()
      await click(reader, 'Next photo')
      await click(reader, 'Next photo')
      await expect(reader.getByText('Sunday breakfast with Aunt A')).toBeVisible()
      await expect(reader.getByRole('heading', { name: 'Family photo' })).toBeVisible()
      await proof(reader, info, 'revised')
      await click(author, 'Add recipe')
      const unclear = await card(author, 'smudged.png', ['Corn cakes', '1 / ? cup cornmeal', 'fry till golden'])
      const choose = author.waitForEvent('filechooser')
      await click(author, 'Choose photos')
      await (await choose).setFiles(unclear)
      await expect(author.getByRole('status')).toHaveText('Photos saved to your draft.')
      await field(author, 'Title').fill('Corn cakes')
      await click(author, 'Submit for review')
      await expect(button(author, 'Corn cakes')).toContainText('Pending')
      await click(organizer, 'Review')
      await compare(unclear)
      await expect(field(organizer, 'Ingredients')).toHaveValue('')
      await expect(field(organizer, 'Directions')).toHaveValue('')
      await click(organizer, 'Approve')
      await expect(field(organizer, 'Ingredients')).toBeFocused()
      await field(organizer, 'Reason').fill('How much cornmeal? The denominator is unclear.')
      await proof(organizer, info, 'clarification')
      await click(organizer, 'Return')
      await expect(organizer.getByText('Returned to the contributor.')).toBeVisible()
      await author.reload()
      await click(author, 'My recipes')
      await click(author, 'Corn cakes')
      await expect(author.getByText('How much cornmeal? The denominator is unclear.')).toBeVisible()
      await expect(author.getByRole('combobox')).toHaveCount(1)

      await click(author, 'Add recipe')
      await field(author, 'Title').fill('Keep just the front')
      let uploads = 0
      let skips = 0
      await author.route('**/uploads/**', async route => {
        if (route.request().method() === 'DELETE') {
          if (++skips > 1) return route.continue()
          expect((await route.fetch()).ok()).toBe(true)
        } else {
          if (++uploads !== 2) return route.continue()
          if (engine === chromium) expect((await route.fetch()).ok()).toBe(true)
        }
        await route.abort()
      })
      await author.locator('input[multiple]').setInputFiles([front, back])
      await expect(button(author, 'Skip this photo')).toBeVisible()
      await field(author, 'Caption').fill('Front page')
      await click(author, 'Skip this photo')
      await expect(button(author, 'Retry skip')).toBeVisible()
      await expect(button(author, 'Submit for review')).toBeDisabled()
      await click(author, 'Retry skip')
      await expect(button(author, 'Submit for review')).toBeEnabled()
      await expect(author.getByRole('combobox')).toHaveCount(1)
      await expect(field(author, 'Caption')).toHaveValue('Front page')
      await click(author, 'Submit for review')
      await expect(button(author, 'Keep just the front')).toContainText('Pending')
      await click(organizer, 'Review')
      await compare(front)
      await expect(organizer.getByText('1 of 1')).toBeVisible()
      await expect(organizer.getByText('Front page')).toBeVisible()
      await field(organizer, 'Reason').fill('Please confirm the directions.')
      await click(organizer, 'Return')
      await expect(organizer.getByText('Returned to the contributor.')).toBeVisible()
      expect(errors).toEqual([])
    } finally {
      await author.close()
      if (mobile !== browser) await mobile.close()
      await organizer.close()
      await reader.close()
    }
  })
}
