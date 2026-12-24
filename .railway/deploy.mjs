import { execFileSync, spawnSync } from 'node:child_process'
import { appendFileSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import { pathToFileURL } from 'node:url'
import { checkApproval, checkRevision } from './approval.mjs'
import { digestOf, inspect, open, seal, summary } from './plan.mjs'

// The CLI can fold outstanding dashboard changes into an apply. Refuse a busy environment.
export async function preflight(fetch, target, token, apply) {
  if (!token || !target.project || !target.environment) throw new Error('Missing Railway target or credential')
  const headers = apply ? { 'Project-Access-Token': token } : { Authorization: 'Bearer ' + token }
  const query = `query($project: String!, $environment: String!, $after: String) {
    ${apply ? '' : 'me { id } project(id: $project) { name members { id role } }'}
    environment(id: $environment, projectId: $project) { id name projectId configEtag }
    environmentPatches(environmentId: $environment, first: 100, after: $after) {
      edges { node { status } } pageInfo { hasNextPage endCursor }
    }
  }`
  let after
  do {
    const response = await fetch('https://backboard.railway.com/graphql/v2', {
      method: 'POST', redirect: 'error', headers: { ...headers, 'Content-Type': 'application/json' },
      body: JSON.stringify({ query, variables: { project: target.project, environment: target.environment, after } }),
    })
    if (!response.ok) throw new Error('Railway preflight failed')
    const { data, errors } = await response.json().catch(() => { throw new Error('Invalid Railway response') })
    if (errors?.length || data?.environment?.id !== target.environment ||
        data.environment.name !== 'production' || data.environment.projectId !== target.project ||
        !data.environment.configEtag) throw new Error('Cannot verify production target')
    if (!apply && (data.project.name !== 'Cast Iron and Cursive' || !data.me?.id ||
        data.project.members.find(m => m.id === data.me.id)?.role !== 'VIEWER'))
      throw new Error('Planning requires a dedicated Railway Viewer')
    const { edges, pageInfo } = data.environmentPatches
    if (edges.some(edge => edge.node.status !== 'COMMITTED')) throw new Error('Railway has outstanding changes')
    if (pageInfo.hasNextPage === false) return data.environment.configEtag
    if (!pageInfo.endCursor || pageInfo.endCursor === after) throw new Error('Incomplete Railway history')
    after = pageInfo.endCursor
  } while (after)
}

// Do not forward GitHub credentials or the plan decryption key to the CLI.
// The CLI may include private data in diagnostics. Only the filtered summary leaves this process.
function railway(args, credentials) {
  const { PATH, HOME, RUNNER_TEMP } = process.env
  return spawnSync(join(RUNNER_TEMP, 'railway'), ['config', ...args], {
    env: { PATH, HOME, CI: 'true', ...credentials }, stdio: 'ignore',
  }).status
}

export async function run(mode, env, tree, request = fetch, cli = railway) {
  const apply = mode === 'apply'
  const sha = env.GITHUB_SHA
  if (!['plan', 'apply', 'verify'].includes(mode) || env.GITHUB_REF !== 'refs/heads/main' ||
      env.GITHUB_RUN_ATTEMPT !== '1' || !/^\d+$/.test(env.GITHUB_RUN_ID) || !/^[a-f0-9]{40}$/.test(sha))
    throw new Error('Start a fresh run on main')
  const target = { project: env.RAILWAY_PROJECT_ID, environment: env.RAILWAY_ENVIRONMENT_ID, tree }
  const binding = { ...target, sha, run: env.GITHUB_RUN_ID, attempt: env.GITHUB_RUN_ATTEMPT }
  const args = ['--project', target.project, '--environment', target.environment]
  const dir = mkdtempSync(join(env.RUNNER_TEMP, 'railway-plan-'))
  const file = join(dir, 'plan.json')
  const encrypted = join(env.RUNNER_TEMP, 'reviewed.jwe')
  try {
    if (apply) {
      await checkApproval(request, env.GH_TOKEN, { id: binding.run, attempt: binding.attempt })
      const bytes = await open(readFileSync(encrypted, 'utf8'), binding, env.PLAN_DIGEST, env.PLAN_PRIVATE_KEY)
      const plan = inspect(bytes, target, 2)
      const etag = await preflight(request, target, env.RAILWAY_TOKEN, true)
      if (etag !== plan.configEtag) throw new Error('Production changed. Plan again.')
      writeFileSync(file, bytes, { mode: 0o600 })
      await checkRevision(request, env.GH_TOKEN, sha)
      if (cli(['apply', ...args, '--plan', file, '--yes'], { RAILWAY_TOKEN: env.RAILWAY_TOKEN }) !== 0)
        throw new Error('Apply failed. Inspect Railway before starting another plan.')
      return
    }

    // After apply, verify the deployed revision even if another merge has advanced main.
    if (mode === 'plan') await checkRevision(request, env.GH_TOKEN, sha)
    const etag = await preflight(request, target, env.RAILWAY_VIEWER_TOKEN, false)
    const code = cli(['plan', ...args, '--out', file, '--detailed-exit-code'],
      { RAILWAY_API_TOKEN: env.RAILWAY_VIEWER_TOKEN })
    if (![0, 2].includes(code)) throw new Error('Railway plan failed. Check Viewer access and CLI configuration.')
    const bytes = readFileSync(file)
    const plan = inspect(bytes, target, code)
    if (plan.configEtag !== etag) throw new Error('Production changed during planning')
    const digest = digestOf(bytes)
    appendFileSync(env.GITHUB_STEP_SUMMARY, summary(plan, sha, digest, target.project))
    if (code === 0) return
    if (mode === 'verify') throw new Error('Changes remain after apply. Review a new plan.')
    if (plan.destructive || plan.changeSet.changes.some(c => c.severity === 'destructive' || c.kind.endsWith('.delete')))
      throw new Error('Destructive change requires separate review. No apply scheduled.')
    await checkApproval(request, env.GH_TOKEN)
    writeFileSync(encrypted, await seal(bytes, binding, env.PLAN_PUBLIC_KEY))
    appendFileSync(env.GITHUB_OUTPUT, 'digest=' + digest + '\n')
  } finally {
    rmSync(dir, { recursive: true, force: true })
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  const tree = execFileSync('git', ['rev-parse', 'HEAD:.railway'], { encoding: 'utf8' }).trim()
  await run(process.argv[2], process.env, tree)
}
