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

export function Illustration({ title }: { title?: string }) {
  const src = title === undefined ? cobbler : illustrations.find(([match]) => match.test(title))?.[1] ?? cards
  return <img className="illustration" src={src} width="384" height="256" alt="" />
}
