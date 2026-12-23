import { useEffect, useState } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource/fraunces/latin-600.css'
import '@fontsource/caveat/latin-500.css'
import './theme.css'
import './cookbook.css'
import './forms.css'
import { Wordmark } from './Artwork'
import { CookbookCover } from './CookbookCover'
import { api, useRequest, type Member, type Session } from './api'
import { Members } from './Members'
import { RecipeBook } from './RecipeBook'

const tabs = { published: 'Cookbook', mine: 'My recipes', pending: 'Review', members: 'Members' }
type Page = keyof typeof tabs | 'add' | 'cover'

function Workspace({ member, session }: { member: Member; session: Session }) {
  const [{ page, revision }, setView] = useState<{ page: Page; revision: number }>({ page: 'published', revision: 0 })
  const [dirty, setDirty] = useState(false)
  const [notice, setNotice] = useState('')
  const [pending, setPending] = useState(0)
  const [accountOpen, setAccountOpen] = useState(false)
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
    setAccountOpen(false)
    setNotice(message ?? '')
    setView({ page: next, revision: revision + 1 })
    window.scrollTo(0, 0)
  }

  async function signOut() {
    if (dirty && !confirm('Discard your unsaved changes and sign out?')) return
    setDirty(false)
    await api.logout()
    location.replace('/')
  }

  if (page === 'cover') return (
    <CookbookCover session={session} invite={null} openBook={() => navigate('published')} />
  )

  const initials = member.name.trim().split(/\s+/).slice(0, 2).map(part => part[0]).join('').toUpperCase()
  return (
    <div className="book-shell workspace">
      <header>
        <div className="masthead">
          <h1 className="brand"><button onClick={() => navigate('cover')}><Wordmark /></button></h1>
          <nav aria-label="Cookbook navigation">
            {(Object.keys(tabs) as (keyof typeof tabs)[]).map(key =>
              (member.canReview || key === 'published' || key === 'mine') &&
                <button key={key} aria-current={page === key ? 'page' : undefined}
                  onClick={() => navigate(key)}>
                  {tabs[key]}
                  {key === 'pending' && pending > 0 && <span className="count" aria-hidden="true">{pending}</span>}
                </button>
            )}
          </nav>
          <button className="primary add" aria-label="Add recipe" onClick={() => navigate('add')}>
            <span aria-hidden="true">+</span> Add<span className="extra"> recipe</span>
          </button>
          <button className="avatar" aria-label={`Account for ${member.name}`}
            aria-expanded={accountOpen} aria-controls="account" onClick={() => setAccountOpen(!accountOpen)}>
            {initials}
          </button>
          <div id="account" className="account" hidden={!accountOpen}>
            <strong>{member.name} ({member.role})</strong>
            <span>{session.familyName}</span>
            {!member.linked && session.googleEnabled && <>
              <p className="guest-access">Google is optional. If you sign out or switch devices, ask your organizer for a new link. Link Google now to sign back in on your own.</p>
              <a href="/auth/google">Link Google</a>
            </>}
            <button className="plain" disabled={busy} onClick={() => run(signOut)}>Sign out</button>
          </div>
        </div>
      </header>
      <main key={revision}>
        {new URLSearchParams(location.search).get('auth') === 'failed' &&
          <p role="alert">Unable to link this Google account. Try again or contact your organizer.</p>}
        {error && <p role="alert">{error}</p>}
        {notice && <p role="status">{notice}</p>}
        {page === 'members' ? <section className="sheet"><Members preview={session.preview} /></section> :
          <RecipeBook page={page} member={member} navigate={navigate} onPending={setPending} onDirty={setDirty} />}
      </main>
      <footer className="edition">
        <span>{session.familyName}</span>
        {session.preview && <span>Local preview</span>}
      </footer>
    </div>
  )
}

function App() {
  const [session, setSession] = useState<Session>()
  const [invite, setInvite] = useState(() => new URLSearchParams(location.hash.slice(1)).get('invite'))
  const { run, error } = useRequest()

  useEffect(() => {
    run(async () => {
      const { hasApi } = await api.config()
      if (hasApi) setSession(await api.session())
    })
    const readInvite = () => setInvite(new URLSearchParams(location.hash.slice(1)).get('invite'))
    window.addEventListener('hashchange', readInvite)
    return () => window.removeEventListener('hashchange', readInvite)
  }, [])

  useEffect(() => {
    if (!session?.member) return
    const member = session.member
    const clear = () => setSession({ ...session, member: null, familyName: null })
    let active = true
    async function check() {
      if (document.hidden) return
      const current = await api.session().catch(() => undefined)
      if (active && current && (current.member?.id !== member.id || current.member.role !== member.role))
        setSession(current)
    }
    function imageFailed(event: Event) {
      if (event.target instanceof HTMLImageElement && event.target.getAttribute('src')?.startsWith('/api/'))
        void check()
    }
    window.addEventListener('session-ended', clear)
    window.addEventListener('pageshow', check)
    document.addEventListener('visibilitychange', check)
    document.addEventListener('error', imageFailed, true)
    return () => {
      active = false
      window.removeEventListener('session-ended', clear)
      window.removeEventListener('pageshow', check)
      document.removeEventListener('visibilitychange', check)
      document.removeEventListener('error', imageFailed, true)
    }
  }, [session])

  if (session?.member && invite === null)
    return <Workspace key={session.member.id + session.member.role} member={session.member} session={session} />
  return <CookbookCover session={session} invite={invite} loadError={error} />
}

createRoot(document.getElementById('root')!).render(<App />)
