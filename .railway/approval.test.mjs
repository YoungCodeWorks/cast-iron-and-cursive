import assert from 'node:assert/strict'
import test from 'node:test'
import { fixture } from './fixture.mjs'
import { checkApproval } from './approval.mjs'

const run = { id: '123', attempt: '1' }

test('policy check precedes the gate, apply also checks the current run', async () => {
  const { fetch, calls } = fixture()
  await checkApproval(fetch, 'test')
  assert.equal(calls.length, 2)
  await checkApproval(fetch, 'test', run)
  assert.equal(calls.length, 5)
})

test('a missing environment or denied request blocks deployment without logging response details', async () => {
  for (const status of [403, 404]) {
    await assert.rejects(checkApproval(async () => new Response('private', { status }), 'test'),
      error => error.message.includes(`HTTP ${status}`) && !error.message.includes('private'))
  }
})

for (const [name, change] of Object.entries({
  'missing reviewer rule': f => { f.target.protection_rules = [] },
  'missing bypass setting': f => { delete f.target.can_admins_bypass },
  'administrator bypass': f => { f.target.can_admins_bypass = true },
  'self-review disabled': f => { f.rule.prevent_self_review = true },
  'additional reviewer': f => { f.rule.reviewers.push({ type: 'Team' }) },
  'team instead of a user': f => { f.rule.reviewers[0].type = 'Team' },
  'reassigned login': f => { f.rule.reviewers[0].reviewer.id = 999 },
  'unrestricted branches': f => { f.target.deployment_branch_policy = null },
  'more branches on the next page': f => { f.policies.total_count = 2 },
  'a main tag': f => { f.policies.branch_policies[0].type = 'tag' },
  'wildcard branches': f => { f.policies.branch_policies[0].name = 'main*' },
})) {
  test(`blocks ${name} before requesting approval`, async () => {
    const f = fixture()
    change(f)
    await assert.rejects(checkApproval(f.fetch, 'test'))
  })
}

test('apply requires an explicit approval for this environment, reviewer and run', async () => {
  const { fetch, review, history } = fixture()
  await assert.rejects(checkApproval(fetch, 'test', { ...run, attempt: '2' }), /fresh workflow run/)
  for (const other of [
    { ...review, state: 'rejected' },
    { ...review, environments: [{ ...review.environments[0], id: 41 }] },
    { ...review, user: { ...review.user, id: 999 } },
  ]) {
    history[0] = other
    await assert.rejects(checkApproval(fetch, 'test', run), /needs approval/)
  }
  history.length = 0
  await assert.rejects(checkApproval(fetch, 'test', run), /needs approval/)
})
