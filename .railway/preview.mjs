import { createHash } from 'node:crypto'
import { appendFileSync, readFileSync } from 'node:fs'

// The saved plan can contain credentials even when Railway hides them in its diff.
// Only publish identifiers and known public settings from the CLI's display details.
function identifier(value) {
  return typeof value === 'string' && /^[\w.-]{1,120}$/.test(value) ? `\`${value}\`` : 'Hidden'
}

function settingValue(field, value) {
  if (value === 'null' || value === 'unset') return 'Unset'
  if (field === 'source.type' && value === '"empty"') return 'Manual upload'
  if (field === 'source.type' && value === '"github"') return 'GitHub'
  if (field === 'source.repo' && value === '"YoungCodeWorks/cast-iron-and-cursive"') return '`YoungCodeWorks/cast-iron-and-cursive`'
  if (field === 'build.watchPatterns') {
    const paths = JSON.parse(value)
    if (Array.isArray(paths) && paths.length && paths.every(path => typeof path === 'string' && (
      /^\/src\/(client|CastIronAndCursive\.(Web|Frontend|Family|Recipes|Database|ServiceDefaults))\/\*\*$/.test(path) ||
      /^\/release\/(frontend|api)\/Dockerfile$/.test(path) ||
      ['/Directory.Build.props', '/global.json', '/.dockerignore', '/dotnet-tools.json'].includes(path)
    ))) return paths.map(path => '`' + path + '`').join('<br>')
    return 'Hidden'
  }
  if (field === 'deploy.preDeployCommand' && value === '["/app/efbundle"]') return '`/app/efbundle`'
  if (field === 'volume.region' && value === '"ams"') return 'Amsterdam'
  if (field === 'volume.region' && value === '"iad"') return 'Virginia, US'
  if (/^(deploy\.(healthcheckTimeout|preDeployTimeoutSeconds)|regions\.[\w-]+)$/.test(field) && /^\d+$/.test(value)) {
    return field.startsWith('deploy.') ? value + ' s' : value
  }
  if (['deploy.sleepApplication', 'source.checkSuites'].includes(field) && /^(true|false)$/.test(value)) {
    return value === 'true' ? 'On' : 'Off'
  }
  if ((field === 'source.branch' && value === '"main"') ||
      (field === 'build.dockerfilePath' && /^"release\/(api|frontend)\/Dockerfile"$/.test(value)) ||
      (field === 'deploy.healthcheckPath' && value === '"/health"')) return `\`${value.slice(1, -1)}\``
  return 'Hidden'
}

function createdResource(resource) {
  if (resource?.type === 'service' && resource.name === 'api') {
    const { build, deploy } = resource
    const regions = deploy?.multiRegionConfig ?? {}
    if (resource.kind !== 'empty' || resource.source?.type !== 'empty' || resource.networking || deploy?.startCommand ||
        Object.keys(regions).length !== 1 || regions.iad?.numReplicas !== 1) return 'Hidden'
    return [
      'Private API (Virginia, US · 1 replica · no source)',
      'Dockerfile ' + settingValue('build.dockerfilePath', JSON.stringify(build?.dockerfilePath)),
      'Pre-deploy ' + settingValue('deploy.preDeployCommand', JSON.stringify(deploy.preDeployCommand)) +
        ' · ' + settingValue('deploy.preDeployTimeoutSeconds', String(deploy.preDeployTimeoutSeconds)),
      'Readiness ' + settingValue('deploy.healthcheckPath', JSON.stringify(deploy.healthcheckPath)) +
        ' · ' + settingValue('deploy.healthcheckTimeout', String(deploy.healthcheckTimeout)),
      'Serverless ' + settingValue('deploy.sleepApplication', String(deploy.sleepApplication)),
      'Watch paths', settingValue('build.watchPatterns', JSON.stringify(build?.watchPatterns ?? [])),
    ].join('<br>')
  }
  if (resource?.type === 'database' && resource.engine === 'postgres') {
    const regions = Object.keys(resource.deploy?.multiRegionConfig ?? {})
    return regions.length === 1 && regions[0] === 'iad' ? 'PostgreSQL (Virginia, US)' : 'PostgreSQL'
  }
  if (resource?.type === 'bucket' && ['ams', 'iad', 'sin', 'sjc'].includes(resource.config?.region)) {
    const region = resource.config.region
    return region === 'iad' ? 'Private bucket (Virginia, US · iad)' : `Private bucket (${region})`
  }
  return 'Present'
}

function rowsFor(change) {
  const { kind, address, field, variable, details } = change
  const resource = identifier(address)
  const setting = variable ?? field
  const target = setting ? resource + ' · ' + identifier(setting) : resource
  if (kind.endsWith('.delete')) return [['Delete', target, 'Present', 'Absent']]
  if (kind.endsWith('.create')) return [['Add', target, 'Absent', createdResource(change.resource)]]
  if (kind === 'variable.set') {
    return [Object.hasOwn(change, 'before')
      ? ['Modify', target, 'Hidden', 'Hidden']
      : ['Add', target, 'Unset', 'Hidden']]
  }
  // Railway emits separate volume and source operations when creating a database.
  if (kind === 'resource.update' && field === 'volume' && change.before === null && !details?.length) {
    const { sizeMB, region } = change.after ?? {}
    const volume = Number.isSafeInteger(sizeMB) && sizeMB > 0 && region === 'iad'
      ? `${sizeMB} MB (Virginia, US)` : 'Hidden'
    return [['Add', target, 'Absent', volume]]
  }
  if (kind === 'resource.update' && field === 'source' && change.before === null && !details?.length) {
    const image = change.after?.image
    const source = image === 'ghcr.io/railwayapp-templates/postgres-ssl:18' ? 'PostgreSQL 18 (SSL)' : 'Hidden'
    return [['Add', target, 'Unset', source]]
  }
  if (kind === 'resource.update' && details?.length) {
    return details.map(detail => {
      const match = /^([\w.-]+) \((.+) → (.+)\)$/.exec(detail)
      if (!match) return ['Modify', target, 'Hidden', 'Hidden']
      const [, key, before, after] = match
      const label = key === 'regions.ams' ? 'Amsterdam replicas'
        : key === 'regions.iad' ? 'Virginia, US replicas' : identifier(key)
      return ['Modify', resource + ' · ' + label, settingValue(key, before), settingValue(key, after)]
    })
  }
  return [['Modify', target, 'Hidden', 'Hidden']]
}

function preview(bytes, status, environment, sha, afterApply) {
  const plan = JSON.parse(bytes)
  const changes = plan.changeSet?.changes
  // Usage errors also exit 2. Never request approval without a matching plan.
  if (!environment || plan.environmentId !== environment || plan.kind !== 'railway.config.plan' ||
      !Array.isArray(changes) || typeof plan.destructive !== 'boolean' ||
      status !== (changes.length ? '2' : '0')) throw new Error()

  const rows = changes.flatMap(rowsFor)
  const counts = { Add: 0, Modify: 0, Delete: 0 }
  for (const [action] of rows) counts[action]++
  const label = (count, noun) => count + ' ' + noun + (count === 1 ? '' : 's')
  const blocked = plan.destructive || counts.Delete > 0 || (afterApply && rows.length > 0)
  const lines = [
    afterApply ? '## Railway settings after apply — Production' : '## Railway infrastructure preview — Production', '',
    `**${label(counts.Add, 'addition')} · ${label(counts.Modify, 'modification')} · ${label(counts.Delete, 'deletion')}**`, '',
  ]
  if (afterApply) {
    lines.push(blocked
      ? '**Railway accepted the apply, but differences remain.** Inspect the live resources before retrying. No rollback was requested.'
      : 'Railway accepted the apply. The live configuration matches the approved revision.')
  } else if (blocked) lines.push('**Blocked.** This plan includes destructive changes. No deployment will run.')
  else if (!rows.length) lines.push('Production matches the configuration. No deployment required.')
  else lines.push('Check the proposed changes below before choosing **Review deployments**.')

  if (rows.length) {
    lines.push('', '| Change | Resource and setting | Before | After |', '| --- | --- | --- | --- |',
      ...rows.map(row => '| ' + row.join(' | ') + ' |'))
    if (rows.some(row => row.includes('Hidden'))) {
      lines.push('', 'Hidden values include secrets and settings that cannot be displayed safely.')
    }
  }
  lines.push('', 'Commit ' + identifier(sha))
  const digest = !blocked && rows.length ? createHash('sha256').update(bytes).digest('hex') : null
  if (digest) lines.push('', 'Plan SHA-256 `' + digest + '`')
  const summary = lines.join('\n') + '\n'
  if (Buffer.byteLength(summary) > 1024 * 1024) throw new Error()
  return { summary, digest, blocked }
}

const afterApply = process.argv[3] === '--after-apply'
try {
  const { RAILWAY_ENVIRONMENT_ID, GITHUB_SHA, GITHUB_STEP_SUMMARY, GITHUB_OUTPUT } = process.env
  const result = preview(readFileSync(0), process.argv[2], RAILWAY_ENVIRONMENT_ID, GITHUB_SHA, afterApply)
  appendFileSync(GITHUB_STEP_SUMMARY, result.summary)
  if (result.digest) appendFileSync(GITHUB_OUTPUT, 'digest=' + result.digest + '\n')
  if (result.blocked) process.exitCode = 1
} catch {
  // Parsing errors can quote the raw plan.
  console.error(afterApply
    ? 'Railway accepted the apply but verification failed. Inspect production before retrying.'
    : 'Could not verify or display the Railway plan. Approval stopped.')
  process.exitCode = 1
}
