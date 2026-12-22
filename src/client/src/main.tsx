import { createRoot } from 'react-dom/client'
import '@fontsource/fraunces/latin-600.css'
import '@fontsource/caveat/latin-500.css'
import './cover.css'
import rollingPin from './rolling-pin.svg'

function CookbookCover() {
  return (
    <main>
      <p className="edition">Family cookbook</p>
      <img src={rollingPin} width="280" height="122" alt="" />
      <h1>Flour &amp; Ink</h1>
      <p className="note">Recipes worth passing down</p>
    </main>
  )
}

createRoot(document.getElementById('root')!).render(<CookbookCover />)
