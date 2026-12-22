import { useState } from 'react'

export type Member = {
  id: string
  familyId: string
  name: string
  role: 'owner' | 'organizer' | 'contributor'
  linked: boolean
  canReview: boolean
}

export type Session = { member: Member | null; familyName: string | null; googleEnabled: boolean; preview: boolean }

export type Recipe = {
  id: string
  version: number
  status: 'draft' | 'pending' | 'approved' | 'returned' | 'archived'
  reason: string | null
  submitter: string
  title: string
  author: string
  ingredients: string
  directions: string
  section: string
  yield: string
  timing: string
  temperature: string
  story: string
}

export type Collection = { published: Recipe[]; mine: Recipe[]; pending: Recipe[] }

export function api<T = void>(url: string, method?: string, body?: object): Promise<T>
export async function api(url: string, method = 'GET', body?: object): Promise<unknown> {
  const response = await fetch(url, {
    method,
    cache: 'no-store',
    headers: method === 'GET' ? {} : { 'Content-Type': 'application/json', 'X-Cast-Iron-Cursive': '1' },
    body: JSON.stringify(body),
  })
  if (!response.ok) {
    if (response.status === 401 && url !== '/api/me') location.reload()
    const message = (await response.json().catch(() => null))?.error
    throw new Error(message || 'Unable to complete this request. Please try again.')
  }
  return response.status === 204 ? undefined : response.json()
}

export function useRequest() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function run(work: () => Promise<void>) {
    if (busy) return
    setBusy(true)
    setError('')
    try {
      await work()
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Please check your connection and try again.')
    } finally {
      setBusy(false)
    }
  }
  return { run, busy, error }
}
