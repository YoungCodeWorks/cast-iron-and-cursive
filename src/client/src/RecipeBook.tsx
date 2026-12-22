import { useEffect, useState } from 'react'
import { api, useRequest, type Collection, type Member, type Recipe, type RecipeChange } from './api'
import { Illustration, peachCobbler } from './Artwork'
import { Gallery, PhotoEditor, type UploadState } from './Photos'

type Page = keyof Collection | 'add'
type Navigation = (next: Page, message?: string) => void
type BookProps = {
  page: Page
  member: Member
  navigate: Navigation
  onDirty: (dirty: boolean) => void
}
const statuses = {
  draft: 'Draft', pending: 'Pending', approved: 'Approved', returned: 'Returned', archived: 'Archived',
}

function Dish({ recipe }: { recipe: Recipe }) {
  const [failed, setFailed] = useState(false)
  const dish = recipe.photos?.find(photo => photo.kind === 'dish')
  return dish && !failed
    ? <img className="dish" src={api.photo(recipe.id, dish)} alt={dish.caption} onError={() => setFailed(true)} />
    : <Illustration title={recipe.title} />
}

function RecipePage({ recipe, back }: { recipe: Recipe; back: () => void }) {
  return (
    <article className="sheet">
      <button className="plain back" onClick={back}><span aria-hidden="true">← </span>Back to recipes</button>
      <div className="recipe-heading">
        <div>
          <p className="section">{recipe.section}</p>
          <h2>{recipe.title}</h2>
          {recipe.author && <p className="byline">Recipe by {recipe.author}</p>}
          <p className="credit">Submitted by {recipe.submitter}</p>
        </div>
        <Dish recipe={recipe} />
      </div>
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
      {!!recipe.photos?.length && <Gallery id={recipe.id} photos={recipe.photos} />}
    </article>
  )
}

type Decision = RecipeChange['action']
const results = {
  save: 'Draft saved.', submit: 'Submitted for review.', approve: 'Recipe approved.',
  return: 'Returned to the contributor.', archive: 'Recipe archived.',
}

function Editor({ recipe, reviewing, member, navigate, onDirty }: {
  recipe?: Recipe
  reviewing?: boolean
} & Omit<BookProps, 'page'>) {
  const [id] = useState(() => recipe?.id ?? crypto.randomUUID())
  const [version, setVersion] = useState(Number(recipe?.version ?? 0))
  const [photos, setPhotos] = useState(recipe?.photos ?? [])
  const needsText = reviewing || !photos.some(photo => photo.kind === 'card')
  const [uploadState, setUploadState] = useState<UploadState>('idle')
  const [changed, setChanged] = useState(false)
  useEffect(() => onDirty(changed || uploadState !== 'idle'), [changed, uploadState, onDirty])
  const { run, busy, error } = useRequest()
  const [reason, setReason] = useState('')
  const destination = reviewing ? 'pending' : 'mine'

  async function write(form: HTMLFormElement, action: Decision) {
    const fields = action === 'return' || action === 'archive'
      ? { reason }
      : Object.fromEntries(new FormData(form))
    await api.change(id, {
      ...fields, version, action, photos,
    })
    navigate(destination, results[action])
  }

  return (
    <form className="sheet" onChange={() => setChanged(true)} onSubmit={event => {
      event.preventDefault()
      const form = event.currentTarget
      const action = (event.nativeEvent as SubmitEvent).submitter?.getAttribute('value') as Decision | null
      if (action && uploadState === 'idle') run(() => write(form, action))
    }}>
      <h2>{reviewing ? 'Review recipe' : recipe ? 'Edit recipe' : 'Add recipe'}</h2>
      <p className="credit">Submitted by {recipe?.submitter ?? member.name}</p>
      {!reviewing && <p className="hint">Add a title and a recipe card, or type the ingredients and directions. You can save a draft at any time.</p>}
      {reviewing && (!recipe?.ingredients.trim() || !recipe.directions.trim()) &&
        <p className="slip">Check the card and fill in the missing recipe text before approval. Return it for clarification if anything is unclear.</p>}
      {recipe?.reason && <div className="slip"><strong>Organizer’s note</strong><p>{recipe.reason}</p></div>}
      <fieldset disabled={busy || uploadState === 'uploading'} className={reviewing && photos.length ? 'comparison' : ''}>
        {reviewing && <button type="submit" disabled hidden />}
        {reviewing ? photos.length > 0 && <Gallery id={id} photos={photos} /> :
          <PhotoEditor id={id} version={version} photos={photos} onDirty={setChanged} setUploadState={setUploadState}
            update={(next, revision) => {
              setPhotos(next)
              setVersion(revision)
            }} />}
        <div>
          <div className="pair">
            <label>Title<textarea name="title" required rows={1} maxLength={200} defaultValue={recipe?.title} /></label>
            <label>Recipe by<input name="author" maxLength={200} defaultValue={recipe?.author ?? member.name} /></label>
          </div>
          <div className="pair">
            <label>Ingredients<textarea name="ingredients" rows={6} required={needsText} maxLength={20000}
              placeholder="One ingredient per line" defaultValue={recipe?.ingredients} /></label>
            <label>Directions<textarea name="directions" rows={6} required={needsText} maxLength={20000}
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
          {uploadState === 'interrupted' && <p className="hint">
            <a href="#photo-recovery">Retry or skip the interrupted photo</a> before saving or submitting.
          </p>}
          <div className="actions">
            {reviewing ? <>
              <button className="primary" value="approve">Approve</button>
              <button value="return" formNoValidate disabled={!reason.trim()}>Return</button>
              <button value="archive" formNoValidate>Archive</button>
            </> : <>
              <button value="save" formNoValidate disabled={uploadState !== 'idle'}>Save draft</button>
              <button className="primary" value="submit" disabled={uploadState !== 'idle'}>Submit for review</button>
              <button type="button" className="plain" onClick={() => navigate('mine')}>Cancel</button>
            </>}
          </div>
        </div>
      </fieldset>
    </form>
  )
}

function RecipeIndex({ rows, mine, open, selected }: {
  rows: Recipe[]
  mine: boolean
  open: (recipe?: Recipe) => void
  selected?: Recipe
}) {
  const [section, setSection] = useState<string | null>(null)
  if (selected) return <RecipePage recipe={selected} back={() => open()} />
  const sections = [...new Set(rows.map(r => r.section))].sort((a, b) => a.localeCompare(b))
  const featured = rows.find(r => peachCobbler.test(r.title))
  const visible = section === null ? rows : rows.filter(r => r.section === section)
  return <>
    {!mine && <section className="feature framed">
      <div>
        <p className="byline">From our kitchen <span aria-hidden="true">♡</span></p>
        <h2>{featured?.title ?? 'Recipes worth passing down'}</h2>
        {featured && <button onClick={() => open(featured)}>View recipe <span aria-hidden="true">→</span></button>}
      </div>
      <Illustration />
    </section>}
    <div className="index-heading">
      <h2>{mine ? 'My recipes' : 'Cookbook'}</h2>
      {!mine && sections.length > 1 && <div className="sections" role="group" aria-label="Recipe sections">
        <button aria-pressed={section === null} onClick={() => setSection(null)}>All</button>
        {sections.map(value =>
          <button key={value} aria-pressed={section === value} onClick={() => setSection(value)}>{value || 'Unfiled'}</button>
        )}
      </div>}
    </div>
    {rows.length === 0 ? (
      <div className="sheet empty">
        <Illustration title="" />
        <p className="byline">Every cookbook starts with one recipe.</p>
        <p>{mine ? 'Save a draft or send a recipe for review.' : 'Approved recipes will appear here.'}</p>
      </div>
    ) : (
      <div className="cards">
        {visible.map(recipe => (
          <button key={recipe.id} aria-label={recipe.title || 'Untitled recipe'} onClick={() => open(recipe)}>
            <Dish recipe={recipe} />
            <span className="section">{recipe.section || 'Unfiled'}</span>
            <strong>{recipe.title || 'Untitled recipe'}</strong>
            <span className="byline">By {recipe.author || recipe.submitter}</span>
            {mine && <span className="stamp">{statuses[recipe.status]}</span>}
          </button>
        ))}
      </div>
    )}
  </>
}

export function RecipeBook({ page, member, navigate, onDirty, onPending }: BookProps & { onPending: (count: number) => void }) {
  const [book, setBook] = useState<Collection>()
  const [selected, setSelected] = useState<Recipe>()
  const { run, error } = useRequest()

  useEffect(() => {
    let active = true
    if (page !== 'add') run(async () => {
      const collection = await api.recipes()
      if (active) {
        setBook(collection)
        onPending(collection.pending.length)
      }
    })
    return () => { active = false }
  }, [page, onPending])

  const props = { member, navigate, onDirty }
  if (page === 'add') return <Editor {...props} />
  if (error) return <p role="alert">{error} <button onClick={() => navigate(page)}>Retry</button></p>
  if (!book) return <p role="status">Opening the cookbook…</p>
  const rows = book[page]

  if (page === 'pending') {
    if (!rows.length) return <h2 className="sheet empty">Nothing to review</h2>
    return <>
      <p className="section">{rows.length} pending</p>
      {rows.length > 1 && <details>
        <summary>Coming up</summary>
        <ol>{rows.slice(1).map(item => <li key={item.id}>{item.title} · {item.submitter}</li>)}</ol>
      </details>}
      <Editor {...props} recipe={rows[0]} reviewing />
    </>
  }

  function select(recipe?: Recipe) {
    setSelected(recipe)
    window.scrollTo(0, 0)
  }
  if (selected && page === 'mine' && selected.status !== 'pending' && selected.status !== 'archived')
    return <Editor {...props} recipe={selected} />
  return <RecipeIndex rows={rows} mine={page === 'mine'} selected={selected} open={select} />
}
