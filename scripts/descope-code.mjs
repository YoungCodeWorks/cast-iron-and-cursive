import { spawn } from 'node:child_process'
import { createInterface } from 'node:readline'

const [name = 'june', ...extra] = process.argv.slice(2)
if (!['june', 'nell', 'sam'].includes(name) || extra.length) {
  console.error('Usage: node scripts/descope-code.mjs [june|nell|sam]')
  process.exit(1)
}
if (!process.stdout.isTTY) {
  console.error('Run in a private interactive terminal. Do not redirect verification codes.')
  process.exit(1)
}

const loginId = name + '@example.test'
const client = spawn('codex', ['app-server'], { stdio: ['pipe', 'pipe', 'ignore'], windowsHide: true })
const messages = createInterface({ input: client.stdout })[Symbol.asyncIterator]()
const timeout = setTimeout(() => client.kill(), 30000)
let sequence = 0
let threadId

function send(message) {
  client.stdin.write(JSON.stringify({ jsonrpc: '2.0', ...message }) + '\n')
}

async function request(method, params) {
  const id = ++sequence
  send({ id, method, params })
  while (true) {
    const { value, done } = await messages.next()
    if (done) throw new Error()
    const reply = JSON.parse(value)
    if (reply.method && reply.id != null) throw new Error()
    if (reply.id !== id) continue
    if (reply.error) throw new Error()
    return reply.result
  }
}

async function descope(tool, args) {
  const reply = await request('mcpServer/tool/call', { threadId, server: 'descope', tool, arguments: args })
  if (reply.isError) throw new Error()
  const result = reply.structuredContent ?? JSON.parse(reply.content[0].text)
  return result.data ?? result
}

client.on('error', () => console.error('Could not start the Codex CLI.'))
client.stdin.on('error', () => client.kill())

try {
  await request('initialize', {
    clientInfo: { name: 'cookbook_test_code', version: '1.0' },
    capabilities: { experimentalApi: true },
  })
  send({ method: 'initialized', params: {} })
  const { thread } = await request('thread/start', { ephemeral: true, sandbox: 'read-only' })
  threadId = thread.id
  const { data } = await request('mcpServerStatus/list', { threadId, serverName: 'descope' })
  if (data[0]?.httpOrigin !== 'https://mcp.descope.com') throw new Error()

  const projects = await descope('session', { action: 'listProjects' })
  const matches = projects.filter(project => project.name === 'CastIronCursive-NonProd')
  if (matches.length !== 1) throw new Error()
  const projectId = matches[0].id
  const { testUsers } = await descope('project_read', {
    projectId, operation: 'readProjectSettings', args: {},
  })
  if (testUsers.fixedOTPEnabled || testUsers.testUserRegex !== String.raw`^(june|nell|sam)@example\.test$`) {
    throw new Error()
  }
  const { code } = await descope('tests_write', {
    projectId, operation: 'GenerateOTPForTestUser', args: { deliveryMethod: 'email', loginId },
  })
  if (!/^\d{6}$/.test(code)) throw new Error()
  console.log(loginId, code)
} catch {
  console.error('Could not get a test code. Check the Codex Descope connection and start email verification for a non-production test user first.')
  process.exitCode = 1
} finally {
  clearTimeout(timeout)
  client.stdin.end()
  client.kill()
}
