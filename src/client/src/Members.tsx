import { useEffect, useState } from 'react'
import { api, useRequest, type Invitation, type Member } from './api'
import { Illustration } from './Artwork'

export function Members({ preview }: { preview: boolean }) {
  const [members, setMembers] = useState<Member[]>([])
  const [name, setName] = useState('')
  const [invitation, setInvitation] = useState<Invitation>()
  const [message, setMessage] = useState('')
  const { run, busy, error } = useRequest()
  const url = invitation && location.origin + '/#invite=' + encodeURIComponent(invitation.token)
  const recipient = members.find(member => member.id === invitation?.memberId)

  async function refresh() {
    setMembers(await api.members())
  }

  useEffect(() => { run(refresh) }, [])

  async function issue(member?: Member) {
    setMessage('')
    setInvitation(undefined)
    const result = member
      ? await api.replace(member.id)
      : await api.invite({ name })
    setInvitation(result)
    setName('')
    window.scrollTo(0, 0)
    await refresh()
  }

  async function revoke(member: Member) {
    setInvitation(undefined)
    setMessage('')
    await api.revoke(member.id)
    setMessage('Invitation revoked for ' + member.name + '.')
    window.scrollTo(0, 0)
  }

  async function copy(link: string) {
    try {
      await navigator.clipboard.writeText(link)
      setMessage('Link copied.')
    } catch {
      setMessage('Select and copy the link above.')
    }
  }

  return (
    <>
      <div className="sheet-heading">
        <div>
          <h2>Members</h2>
          <p className="hint">Invite a relative to read the cookbook and contribute recipes.</p>
        </div>
        <Illustration />
      </div>
      <form className="inline stitched" onSubmit={event => { event.preventDefault(); run(() => issue()) }}>
        <label>Name<input required maxLength={100} value={name} onChange={e => setName(e.target.value)} /></label>
        <button className="primary" disabled={busy || !name.trim()}>Create invitation</button>
      </form>
      {url && (
        <div className="slip">
          <div className="inline">
            <label>Invitation link<input readOnly value={url} onFocus={event => event.target.select()} /></label>
            <button type="button" onClick={() => copy(url)}>Copy link</button>
          </div>
          <p>Share privately with {recipient?.name || 'the recipient'}. This link works once. Copy it before leaving this page.</p>
        </div>
      )}
      {message && <p role="status">{message}</p>}
      {error && <p role="alert">{error}</p>}
      <h3>Family directory</h3>
      <p className="hint">Replacing a link signs that member out on all devices. Revoking a link cancels an unused invitation.</p>
      <ul className="directory">
        {members.map(member => (
          <li key={member.id}>
            <div>
              <strong>{member.name}</strong>
              <small>{member.role}{member.linked && (preview ? ' (sample profile)' : ' (Google linked)')}</small>
            </div>
            {!member.linked && member.role === 'contributor' &&
              <div className="actions">
                <button disabled={busy} onClick={() => run(() => issue(member))}>Replace link</button>
                <button disabled={busy} onClick={() => run(() => revoke(member))}>Revoke link</button>
              </div>}
          </li>
        ))}
      </ul>
    </>
  )
}
