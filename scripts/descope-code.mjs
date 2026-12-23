import { readFile } from 'node:fs/promises'
import { DescopeError, managementApi } from './descope-management.mjs'

const [name = 'june', ...extra] = process.argv.slice(2)
if (!['june', 'nell', 'sam'].includes(name) || extra.length) {
  console.error('Usage: node scripts/descope-code.mjs [june|nell|sam]')
  process.exit(1)
}
if (!process.stdout.isTTY) {
  console.error('Run in a private interactive terminal. Do not redirect verification codes.')
  process.exit(1)
}

try {
  const projectId = process.env.DESCOPE_PROJECT_ID || await readFile(
    new URL('../artifacts/descope-callback.json', import.meta.url), 'utf8',
  ).then(text => JSON.parse(text).projectId).catch(() => undefined)
  const api = managementApi(projectId)
  console.log(name + '@example.test', await api.testCode(name))
} catch (error) {
  console.error(error instanceof DescopeError ? error.message : 'Could not reach the Descope test-user API.')
  process.exitCode = 1
}
