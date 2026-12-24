import { createHash } from 'node:crypto'
import { CompactEncrypt, compactDecrypt, importPKCS8, importSPKI } from 'jose'

export const digestOf = bytes => createHash('sha256').update(bytes).digest('hex')
const algorithm = 'RSA-OAEP-256'
const encryption = 'A256GCM'
const kinds = ['resource.create', 'resource.update', 'resource.delete', 'variable.set', 'variable.delete']

export function inspect(bytes, target, exitCode) {
  let plan
  try { plan = JSON.parse(bytes) } catch { throw new Error('Invalid saved Railway plan') }
  const changes = plan?.changeSet?.changes
  if (plan?.kind !== 'railway.config.plan' || plan.version !== 1 || plan.cliVersion !== '5.91.2' ||
      plan.environmentId !== target.environment || plan.sourceTree !== target.tree ||
      !plan.configEtag || plan.claim || !Array.isArray(changes) ||
      exitCode !== (changes.length ? 2 : 0) || changes.some(c => !kinds.includes(c?.kind)))
    throw new Error('Unexpected Railway plan, target, source tree or exit status')
  return plan
}

// Never echo the CLI diff, variable contents, free-form commands or arbitrary JSON.
const safeFields = {
  build: ['builder', 'dockerfilePath'],
  deploy: ['healthcheckTimeout', 'sleepApplication', 'healthcheckPath'],
  source: ['branch', 'checkSuites'],
}
function display(value) {
  if (typeof value === 'boolean' || typeof value === 'number') return String(value)
  if (['/health', '/alive', 'main', 'DOCKERFILE', 'release/frontend/Dockerfile', 'release/api/Dockerfile'].includes(value))
    return value
  return '[redacted]'
}

export function summary(plan, sha, digest, projectId) {
  const changes = plan.changeSet.changes
  const dashboard = new URL('https://railway.com/project/' + encodeURIComponent(projectId))
  dashboard.searchParams.set('environmentId', plan.environmentId)
  const lines = [
    '## Railway • production', '',
    `[View current production settings in Railway](${dashboard})`, '',
    'Commit `' + sha + '`', 'Plan SHA-256 `' + digest + '`', '',
  ]
  if (!changes.length) lines.push('No changes. No deployment requested.')
  else {
    const count = suffix => changes.filter(c => c.kind.endsWith(suffix)).length
    lines.push(`Additions ${count('.create')} · Updates ${count('.update')} · Variable sets ${count('.set')} · Deletions ${count('.delete')}`, '')
    if (plan.destructive) lines.push('**Destructive changes blocked.**', '')
  }
  for (const c of changes) {
    const resource = /^(service|bucket|volume|database|group|function)\.[a-zA-Z0-9-]{1,64}$/.test(c.address)
      ? c.address : '[redacted resource]'
    const danger = c.severity === 'destructive' || c.kind.endsWith('.delete')
    lines.push('- ' + (danger ? '**DESTRUCTIVE** ' : '') + '`' + c.kind + '` ' + resource)
    const fields = c.kind === 'resource.update' && Object.hasOwn(safeFields, c.field) ? safeFields[c.field] : []
    for (const field of fields) {
      const before = c.before?.[field], after = c.after?.[field]
      if (before !== after) lines.push('  - ' + field + '  `' + display(before) + '` → `' + display(after) + '`')
    }
  }
  if (changes.length) lines.push('', 'Only selected settings are displayed. Review the commit before approving.')
  return lines.join('\n') + '\n'
}

// Bind the exact saved bytes and their workflow provenance to the authenticated envelope.
export async function seal(bytes, binding, publicKey) {
  const key = await importSPKI(publicKey, algorithm)
  return new CompactEncrypt(bytes).setProtectedHeader({
    alg: algorithm, enc: encryption, context: digestOf(JSON.stringify(binding)), digest: digestOf(bytes),
  }).encrypt(key)
}

export async function open(envelope, binding, digest, privateKey) {
  const key = await importPKCS8(privateKey, algorithm)
  const { plaintext, protectedHeader } = await compactDecrypt(envelope, key, {
    keyManagementAlgorithms: [algorithm], contentEncryptionAlgorithms: [encryption],
  })
  if (protectedHeader.context !== digestOf(JSON.stringify(binding)) ||
      protectedHeader.digest !== digest || digestOf(plaintext) !== digest)
    throw new Error('Plan changed or belongs to another run or revision. Start a new plan.')
  return Buffer.from(plaintext)
}
