import skillet from './artwork/skillet.svg'
import cards from './artwork/cards.webp'
import biscuits from './artwork/biscuits.webp'
import cornbread from './artwork/cornbread.webp'
import crisp from './artwork/apple-crisp.webp'
import lemonade from './artwork/lemonade.webp'
import cobbler from './artwork/cobbler.webp'
import pie from './artwork/pecan-pie.webp'
import salad from './artwork/tomato-salad.webp'

export function Wordmark() {
  return <>
    <img className="skillet" src={skillet} alt="" width="76" height="62" />
    <span>Cast Iron <span className="amp">&amp;</span> Cursive</span>
  </>
}

export const peachCobbler = /\bpeach cobbler\b/i
const illustrations: [RegExp, string][] = [
  [peachCobbler, cobbler],
  [/\bbiscuits?\b/i, biscuits],
  [/\bcornbread\b/i, cornbread],
  [/\bapple crisp\b/i, crisp],
  [/\bpeach lemonade\b/i, lemonade],
  [/\bpecan pie\b/i, pie],
  [/\btomato salad\b/i, salad],
]

export function Illustration({ title = '' }: { title?: string }) {
  const src = illustrations.find(([match]) => match.test(title))?.[1] ?? cards
  return <img className="illustration" src={src} width="384" height="256" alt="" />
}

export function Book() {
  return <svg viewBox="0 0 48 40" aria-hidden="true">
    <path d="M24 10Q16 3 4 5v27q12-2 20 4 9-6 20-4V5q-12-2-20 5v26"/>
    <path d="M10 12q5 0 9 2m-9 5q5 0 9 2m10-7q4-2 9-2m-9 9q4-2 9-2"/>
  </svg>
}

export function DishCaption({ children }: { children: string }) {
  return <figcaption className="dish-caption">
    <svg viewBox="0 0 80 46" aria-hidden="true">
      <path d="M76 39Q19 47 8 6M3 23Q5 11 8 4L25 15"/>
    </svg>
    {children}
  </figcaption>
}
