import { mkdir, readFile, writeFile } from 'node:fs/promises'
import { connect } from 'node:net'
import { DescopeError, managementApi } from './descope-management.mjs'

const callbackPath = '/auth/descope/callback'
const stateFile = new URL('../artifacts/descope-callback.json', import.meta.url)

export async function previewClient(origin, request = fetch) {
  if (!/^http:\/\/localhost:[1-9]\d{0,4}\/?$/.test(origin)) throw new Error()
  const web = new URL(origin)
  if (!web.port) throw new Error()
  const options = { redirect: 'manual', signal: AbortSignal.timeout(15000) }
  const session = await request(new URL('/api/me', web), options)
  if (!session.ok) throw new Error()
  const { preview, descopeEnabled } = await session.json()
  if (!preview || !descopeEnabled) return

  const response = await request(new URL('/auth/descope', web), options)
  if (response.status !== 302) throw new Error()
  const auth = new URL(response.headers.get('location'))
  const callback = web.origin + callbackPath
  const projectId = auth.pathname.match(/^\/oauth2\/v1\/(P\w+)\/authorize$/)?.[1]
  const clientId = auth.searchParams.get('client_id')
  if (auth.origin !== 'https://api.descope.com' || !projectId || !clientId ||
      auth.searchParams.get('redirect_uri') !== callback) throw new Error()
  return { projectId, clientId, callback }
}

function stopped(url) {
  return new Promise(resolve => {
    const socket = connect({ host: 'localhost', port: Number(new URL(url).port) })
    function finish(closed) {
      socket.destroy()
      resolve(closed)
    }
    socket.setTimeout(1000, () => finish(false))
    socket.once('connect', () => finish(false))
    socket.once('error', error => finish(error.code === 'ECONNREFUSED'))
  })
}

export async function syncCallback(descope, projectId, client, previous, isStopped = stopped) {
  if (projectId !== client.projectId) throw new Error()
  const project = await descope.loadProject()
  if (project.id !== projectId || project.name !== 'CastIronCursive-NonProd' ||
      /prod/i.test(JSON.stringify([project.environment, project.tag, project.tags]))) throw new Error()

  async function readApp() {
    const { apps } = await descope.loadApps()
    const matches = apps.filter(app => app.oidcSettings?.clientId === client.clientId)
    const [app] = matches
    if (matches.length !== 1 || !app.enabled || app.oidcSettings.clientType !== 'confidential' ||
        app.oidcSettings.issuer !== 'https://api.descope.com/' + projectId) throw new Error()
    return app
  }

  const app = await readApp()
  const { approvedRedirectUrls = [], loginPageUrl, clientType } = app.oidcSettings
  const managed = new Set(previous?.clientId === client.clientId ? previous.callbacks : [])
  const keep = []
  for (const url of approvedRedirectUrls) {
    if (url !== client.callback && managed.has(url) &&
        /^http:\/\/localhost:[1-9]\d{0,4}\/auth\/descope\/callback$/.test(url) && await isStopped(url)) continue
    keep.push(url)
  }
  if (!keep.includes(client.callback)) keep.push(client.callback)
  if (!approvedRedirectUrls.includes(client.callback) || keep.length !== approvedRedirectUrls.length) {
    // Descope replaces the application settings. Stop if the project has added custom settings.
    const fields = ['id', 'name', 'description', 'appType', 'createdTime', 'enabled', 'oidcSettings']
    const oidc = ['clientId', 'clientType', 'issuer', 'discoveryUrl', 'loginPageUrl', 'approvedRedirectUrls', 'noScopeBehavior']
    const empty = value => value == null || value === false || value === '' ||
      (Array.isArray(value) ? !value.length : typeof value === 'object' && Object.values(value).every(empty))
    const custom = (settings, known) => Object.entries(settings).some(([key, value]) => !known.includes(key) && !empty(value))
    if (custom(app, fields) || custom(app.oidcSettings, oidc) || !app.id || !loginPageUrl) throw new Error()
    const { id, name, description, enabled } = app
    const { noScopeBehavior } = app.oidcSettings
    await descope.updateApp({ id, name, description, enabled, clientType, loginPageUrl, noScopeBehavior, approvedRedirectUrls: keep })
    const saved = await readApp()
    if (saved.id !== id || saved.oidcSettings.noScopeBehavior !== noScopeBehavior ||
        !keep.every(url => saved.oidcSettings.approvedRedirectUrls?.includes(url))) throw new Error()
  }

  if (!approvedRedirectUrls.includes(client.callback)) managed.add(client.callback)
  return { projectId, clientId: client.clientId, callbacks: keep.filter(url => managed.has(url)) }
}

async function register(client) {
  const previous = await readFile(stateFile, 'utf8').catch(error => {
    if (error.code !== 'ENOENT') throw error
  })
  const projectId = process.env.DESCOPE_PROJECT_ID || client.projectId
  const state = await syncCallback(managementApi(projectId), projectId, client, previous && JSON.parse(previous))
  await mkdir(new URL('.', stateFile), { recursive: true })
  await writeFile(stateFile, JSON.stringify(state))
  console.log('Descope callback ready', client.callback)
}

if (import.meta.main) {
  try {
    const client = await previewClient(process.env.COOKBOOK_WEB_ORIGIN)
    if (client) {
      console.log('Requested local callback', client.callback)
      await register(client)
    } else console.log('Descope preview is disabled.')
  } catch (error) {
    if (error instanceof DescopeError) console.error(error.message)
    console.error('Could not verify the Descope callback. See docs/descope.md for manual setup.')
    process.exitCode = 1
  }
}
