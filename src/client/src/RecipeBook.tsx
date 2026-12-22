import { useEffect, useState } from 'react'
import { api, useRequest, type Collection, type Member, type Recipe } from './api'
import rollingPin from './rolling-pin.svg'

type Page = keyof Collection | 'add'
type Navigation = (next: Page, message?: string) => void
type BookProps = {
  page: Page
  member: Member
  navigate: Navigation
  onDirty: () => void
}
const statuses = {
  draft: 'Draft', pending: 'Pending', approved: 'Approved', returned: 'Returned', archived: 'Archived',
}

function RecipePage({ recipe, back }: { recipe: Recipe; back: () => void }) {
  return (
    <article>
      <button className="plain" onClick={back}>Back to recipes</button>
      <p className="section">{recipe.section}</p>
      <h2>{recipe.title}</h2>
      <p className="byline">Recipe by {recipe.author}</p>
      <p>Submitted by {recipe.submitter}</p>
      {recipe.reason && <p className="slip">{recipe.reason}</p>}
      {(recipe.yield || recipe.timing || recipe.temperature) && <dl>
        {recipe.yield && <div><dt>Yield</dt><dd>{recipe.yield}</dd></div>}
        {recipe.timing && <div><dt>Timing</dt><dd>{recipe.timing}</dd></div>}
        {recipe.temperature && <div><dt>Temperature</dt><dd>{recipe.temperature}</dd></div>}
      </dl>}
      <div className="reading">
        <section><h3>Ingredients</h3><p>{recipe.ingredients}</p></section>
        <section><h3>Directions</h3><p>{recipe.directions}</p></section>
      </div>
      {recipe.story && <section className="slip"><h3>Family story</h3><p>{recipe.story}</p></section>}
    </article>
  )
}

type Decision = 'save' | 'submit' | 'approve' | 'return' | 'archive'
const results = {
  save: 'Draft saved.', submit: 'Submitted for review.', approve: 'Recipe approved.',
  return: 'Returned to the contributor.', archive: 'Recipe archived.',
}

function Editor({ recipe, reviewing, member, navigate, onDirty }: {
  recipe?: Recipe
  reviewing?: boolean
} & Omit<BookProps, 'page'>) {
  const [id] = useState(() => recipe?.id ?? crypto.randomUUID())
  const { run, busy, error } = useRequest()
  const [reason, setReason] = useState('')
  const destination = reviewing ? 'pending' : 'mine'

  async function write(form: HTMLFormElement, action: Decision) {
    const fields = action === 'return' || action === 'archive'
      ? { reason }
      : Object.fromEntries(new FormData(form))
    await api<Recipe>('/api/recipes/' + id, 'PUT', {
      ...fields, version: recipe?.version ?? 0, action,
    })
    navigate(destination, results[action])
  }

  return (
    <form onChange={onDirty} onSubmit={event => {
      event.preventDefault()
      const form = event.currentTarget
      const action = (event.nativeEvent as SubmitEvent).submitter?.getAttribute('value') as Decision | null
      if (action) run(() => write(form, action))
    }}>
      <h2>{reviewing ? 'Review recipe' : recipe ? 'Edit recipe' : 'Add recipe'}</h2>
      <p>Submitted by {recipe?.submitter ?? member.name}</p>
      {!reviewing && <p className="hint">Fill in the title, ingredients and directions to submit, or save a draft at any time.</p>}
      {recipe?.reason && <div className="slip"><strong>Organizer’s note</strong><p>{recipe.reason}</p></div>}
      <fieldset disabled={busy}>
        {reviewing && <button type="submit" disabled hidden />}
        <div className="pair">
          <label>Title<input name="title" required maxLength={200} defaultValue={recipe?.title} /></label>
          <label>Recipe by<input name="author" maxLength={200} defaultValue={recipe?.author ?? member.name} /></label>
        </div>
        <div className="pair">
          <label>Ingredients<textarea name="ingredients" rows={6} required maxLength={20000}
            placeholder="One ingredient per line" defaultValue={recipe?.ingredients} /></label>
          <label>Directions<textarea name="directions" rows={6} required maxLength={20000}
            placeholder="One step per line" defaultValue={recipe?.directions} /></label>
        </div>
        <div className="facts">
          <label>Section<input name="section" maxLength={200} defaultValue={recipe?.section} placeholder="e.g. Desserts" /></label>
          <label>Yield<input name="yield" maxLength={200} defaultValue={recipe?.yield} placeholder="e.g. 8 slices" /></label>
          <label>Temperature<input name="temperature" maxLength={200} defaultValue={recipe?.temperature} /></label>
          <label>Timing<input name="timing" maxLength={200} defaultValue={recipe?.timing} /></label>
        </div>
        <label>Family story<textarea name="story" maxLength={20000} rows={3} defaultValue={recipe?.story} /></label>
        {reviewing && (
          <div className="slip">
            <label>Reason<textarea rows={2} maxLength={1000} value={reason} onChange={e => setReason(e.target.value)} /></label>
            <p>Give a reason when returning a recipe. Only approval saves your edits.</p>
          </div>
        )}
        {error && <p role="alert">{error}</p>}
        <div className="actions">
          {reviewing ? <>
            <button className="primary" value="approve">Approve</button>
            <button value="return" formNoValidate disabled={!reason.trim()}>Return</button>
            <button value="archive" formNoValidate>Archive</button>
          </> : <>
            <button value="save" formNoValidate>Save draft</button>
            <button className="primary" value="submit">Submit for review</button>
            <button type="button" className="plain" onClick={() => navigate('mine')}>Cancel</button>
          </>}
        </div>
      </fieldset>
    </form>
  )
}

export function RecipeBook({ page, member, navigate, onDirty }: BookProps) {
  const [book, setBook] = useState<Collection>()
  const [selected, setSelected] = useState<Recipe>()
  const { run, error } = useRequest()

  useEffect(() => {
    if (page !== 'add') run(async () => setBook(await api<Collection>('/api/recipes')))
  }, [page])

  const props = { member, navigate, onDirty }
  if (page === 'add') return <Editor {...props} />
  if (error) return <p role="alert">{error} <button onClick={() => navigate(page)}>Retry</button></p>
  if (!book) return <p role="status">Opening the cookbook…</p>
  const rows = book[page]

  if (page === 'pending') {
    if (!rows.length) return <h2>Nothing to review</h2>
    return <>
      <p className="section">{rows.length} pending</p>
      {rows.length > 1 && <details>
        <summary>Coming up</summary>
        <ol>{rows.slice(1).map(item => <li key={item.id}>{item.title} · {item.submitter}</li>)}</ol>
      </details>}
      <Editor {...props} recipe={rows[0]} reviewing />
    </>
  }

  if (selected) {
    if (page === 'mine' && selected.status !== 'pending' && selected.status !== 'archived')
      return <Editor {...props} recipe={selected} />
    return <RecipePage recipe={selected} back={() => setSelected(undefined)} />
  }
  return (
    <>
      <h2>{page === 'mine' ? 'My recipes' : 'Cookbook'}</h2>
      {rows.length === 0 ? (
        <div className="empty">
          <img src={rollingPin} width="210" height="92" alt="" />
          <p className="byline">Every cookbook starts with one recipe.</p>
          <p>{page === 'mine' ? 'Save a draft or send a recipe for review.' : 'Approved recipes will appear here.'}</p>
        </div>
      ) : (
        <div className="cards">
          {rows.map(recipe => (
            <button key={recipe.id} aria-label={recipe.title || 'Untitled recipe'}
              onClick={() => { setSelected(recipe); window.scrollTo(0, 0) }}>
              <span className="section">{recipe.section || 'Unfiled'}</span>
              <strong>{recipe.title || 'Untitled recipe'}</strong>
              <span>By {recipe.author || recipe.submitter}</span>
              {page === 'mine' && <span className="stamp">{statuses[recipe.status]}</span>}
            </button>
          ))}
        </div>
      )}
    </>
  )
}
