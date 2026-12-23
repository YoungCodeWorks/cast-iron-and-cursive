import { useRef } from 'react'
import { api, useRequest, type Session } from './api'
import { Book, DishCaption, Illustration, Wordmark } from './Artwork'
import cover from './artwork/cover.webp'
import './landing.css'

export function CookbookCover({ session, invite, openBook, loadError }: {
  session?: Session
  loadError?: string
  invite: string | null
  openBook?: () => void
}) {
  const { run, busy, error } = useRequest()
  const failed = new URLSearchParams(location.search).get('auth') === 'failed'
  const signedIn = session?.member
  const sample = useRef<HTMLDialogElement>(null)
  const steps = useRef<HTMLElement>(null)
  const faq = useRef<HTMLElement>(null)

  async function preview(role: 'organizer' | 'contributor') {
    await api.preview(role)
    location.replace('/')
  }

  async function accept() {
    await api.accept({ token: invite })
    history.replaceState(null, '', '/')
    location.reload()
  }

  async function signOut() {
    await api.logout()
    location.reload()
  }

  const sampleOnly = !openBook && invite === null && !session?.preview && !session?.googleEnabled
  const sampleButton = (
    <button className={sampleOnly ? 'primary' : 'sample'} onClick={() => sample.current?.showModal()}>
      <Book /> View sample recipe
    </button>
  )

  function show(section: HTMLElement | null) {
    section?.focus({ preventScroll: true })
    section?.scrollIntoView()
  }

  return (
    <main className="book-shell landing">
      <div className="topline">
        <h1 className="brand"><Wordmark /></h1>
        <nav aria-label="About the cookbook">
          <button onClick={() => show(steps.current)}>How it works</button>
          <button onClick={() => show(faq.current)}>FAQ</button>
          {!sampleOnly && sampleButton}
        </nav>
      </div>

      <section className="intro">
        <div>
          <h2>Recipes worth passing down.</h2>
          <p>Gather your family’s handwritten recipes, photos and kitchen stories in one private cookbook.</p>
          <div className="welcome">
            {sampleOnly && sampleButton}
            {openBook && <>
              <button className="primary" onClick={openBook}><Book /> Open cookbook</button>
              <button className="plain" disabled={busy} onClick={() => run(signOut)}>Sign out</button>
            </>}
            {!signedIn && session?.preview && invite === null && <>
              <button className="primary" disabled={busy} onClick={() => run(() => preview('organizer'))}>Enter as organizer</button>
              <button disabled={busy} onClick={() => run(() => preview('contributor'))}>Enter as contributor</button>
              {session.descopeEnabled && <>
                <a className="primary" href="/auth/descope">Sign in with email</a>
                <p>First time? Enter as organizer and invite yourself. After accepting, choose Link email in your account.</p>
                <details className="preview-callback">
                  <summary>Descope setup</summary>
                  <label>Approved redirect URL<input readOnly value={location.origin + '/auth/descope/callback'}
                    onFocus={event => event.target.select()} /></label>
                </details>
              </>}
              <p>Local preview. Changes reset with the sample database.</p>
            </>}
            {session && invite !== null && (signedIn ? <>
              <p>Signed in as {signedIn.name}. Sign out to accept this invitation.</p>
              <button disabled={busy} onClick={() => run(signOut)}>Sign out</button>
              <a href="/">Back to cookbook</a>
            </> : <>
              <button className="primary" disabled={busy} onClick={() => run(accept)}>Accept invitation</button>
              <p>Join on this device. You don’t need a Google account.</p>
            </>)}
            {!signedIn && session?.googleEnabled && invite === null && <>
              <a className="primary" href="/auth/google"><Book /> Sign in with Google</a>
              <p>First visit? Open the invitation from your organizer.</p>
            </>}
          </div>
          {failed && <p role="alert">Google sign-in failed. Check your account or ask for a new invitation.</p>}
          {session?.descopeEnabled && new URLSearchParams(location.search).get('auth') === 'email-failed' &&
            <p role="alert">We couldn’t sign you in. Use the email you linked or open your invitation first.</p>}
          {error && <p role="alert">{error}</p>}
          {loadError && <p role="alert">{loadError} <button onClick={() => location.reload()}>Retry</button></p>}
        </div>
        <figure>
          <img src={cover} width="1456" height="1080" alt="" fetchPriority="high" />
          <DishCaption>Mammaw Arlene's Peach Cobbler</DishCaption>
        </figure>
      </section>

      <section className="steps stitched" ref={steps} tabIndex={-1} aria-labelledby="process">
        <h2 id="process">How it works</h2>
        <div>
          <article>
            <Cards />
            <h3>Collect the originals</h3>
            <p>Snap a photo of a recipe card or type it in. Add the cook’s name and a memory from your table.</p>
          </article>
          <article>
            <Pencil />
            <h3>Check the details</h3>
            <p>Your organizer compares the recipe with the original and asks about any unclear measurements.</p>
          </article>
          <article>
            <Book />
            <h3>Share the cookbook</h3>
            <p>Everyone you invite can cook from the approved recipe and see the original card.</p>
          </article>
        </div>
      </section>

      <section className="questions" ref={faq} tabIndex={-1} aria-labelledby="questions">
        <h2 id="questions">Frequently asked questions</h2>
        <details>
          <summary>How do I join my family’s cookbook?</summary>
          <p>Ask your family organizer for an invitation. Open the link on your device and choose “Accept invitation”. If the link has expired, ask for a new one.</p>
        </details>
        <details>
          <summary>Who can see my recipes?</summary>
          <p>Your drafts are private. When you submit a recipe, your organizer can review it. Only members of your cookbook can see approved recipes and their photos.</p>
        </details>
        <details>
          <summary>Can I send just a photo of a recipe card?</summary>
          <p>Yes. Give the recipe a title and attach a photo as a recipe card. Your organizer can fill in the ingredients and directions before approving it.</p>
        </details>
        <details>
          <summary>Can I update an approved recipe?</summary>
          <p>Yes. Open My recipes to make changes. Your family can keep cooking from the previous version while your organizer reviews the edits.</p>
        </details>
      </section>

      <dialog className="example" ref={sample} aria-labelledby="example-title">
        <form method="dialog">
          <h2 id="example-title">Skillet Cornbread</h2>
          <button aria-label="Close sample recipe">×</button>
        </form>
        <p className="byline">Recipe by Aunt June</p>
        <p>Submitted by Sam</p>
        <Illustration title="Skillet Cornbread" />
        <p>Makes 8 wedges in 35 minutes</p>
        <h3>Ingredients</h3>
        <ul>
          <li>1 cup cornmeal</li>
          <li>1 cup flour</li>
          <li>1 tbsp baking powder</li>
          <li>½ tsp salt</li>
          <li>1 cup milk</li>
          <li>1 egg</li>
          <li>¼ cup melted butter</li>
        </ul>
        <h3>Directions</h3>
        <p>Set the oven to 400°F. Heat a greased 9-inch skillet in the oven.</p>
        <p>Mix dry ingredients. Whisk milk, egg and butter together and fold into the dry mixture.</p>
        <p>Pour into the hot skillet and bake until golden, 20–25 minutes.</p>
        <p className="byline">June always saved the crispiest wedge for the cook.</p>
      </dialog>
    </main>
  )
}

function Cards() {
  return <svg viewBox="0 0 48 40" aria-hidden="true">
    <path d="M4 12 3 7q0-2 2-2l30-3q2 0 2 2l.5 3M5 16q0-2 2-2l35-4q2 0 2 2l2 20q0 2-2 2L9 38q-2 0-2-2Z"/>
    <path d="m6 22 38-4M12 28l12-1.5M13 33l8-1m13-8c-5-5-9 3 1 6 8-6 2-11-1-6Z"/>
  </svg>
}

function Pencil() {
  return <svg viewBox="0 0 48 40" aria-hidden="true">
    <path d="M4 34q12-5 11 1t15-1q4-1 5 2M13 27l3-10L36 2q2-1 5 3t1 5L22 25Zm3-10 6 8m9-19 6 8m-18 7 15-11"/>
  </svg>
}
