export function fixture() {
  const environment = { id: 42, name: 'railway-infrastructure' }
  const user = { login: 'davidallyoung', id: 8164812 }
  const rule = { type: 'required_reviewers', prevent_self_review: false, reviewers: [{ type: 'User', reviewer: user }] }
  const target = {
    ...environment, can_admins_bypass: false, protection_rules: [rule, { type: 'branch_policy' }],
    deployment_branch_policy: { protected_branches: false, custom_branch_policies: true },
  }
  const policies = { total_count: 1, branch_policies: [{ name: 'main', type: 'branch' }] }
  const review = { state: 'approved', environments: [environment], user }
  const history = [review]
  const api = 'https://api.github.com/repos/YoungCodeWorks/cast-iron-and-cursive'
  const calls = []
  const fetch = async url => {
    calls.push(url)
    switch (url) {
      case api + '/environments/railway-infrastructure': return Response.json(target)
      case api + '/environments/railway-infrastructure/deployment-branch-policies': return Response.json(policies)
      case api + '/actions/runs/123/approvals': return Response.json(history)
      default: throw new Error('Unexpected request')
    }
  }
  return { fetch, calls, target, rule, policies, review, history }
}
