import { spawnSync } from 'node:child_process'
import { readFileSync } from 'node:fs'

const publicSite = 'https://castironandcursive.com'
const cookbook = 'https://internal.castironandcursive.com'

async function checkRailway(env, get) {
  const response = await get('https://backboard.railway.com/graphql/v2', {
    method: 'POST', redirect: 'error', signal: AbortSignal.timeout(10000),
    headers: { 'Content-Type': 'application/json', 'Project-Access-Token': env.RAILWAY_TOKEN },
    body: JSON.stringify({ query: `{
      projectToken {
        projectId
        environment {
          name
          serviceInstances {
            edges { node {
              serviceName healthcheckPath preDeployCommand source { repo }
              latestDeployment { status }
            } }
          }
        }
      }
    }` }),
  })
  const { data, errors } = await response.json()
  const token = data?.projectToken
  if (!response.ok || errors?.length || token?.projectId !== env.RAILWAY_PROJECT_ID ||
      token.environment.name !== 'production') throw new Error('Cannot verify the Railway production project')

  for (const service of ['api', 'frontend']) {
    const instance = token.environment.serviceInstances.edges.find(({ node }) => node.serviceName === service)?.node
    if (instance?.healthcheckPath !== '/health' || instance.source?.repo) {
      throw new Error('Check the health path and disconnect any Git source on ' + service)
    }
    const commands = instance.preDeployCommand ?? []
    if (!Array.isArray(commands) || (service === 'api'
      ? commands.length !== 1 || commands[0] !== '/app/efbundle'
      : commands.length !== 0)) throw new Error('Unexpected pre-deploy command on ' + service)
    if (instance.latestDeployment &&
        !['SUCCESS', 'FAILED', 'REMOVED', 'SKIPPED', 'CRASHED'].includes(instance.latestDeployment.status)) {
      throw new Error('Check the outstanding Railway deployment for ' + service)
    }
  }
}

function parseJson(text) {
  try { return JSON.parse(text) } catch { throw new Error('Unexpected JSON response') }
}

async function checkSite(get, pages) {
  async function check(url, status, valid = () => true) {
    const response = await get(url, { redirect: 'manual', signal: AbortSignal.timeout(10000) })
    if (response.status !== status || !valid(await response.text())) {
      throw new Error('Unexpected response from ' + url)
    }
  }

  await check(publicSite + '/', 200, html => html === pages.beta)
  await check(publicSite + '/api/me', 404)
  await check(cookbook + '/', 200, html => html === pages.index)
  await check(cookbook + '/api/me', 200, body => {
    const session = parseJson(body)
    return session.member === null && session.familyName === null &&
      session.googleEnabled === true && session.preview === false
  })
}

export async function release(env, pages, get = fetch, run = spawnSync) {
  if (env.GITHUB_EVENT_NAME !== 'push' || env.GITHUB_REF !== 'refs/heads/main' ||
      env.GITHUB_REPOSITORY !== 'YoungCodeWorks/cast-iron-and-cursive' ||
      env.VERIFY_RESULT !== 'success' || env.RELEASE_ENABLED !== 'true') {
    throw new Error('Only a verified push to main can release')
  }

  for (const key of ['GITHUB_SHA', 'GH_TOKEN', 'RAILWAY_TOKEN', 'RAILWAY_PROJECT_ID']) {
    if (!env[key]) throw new Error('Missing ' + key)
  }

  await checkRailway(env, get)
  const ref = await get('https://api.github.com/repos/' + env.GITHUB_REPOSITORY + '/git/ref/heads/main', {
    headers: { Authorization: 'Bearer ' + env.GH_TOKEN },
    redirect: 'error', signal: AbortSignal.timeout(10000),
  })
  if (!ref.ok || (await ref.json()).object.sha !== env.GITHUB_SHA) {
    throw new Error('Cannot confirm this revision is still the tip of main')
  }

  for (const service of ['api', 'frontend']) {
    console.log('Deploying ' + service + ' at ' + env.GITHUB_SHA)
    const result = run('railway', [
      'up', service, '--path-as-root', '--no-gitignore', '--json',
      '--project', env.RAILWAY_PROJECT_ID, '--environment', 'production',
      '--service', service, '--message', env.GITHUB_SHA,
    ], {
      env: { PATH: env.PATH, HOME: env.HOME, CI: 'true', RAILWAY_TOKEN: env.RAILWAY_TOKEN },
      encoding: 'utf8', timeout: 600000, maxBuffer: 16 * 1024 * 1024,
    })
    if (result.status !== 0 || parseJson(result.stdout.trim().split('\n').at(-1)).status !== 'success') {
      throw new Error('Cannot confirm ' + service + ' is healthy. Check the deployment in Railway.')
    }
  }

  await checkSite(get, pages)
  console.log('Verified the public notice, host isolation, cookbook and signed-out session.')
}

if (import.meta.main) {
  const page = name => readFileSync('frontend/wwwroot/' + name + '.html', 'utf8')
  await release(process.env, { beta: page('beta'), index: page('index') })
}
