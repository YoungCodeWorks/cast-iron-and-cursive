import { useState } from 'react'
import type { components } from './contract'

type Schemas = components['schemas']
export type Member = Schemas['Member']
export type DirectoryMember = Schemas['DirectoryMember']
export type Session = Schemas['SessionResponse']
export type Invitation = Schemas['Invitation']
export type Recipe = Schemas['Recipe']
export type Photo = Schemas['RecipePhoto']
export type RecipeChange = Schemas['RecipeChange']
export type Collection = Schemas['RecipeCollection']

let activeMemberId: string | undefined

export function setActiveMember(id: string | undefined) {
  activeMemberId = id
}

export const api = {
  config: () => request<{ hasApi: boolean }>('/client-config'),
  session: () => request<Session>('/api/me'),
  selectCookbook: (body: Schemas['SelectCookbookRequest']) => request('/api/me/cookbook', 'POST', body),
  logout: () => request('/api/logout', 'POST'),
  confirmEmail: (body: Schemas['ConfirmRequest']) => request('/api/me/email', 'POST', body),
  cancelEmail: () => request('/api/me/email', 'DELETE'),
  accept: (body: Schemas['AcceptRequest']) => request<Member>('/api/accept', 'POST', body),
  members: () => request<DirectoryMember[]>('/api/members'),
  removeAccess: (id: string) => request('/api/members/' + id + '/access', 'DELETE'),
  restore: (id: string, body: Schemas['RestoreRequest']) =>
    request<Invitation>('/api/members/' + id + '/restore', 'POST', body),
  invite: (body: Schemas['InviteRequest']) => request<Invitation>('/api/invites', 'POST', body),
  replace: (id: string) => request<Invitation>('/api/members/' + id + '/invite', 'POST'),
  revoke: (id: string) => request('/api/members/' + id + '/invite', 'DELETE'),
  recipes: () => request<Collection>('/api/recipes'),
  change: (id: string, body: RecipeChange) => request<Recipe>('/api/recipes/' + id, 'PUT', body),
  upload: (id: string, version: number, uploadId: string, kind: Photo['kind'], file: File, signal: AbortSignal) =>
    request<Recipe>(`/api/recipes/${id}/uploads/${uploadId}?version=${version}&kind=${kind}`, 'PUT', file, signal),
  skip: (id: string, version: number, uploadId: string, signal: AbortSignal) =>
    request<Recipe>(`/api/recipes/${id}/uploads/${uploadId}?version=${version}`, 'DELETE', undefined, signal),
  photo: (id: string, photo: Photo) => `/api/recipes/${id}/photos/${photo.id}`,
}

function request<T = void>(url: string, method?: string, body?: object, signal?: AbortSignal): Promise<T>
async function request(url: string, method = 'GET', body?: object, signal?: AbortSignal): Promise<unknown> {
  const headers: Record<string, string> = {}
  if (activeMemberId && url.startsWith('/api/') && url !== '/api/me' && url !== '/api/logout')
    headers['X-Cookbook-Member'] = activeMemberId
  if (method !== 'GET') {
    headers['Content-Type'] = body instanceof File ? body.type : 'application/json'
    headers['X-Cast-Iron-Cursive'] = '1'
  }
  const response = await fetch(url, {
    method,
    signal,
    cache: 'no-store',
    headers,
    body: body instanceof File ? body : JSON.stringify(body),
  })
  if (!response.ok) {
    if (response.status === 401 && url !== '/api/me') window.dispatchEvent(new Event('session-denied'))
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
