import { useEffect, useRef, useState, type ChangeEvent } from 'react'
import { api, type Photo } from './api'
import './photos.css'

const labels = { card: 'Recipe card', dish: 'Dish photo', family: 'Family photo' }
const formats = ['image/jpeg', 'image/png', 'image/webp']

function selectedFile(file: File) {
  if (file.type) return file
  const extension = file.name.split('.').pop()?.toLowerCase()
  const type = extension === 'jpg' ? 'image/jpeg' : 'image/' + extension
  return new File([file], file.name, { type })
}

function Preview({ id, photo, label }: { id: string; photo: Photo; label: string }) {
  const [failed, setFailed] = useState(false)
  const url = api.photo(id, photo)
  return <a className="print" href={url + '?original=true'} target="_blank" rel="noopener noreferrer"
    aria-label={`Open original ${label} in a new tab`}>
    {failed ? 'Preview unavailable. Open original.' :
      <img src={url} alt={photo.caption || label} onError={() => setFailed(true)} />}
  </a>
}

export function Gallery({ id, photos }: { id: string; photos: Photo[] }) {
  const [index, select] = useState(0)
  const photo = photos[index]
  const label = labels[photo.kind]
  return <section className="gallery" aria-label="Recipe photos">
    <div className="gallery-title">
      <h3>{label}</h3>
      <span className="section">{index + 1} of {photos.length}</span>
    </div>
    <Preview key={photo.id} id={id} photo={photo} label={label} />
    {photo.caption && <p className="byline">{photo.caption}</p>}
    <div className="gallery-nav">
      <button type="button" aria-label="Previous photo" disabled={!index} onClick={() => select(index - 1)}>←</button>
      <a href={api.photo(id, photo) + '?original=true'} target="_blank" rel="noopener noreferrer">Open original ↗</a>
      <button type="button" aria-label="Next photo" disabled={index === photos.length - 1}
        onClick={() => select(index + 1)}>→</button>
    </div>
  </section>
}

export type UploadState = 'idle' | 'uploading' | 'interrupted'
type Upload = { file: File; key: string; skipping?: boolean }
type EditorProps = {
  id: string
  version: number
  photos: Photo[]
  setUploadState: (state: UploadState) => void
  onDirty: (dirty: boolean) => void
  update: (next: Photo[], revision: number) => void
}

export function PhotoEditor({ id, version, photos, setUploadState, onDirty, update }: EditorProps) {
  const camera = useRef<HTMLInputElement>(null)
  const gallery = useRef<HTMLInputElement>(null)
  const [remaining, setRemaining] = useState<Upload[]>([])
  const [notice, setNotice] = useState('')
  const [error, setError] = useState('')
  const active = useRef<AbortController | null>(null)
  useEffect(() => () => active.current?.abort(), [])

  function change(next: Photo[]) {
    onDirty(true)
    setNotice('')
    update(next, version)
  }

  function move(index: number, offset: number) {
    const next = [...photos]
    next.splice(index + offset, 0, ...next.splice(index, 1))
    change(next)
  }

  function choose(event: ChangeEvent<HTMLInputElement>) {
    event.stopPropagation()
    const files = Array.from(event.target.files ?? [], selectedFile)
    event.target.value = ''
    if (!files.length) return
    if (files.length + photos.length > 12) {
      setError('Choose fewer photos. A recipe can hold up to 12.')
      return
    }
    void upload(files.map(file => ({ file, key: crypto.randomUUID() })), true)
  }

  async function upload(queue: Upload[], saveDraft = false) {
    const controller = new AbortController()
    active.current = controller
    let revision = version
    let draftSaved = !saveDraft
    let attached = photos
    setError('')
    setNotice('Saving draft…')
    setUploadState('uploading')
    try {
      if (saveDraft) {
        const fields = Object.fromEntries(new FormData(gallery.current!.form!))
        const draft = await api.change(id, { ...fields, action: 'save', version, photos })
        revision = Number(draft.version)
        draftSaved = true
        update(attached, revision)
        onDirty(false)
      }
      while (queue.length) {
        const { file, key, skipping } = queue[0]
        if (skipping) {
          setNotice('Skipping photo…')
          const draft = await api.skip(id, revision, key, controller.signal)
          revision = Number(draft.version)
        } else {
          setNotice(`Saving photo ${attached.length + 1} of ${attached.length + queue.length}…`)
          if (!formats.includes(file.type) || !file.size || file.size > 12 * 1024 * 1024)
            throw new Error('Choose a JPEG, PNG or WebP photo up to 12 MB.')
          const result = await api.upload(id, revision, key, 'card', file, controller.signal)
          revision = Number(result.version)
          attached = [...attached, result.photos[result.photos.length - 1]]
        }
        update(attached, revision)
        queue = queue.slice(1)
      }
      setRemaining([])
      setUploadState('idle')
      setNotice(attached.length ? 'Photos saved to your draft.' : 'Photo skipped.')
    } catch (e) {
      if (controller.signal.aborted) return
      setNotice('')
      setRemaining(draftSaved ? queue : [])
      setUploadState(draftSaved ? 'interrupted' : 'idle')
      const message = e instanceof Error && !(e instanceof TypeError) ? e.message : 'Connection interrupted.'
      setError(draftSaved ? `${message} ${queue.length} awaiting confirmation. Completed photos are safe.` :
        `${message} Check your draft before choosing the photos again.`)
    }
  }

  return <section className="photo-editor stitched" aria-label="Recipe photos">
    <div className="photo-tools">
      <div>
        <h3>Photos <small>Optional</small></h3>
        <p className="hint">Add both sides of a card, a dish or a family memory.</p>
      </div>
      <div className="actions">
        <input ref={camera} hidden type="file" capture="environment" accept={formats.join(',')} onChange={choose} />
        <input ref={gallery} hidden type="file" multiple accept={formats.join(',')} onChange={choose} />
        <button type="button" disabled={!!remaining.length || photos.length >= 12} onClick={() => camera.current?.click()}>Take photo</button>
        <button type="button" disabled={!!remaining.length || photos.length >= 12} onClick={() => gallery.current?.click()}>Choose photos</button>
      </div>
    </div>
    <small>Adding photos saves a draft. Up to 12 JPEG, PNG or WebP files, 12 MB each.</small>
    {photos.length > 0 && <small>Approved photos are shared with your family, including any location data in the originals.</small>}
    {notice && <p role="status">{notice}</p>}
    {error && <div role="alert" id="photo-recovery">{error}
      {remaining.length > 0 && <div className="actions">
        {!remaining[0].skipping && <button type="button" onClick={() => upload(remaining)}>Retry upload</button>}
        <button type="button" onClick={() => upload([{ ...remaining[0], skipping: true }, ...remaining.slice(1)])}>
          {remaining[0].skipping ? 'Retry skip' : 'Skip this photo'}
        </button>
      </div>}
    </div>}
    {photos.map((photo, i) => {
      function edit(fields: Partial<Photo>) {
        change(photos.map(item => item === photo ? { ...photo, ...fields } : item))
      }
      return <div key={photo.id} className="photo-row">
        <Preview id={id} photo={photo} label={`photo ${i + 1}`} />
        <div>
          <label>Photo {i + 1}
            <select value={photo.kind} onChange={event => edit({ kind: event.target.value as Photo['kind'] })}>
              {Object.entries(labels).map(([kind, label]) => <option key={kind} value={kind}>{label}</option>)}
            </select>
          </label>
          <div className="actions">
            <button type="button" disabled={!i} aria-label={`Move photo ${i + 1} up`} onClick={() => move(i, -1)}>↑</button>
            <button type="button" disabled={i === photos.length - 1} aria-label={`Move photo ${i + 1} down`} onClick={() => move(i, 1)}>↓</button>
            <button type="button" className="plain" aria-label={`Remove photo ${i + 1}`}
              onClick={() => change(photos.filter(item => item !== photo))}>Remove</button>
          </div>
        </div>
        <label>Caption<input value={photo.caption} maxLength={300} onChange={event => edit({ caption: event.target.value })} /></label>
      </div>
    })}
  </section>
}
