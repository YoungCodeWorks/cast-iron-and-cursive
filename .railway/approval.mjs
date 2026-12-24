const repository = 'https://api.github.com/repos/YoungCodeWorks/cast-iron-and-cursive'
const environment = 'railway-infrastructure'
const isDavid = user => user?.id === 8164812 && user.login === 'davidallyoung'

function github(fetch, token) {
  if (!token) throw new Error('GH_TOKEN is required to verify deployment protection')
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

// Verify the policy before scheduling the deployment and again after GitHub releases the job.
export async function checkApproval(fetch, token, run) {
  const get = github(fetch, token)
  const path = `/environments/${environment}`
  const target = await get(path)
  if (target.name !== environment || !Number.isSafeInteger(target.id) || target.can_admins_bypass !== false)
    throw new Error('Expected railway-infrastructure with administrator bypass disabled')

  const rules = target.protection_rules?.filter(rule => rule.type === 'required_reviewers')
  const reviewers = rules?.[0]?.reviewers
  if (rules?.length !== 1 || rules[0].prevent_self_review !== false ||
      reviewers?.length !== 1 || reviewers[0].type !== 'User' || !isDavid(reviewers[0].reviewer))
    throw new Error('Require only davidallyoung as reviewer and allow self-review')

  const policy = target.deployment_branch_policy
  if (policy?.custom_branch_policies !== true || policy.protected_branches !== false)
    throw new Error('Select custom deployment branches for railway-infrastructure')
  const { total_count, branch_policies } = await get(path + '/deployment-branch-policies')
  if (total_count !== 1 || branch_policies?.length !== 1 ||
      branch_policies[0].type !== 'branch' || branch_policies[0].name !== 'main')
    throw new Error('Allow only the main branch to deploy')

  if (!run) return
  if (run.attempt !== '1' || !/^[1-9]\d*$/.test(run.id))
    throw new Error('A fresh workflow run is required for deployment approval')
  const history = await get(`/actions/runs/${run.id}/approvals`)
  const reviews = history.filter(review => review.environments.some(env =>
    env.id === target.id && env.name === environment))
  if (reviews.length !== 1 || reviews[0].state !== 'approved' || !isDavid(reviews[0].user))
    throw new Error('This run needs approval from davidallyoung for railway-infrastructure')
}
