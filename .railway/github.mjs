const repository = 'https://api.github.com/repos/YoungCodeWorks/cast-iron-and-cursive'

function github(fetch, token) {
  if (!token) throw new Error('GH_TOKEN is required to check the deployment target')
  return async path => {
    const response = await fetch(repository + path, {
      headers: {
        Accept: 'application/vnd.github+json',
        Authorization: `Bearer ${token}`,
        'X-GitHub-Api-Version': '2026-03-10',
      },
      redirect: 'error',
    })
    if (!response.ok) throw new Error(`GitHub could not verify ${path} (HTTP ${response.status})`)
    return response.json()
  }
}

export async function checkRevision(fetch, token, sha) {
  const get = github(fetch, token)
  const { workflow_runs } = await get('/actions/workflows/verify.yml/runs?branch=main&event=push&head_sha=' + sha)
  const latest = workflow_runs?.[0]
  if (latest?.head_sha !== sha || latest.head_branch !== 'main' || latest.event !== 'push' ||
      latest.status !== 'completed' || latest.conclusion !== 'success')
    throw new Error('Verify must pass on this main revision')
  const ref = await get('/git/ref/heads/main')
  if (ref.object?.sha !== sha) throw new Error('Superseded commit. Plan again from main.')
}

// GitHub gates the apply job. Stop if its environment loses the required reviewers rule.
export async function requireReviewers(fetch, token) {
  const get = github(fetch, token)
  const { protection_rules } = await get('/environments/railway-infrastructure')
  if (!protection_rules?.some(rule => rule.type === 'required_reviewers' && rule.reviewers?.length))
    throw new Error('Configure required reviewers on the railway-infrastructure environment')
}
