import { useEffect, useState } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource/fraunces/latin-600.css'
import '@fontsource/caveat/latin-500.css'
import './cover.css'
import './cookbook.css'
import rollingPin from './rolling-pin.svg'
import { api, useRequest, type Member, type Session } from './api'
import { Members } from './Members'
import { RecipeBook } from './RecipeBook'

function CookbookCover({ session, invite }: { session?: Session; invite: string | null }) {
  const { run, busy, error } = useRequest()
  const failed = new URLSearchParams(location.search).get('auth') === 'failed'
  const signedIn = session?.member

  async function preview(role: 'organizer' | 'contributor') {
    await api('/api/preview/' + role, 'POST')
    location.replace('/')
  }

  async function accept() {
    await api('/api/accept', 'POST', { token: invite })
    history.replaceState(null, '', '/')
    location.reload()
  }

  async function signOut() {
    await api('/api/logout', 'POST')
    location.reload()
  }

  return (
    <main className="cover">
      <p className="edition">Family cookbook</p>
      <img src={rollingPin} width="280" height="122" alt="" />
      <h1>Cast Iron &amp; Cursive</h1>
      <p className="note">Recipes worth passing down</p>
      {session?.preview && invite === null && (
        <section className="welcome preview" aria-label="Local preview">
          <h2 className="edition">Local preview</h2>
          <p>Try a sample cookbook. Changes last until the local database resets.</p>
          <div className="preview-actions">
            <button className="primary" disabled={busy} onClick={() => run(() => preview('organizer'))}>Enter as organizer</button>
            <button disabled={busy} onClick={() => run(() => preview('contributor'))}>Enter as contributor</button>
          </div>
        </section>
      )}
      {session && invite !== null && (
        <div className="welcome">
          {signedIn ? <>
            <p>Signed in as {signedIn.name}. Sign out to accept this invitation.</p>
            <button disabled={busy} onClick={() => run(signOut)}>Sign out</button>
            <a href="/">Back to cookbook</a>
          </> : <>
            <p>Join your family’s cookbook on this device.</p>
            <button className="primary" disabled={busy} onClick={() => run(accept)}>Accept invitation</button>
          </>}
        </div>
      )}
      {session?.googleEnabled && invite === null && (
        <div className="welcome">
          <a className="primary" href="/auth/google">Sign in with Google</a>
          <p>First visit? Open the invitation from your organizer.</p>
        </div>
      )}
      {failed && <p role="alert">Google sign-in failed. Check your account or ask for a new invitation.</p>}
      {error && <p role="alert">{error}</p>}
    </main>
  )
}

const tabs = { published: 'Cookbook', mine: 'My recipes', pending: 'Review', members: 'Members' }
type Page = keyof typeof tabs | 'add'

function Workspace({ member, session }: { member: Member; session: Session }) {
  const [{ page, revision }, setView] = useState<{ page: Page; revision: number }>({ page: 'published', revision: 0 })
  const [dirty, setDirty] = useState(false)
  const [notice, setNotice] = useState('')
  const { run, busy, error } = useRequest()

  useEffect(() => {
    if (!dirty) return
    function warn(event: BeforeUnloadEvent) {
      event.preventDefault()
    }
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [dirty])

  function navigate(next: Page, message?: string) {
    if (!message && dirty && !confirm('Discard your unsaved changes?')) return
    setDirty(false)
    setNotice(message ?? '')
    setView({ page: next, revision: revision + 1 })
    window.scrollTo(0, 0)
  }

  async function signOut() {
    if (dirty && !confirm('Discard your unsaved changes and sign out?')) return
    setDirty(false)
    await api('/api/logout', 'POST')
    location.replace('/')
  }

  return (
    <div className="workspace">
      <header>
        <div className="masthead">
          <h1>Cast Iron &amp; Cursive</h1>
          <div className="account">
            <span>{member.name}{session.preview && ' · ' + member.role}</span>
            {!member.linked && session.googleEnabled && <a href="/auth/google">Link Google</a>}
            <button className="plain" disabled={busy} onClick={() => run(signOut)}>Sign out</button>
          </div>
        </div>
        <nav aria-label="Cookbook navigation">
          {(Object.keys(tabs) as (keyof typeof tabs)[]).map(key =>
            (member.canReview || key === 'published' || key === 'mine') &&
              <button key={key} aria-current={page === key ? 'page' : undefined}
                onClick={() => navigate(key)}>{tabs[key]}</button>
          )}
          <button className="primary" onClick={() => navigate('add')}>Add recipe</button>
        </nav>
      </header>
      <main key={revision} className="sheet">
        <p className="edition">{session.preview && 'Local preview · '}{session.familyName}</p>
        {new URLSearchParams(location.search).get('auth') === 'failed' &&
          <p role="alert">Unable to link this Google account. Try again or contact your organizer.</p>}
        {error && <p role="alert">{error}</p>}
        {notice && <p role="status">{notice}</p>}
        {page === 'members' ? <Members preview={session.preview} /> :
          <RecipeBook page={page} member={member} navigate={navigate} onDirty={() => setDirty(true)} />}
      </main>
    </div>
  )
}

function App() {
  const [session, setSession] = useState<Session>()
  const [invite, setInvite] = useState(() => new URLSearchParams(location.hash.slice(1)).get('invite'))
  const { run, error } = useRequest()

  useEffect(() => {
    run(async () => setSession(await api<Session>('/api/me')))
    const readInvite = () => setInvite(new URLSearchParams(location.hash.slice(1)).get('invite'))
    window.addEventListener('hashchange', readInvite)
    return () => window.removeEventListener('hashchange', readInvite)
  }, [])

  if (session?.member && invite === null) return <Workspace member={session.member} session={session} />
  return (
    <div className="entry">
      <CookbookCover session={session} invite={invite} />
      {error && <p role="alert">{error} <button onClick={() => location.reload()}>Retry</button></p>}
    </div>
  )
}

createRoot(document.getElementById('root')!).render(<App />)
