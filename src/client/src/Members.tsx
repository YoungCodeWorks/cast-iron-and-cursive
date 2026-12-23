import { useEffect, useRef, useState } from 'react'
import { api, useRequest, type Invitation, type DirectoryMember } from './api'
import { Illustration } from './Artwork'

export function Members({ preview }: { preview: boolean }) {
  const [members, setMembers] = useState<DirectoryMember[]>([])
  const [selected, setSelected] = useState<DirectoryMember>()
  const [verified, setVerified] = useState(false)
  const dialog = useRef<HTMLDialogElement>(null)
  const status = useRef<HTMLParagraphElement>(null)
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

  async function issue(member?: DirectoryMember) {
    setMessage('')
    setInvitation(undefined)
    const result = member?.removalId
      ? await api.restore(member.id, { removalId: member.removalId, identityVerified: verified })
      : member ? await api.replace(member.id) : await api.invite({ name })
    setInvitation(result)
    setName('')
    window.scrollTo(0, 0)
    await refresh()
  }

  async function revoke(member: DirectoryMember) {
    setInvitation(undefined)
    setMessage('')
    await api.revoke(member.id)
    setMessage('Invitation revoked for ' + member.name + '.')
    await refresh()
    window.scrollTo(0, 0)
  }

  function confirmAccess(member: DirectoryMember) {
    setVerified(false)
    setSelected(member)
  }

  useEffect(() => {
    if (selected) dialog.current?.showModal()
  }, [selected])

  async function changeAccess(member: DirectoryMember) {
    dialog.current?.close()
    if (member.removalId) {
      await issue(member)
      return
    }
    setInvitation(undefined)
    setMessage('')
    await api.removeAccess(member.id)
    setMessage('Access removed for ' + member.name + '. Verify their identity privately before inviting them back.')
    await refresh()
    status.current?.focus()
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
          <p>Send only to {recipient?.name || 'the recipient'}. The first person to use this link gets access. It expires in seven days.</p>
        </div>
      )}
      {message && <p role="status" ref={status} tabIndex={-1}>{message}</p>}
      {error && <p role="alert">{error}</p>}
      <h3>Family directory</h3>
      <p className="hint">Replace a link to sign a guest out and send a new invitation. If a link reached the wrong person, remove access.</p>
      <ul className="directory">
        {members.map(member => (
          <li key={member.id}>
            <div>
              <strong>{member.name}</strong>
              <small>{member.role}{member.access && ' · ' + member.access}
                {member.emailLinked ? ' · email linked' : member.linked && (preview ? ' · sample profile' : ' · Google linked')}
              </small>
            </div>
            {member.role === 'contributor' && !(preview && member.linked && !member.emailLinked) &&
              <div className="actions">
                {!member.linked && member.access !== 'removed' &&
                  <button disabled={busy} onClick={() => run(() => issue(member))}>Replace link</button>}
                {(!member.access && !member.linked || member.access === 'pending') &&
                  <button disabled={busy} onClick={() => run(() => revoke(member))}>Revoke link</button>}
                {member.access && <button className="plain" disabled={busy} onClick={() => confirmAccess(member)}>
                  {member.access === 'removed' ? 'Invite back' : 'Remove access'}
                </button>}
              </div>}
          </li>
        ))}
      </ul>
      <dialog ref={dialog} className="access" aria-labelledby="access-title" onClose={() => setSelected(undefined)}>
        {selected && <>
          <h3 id="access-title">{selected.removalId ? 'Invite ' + selected.name + ' back?' : 'Remove access for ' + selected.name + '?'}</h3>
          {selected.removalId ? <>
            <p>The new link gives access to the same profile and drafts. Previous links and sign-in methods stay disconnected.</p>
            <label>
              <input type="checkbox" checked={verified} onChange={event => setVerified(event.target.checked)} />
              I confirmed their identity through a trusted private channel.
            </label>
          </> : <>
            <p>This signs them out on every device and cancels any invitation. They can’t sign back in with {selected.emailLinked ? 'email' : 'Google'}.</p>
            <p>Their recipes, photos, drafts and credits stay in the cookbook. To undo this, verify their identity and invite them back.</p>
          </>}
          <div className="actions">
            <button onClick={() => dialog.current?.close()}>Cancel</button>
            <button className="primary" disabled={busy || (!!selected.removalId && !verified)}
              onClick={() => run(() => changeAccess(selected))}>
              {selected.removalId ? 'Create new link' : 'Remove access'}
            </button>
          </div>
        </>}
      </dialog>
    </>
  )
}
