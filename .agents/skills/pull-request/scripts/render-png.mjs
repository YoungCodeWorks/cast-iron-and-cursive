import { readFile, writeFile } from 'node:fs/promises'
import { createRequire } from 'node:module'

const [source, destination] = process.argv.slice(2)
if (!source?.endsWith('.svg') || !destination?.endsWith('.png')) {
  throw new Error('Expected an input .svg path and a new output .png path')
}

const require = createRequire(new URL('../../../../tests/browser/package.json', import.meta.url))
const { chromium } = require('playwright')
const input = await readFile(source, 'base64')
const browser = await chromium.launch()
try {
  const page = await browser.newPage({ deviceScaleFactor: 2, offline: true })
  await page.setContent('<style>body{margin:0} img{display:block}</style><img alt="">')
  const image = page.locator('img')
  await image.evaluate(async (element, data) => {
    element.src = 'data:image/svg+xml;base64,' + data
    await element.decode()
  }, input)
  const png = await image.screenshot({ type: 'png' })
  await writeFile(destination, png, { flag: 'wx' })
} finally {
  await browser.close()
}
