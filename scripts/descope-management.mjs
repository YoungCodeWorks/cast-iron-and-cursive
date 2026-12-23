export class DescopeError extends Error {}

export function managementApi(projectId, key = process.env.DESCOPE_MANAGEMENT_KEY, request = fetch) {
  if (!key?.trim()) throw new DescopeError('Set DESCOPE_MANAGEMENT_KEY in your terminal. See docs/descope.md.')
  if (!/^P[a-zA-Z0-9_-]+$/.test(projectId ?? '')) {
    throw new DescopeError('Set DESCOPE_PROJECT_ID to the non-production project ID. See docs/descope.md.')
  }

  async function call(path, body) {
    const response = await request('https://api.descope.com/v1/mgmt/' + path, {
      method: body ? 'POST' : 'GET',
      headers: { Authorization: 'Bearer ' + projectId + ':' + key.trim(), 'Content-Type': 'application/json' },
      redirect: 'error',
      signal: AbortSignal.timeout(15000),
      body: body && JSON.stringify(body),
    })
    if (!response.ok) {
      throw new DescopeError('Descope returned HTTP ' + response.status + ' for ' + path +
        '. Check your project ID, key permissions and test user settings.')
    }
    return response.status === 204 ? {} : response.json()
  }

  return {
    loadProject: () => call('project'),
    loadApps: () => call('sso/idp/apps/load'),
    updateApp: app => call('sso/idp/app/oidc/update', app),
    async testCode(name) {
      if (!['june', 'nell', 'sam'].includes(name)) throw new DescopeError('Unknown test account.')
      const loginId = name + '@example.test'
      const { code } = await call('tests/generate/otp', { loginId, deliveryMethod: 'email' })
      if (!/^\d{6}$/.test(code)) throw new DescopeError('Descope did not return a six-digit test code.')
      return code
    },
  }
}
