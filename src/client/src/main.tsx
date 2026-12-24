import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource/fraunces/latin-600.css'
import '@fontsource/caveat/latin-500.css'
import './theme.css'
import './cookbook.css'
import './forms.css'
import { Book, Wordmark } from './Artwork'
import { CookbookCover } from './CookbookCover'
import { api, setActiveMember, useRequest, type Member, type Session } from './api'
import { Members } from './Members'
import { RecipeBook } from './RecipeBook'

const tabs = { published: 'Cookbook', mine: 'My recipes', pending: 'Review', members: 'Members' }
type Page = keyof typeof tabs | 'add' | 'cover' | 'choose'

function warnBeforeLeaving(event: BeforeUnloadEvent) {
  event.preventDefault()
}

function Workspace({ member, session }: { member: Member; session: Session }) {
  const cookbooks = session.cookbooks ?? []
  const [{ page, revision }, setView] = useState<{ page: Page; revision: number }>(() => ({
    page: cookbooks.length > 1 && new URLSearchParams(location.search).get('choose') === 'cookbook' ? 'choose' : 'published',
    revision: 0,
  }))
  const [dirty, setDirty] = useState(false)
  const [notice, setNotice] = useState('')
  const [pending, setPending] = useState(0)
  const [leaving, setLeaving] = useState(false)
  const account = useRef<HTMLDivElement>(null)
  const { run, busy, error } = useRequest()

  useEffect(() => {
    if (error) account.current?.showPopover()
  }, [error])

  useEffect(() => {
    if (!dirty) return
    window.addEventListener('beforeunload', warnBeforeLeaving)
    return () => window.removeEventListener('beforeunload', warnBeforeLeaving)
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
    await api.logout()
    reloadWorkspace()
  }

  async function selectCookbook(memberId: string) {
    if (dirty && !confirm('Discard your unsaved changes and switch cookbooks?')) return
    await api.selectCookbook({ memberId })
    reloadWorkspace()
  }

  function reloadWorkspace() {
    setLeaving(true)
    window.removeEventListener('beforeunload', warnBeforeLeaving)
    location.replace('/')
  }

  const choices = cookbooks.map(book => {
    const current = page !== 'choose' && book.memberId === member.id
    return <button key={book.memberId} disabled={busy || current} aria-current={current || undefined}
      onClick={() => run(() => selectCookbook(book.memberId))}>
      <Book />
      <span>
        <strong>{book.name}</strong>
        <small>{book.role}{current && ' (current)'}</small>
      </span>
    </button>
  })

  if (page === 'choose') return (
    <div className="book-shell workspace">
      <header className="masthead"><h1 className="brand"><Wordmark /></h1></header>
      <main>
        <section className="cookbook-picker stitched">
          <p className="section">Signed in as {member.name}</p>
          <h2>Choose a cookbook</h2>
          {error && <p role="alert">{error}</p>}
          {choices}
          <button className="plain" disabled={busy} onClick={() => run(signOut)}>Sign out</button>
        </section>
      </main>
    </div>
  )

  if (page === 'cover') return (
    <CookbookCover session={session} invite={null} openBook={() => navigate('published')} />
  )

  const initials = member.name.trim().split(/\s+/).slice(0, 2).map(part => part[0]).join('').toUpperCase()
  return (
    <div className="book-shell workspace" inert={busy || leaving}>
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
          <button className="avatar" aria-label={`Account for ${member.name}`} popoverTarget="account"
            title={cookbooks.length > 1 ? `${session.familyName} · Switch cookbook` : undefined}>
            {initials}
            {cookbooks.length > 1 && <svg viewBox="0 0 16 16" aria-hidden="true"><path d="m3 6 5 5 5-5" /></svg>}
          </button>
          <div ref={account} id="account" className="account" popover="auto" role="region" aria-label="Account">
            <strong>{member.name} ({member.role})</strong>
            {cookbooks.length > 1 ?
              <section className="cookbook-picker" aria-labelledby="switch-title">
                <h2 id="switch-title">Switch cookbook</h2>
                {choices}
              </section> :
              <div>{session.familyName}</div>}
            {!member.linked && session.descopeEnabled && <>
              <p className="guest-access">Link your email to reopen your drafts on another device. Descope will verify your address.</p>
              <a href="/auth/descope">Link email</a>
            </>}
            {!member.linked && session.googleEnabled && <>
              <p className="guest-access">Google is optional. If you sign out or switch devices, ask your organizer for a new link. Link Google now to sign back in on your own.</p>
              <a href="/auth/google">Link Google</a>
            </>}
            {error && <p role="alert">{error}</p>}
            <button className="plain" disabled={busy} onClick={() => run(signOut)}>Sign out</button>
          </div>
        </div>
      </header>
      <main key={revision}>
        {session.descopeEnabled && new URLSearchParams(location.search).get('auth') === 'email-failed' &&
          <p role="alert">Email verification didn’t finish. Your profile hasn’t changed. Try Link email again.</p>}
        {new URLSearchParams(location.search).get('auth') === 'failed' &&
          <p role="alert">Unable to link this Google account. Try again or contact your organizer.</p>}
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

function ConfirmEmail({ name, pending }: { name: string; pending: NonNullable<Session['pendingEmail']> }) {
  const { run, busy, error } = useRequest()

  async function finish(link: boolean) {
    if (link) await api.confirmEmail({ id: pending.id })
    else await api.cancelEmail()
    location.replace('/')
  }

  return <div className="book-shell workspace">
    <header className="masthead"><h1 className="brand"><Wordmark /></h1></header>
    <main>
      <section className="email-confirmation stitched">
        <p className="section">Local preview</p>
        <h2>Link email to {name}?</h2>
        <p>Signing in with <strong>{pending.email}</strong> will open this profile and its saved drafts on any device.</p>
        <p>Only continue if this is your email and your cookbook profile.</p>
        {error && <p role="alert">We couldn’t link this email. The request may have expired or the address may already be linked. Cancel to return to your profile.</p>}
        <div className="actions">
          <button disabled={busy} onClick={() => run(() => finish(false))}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => run(() => finish(true))}>Confirm email</button>
        </div>
      </section>
    </main>
  </div>
}

function App() {
  const [session, setSession] = useState<Session>()
  const [invite, setInvite] = useState(() => new URLSearchParams(location.hash.slice(1)).get('invite'))
  const { run, error } = useRequest()

  useLayoutEffect(() => setActiveMember(session?.member?.id), [session?.member?.id])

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
    const signedOut = { ...session, member: null, familyName: null, pendingEmail: null, cookbooks: null }
    let active = true
    async function check(event?: Event) {
      const denied = event?.type === 'session-denied'
      if (document.hidden && !denied) return
      const current = await api.session().catch(() => undefined)
      if (!active) return
      if (current) setSession(current)
      else if (denied) setSession(signedOut)
    }
    function imageFailed(event: Event) {
      if (event.target instanceof HTMLImageElement && event.target.getAttribute('src')?.startsWith('/api/'))
        void check()
    }
    window.addEventListener('session-denied', check)
    window.addEventListener('pageshow', check)
    document.addEventListener('visibilitychange', check)
    document.addEventListener('error', imageFailed, true)
    return () => {
      active = false
      window.removeEventListener('session-denied', check)
      window.removeEventListener('pageshow', check)
      document.removeEventListener('visibilitychange', check)
      document.removeEventListener('error', imageFailed, true)
    }
  }, [session])

  if (session?.member && session.pendingEmail && invite === null)
    return <ConfirmEmail name={session.member.name} pending={session.pendingEmail} />
  if (session?.member && invite === null)
    return <Workspace key={session.member.id + session.member.role} member={session.member} session={session} />
  return <CookbookCover session={session} invite={invite} loadError={error} />
}

createRoot(document.getElementById('root')!).render(<App />)
