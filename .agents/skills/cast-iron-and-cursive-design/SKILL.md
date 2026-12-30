---
name: cast-iron-and-cursive-design
description: Design, build or review Cast Iron & Cursive client screens and interactions. Use for new features, responsive layouts, visual updates and changes to shared UI.
---

# Design for the family cookbook

## Start with the family’s task

Use the [design principles](../../../docs/DESIGN.md) to decide what deserves attention for this task. Keep contributing simple for the relative least comfortable with technology.

Choose the person using the screen and the next action they need. Look at the [landing page](../../../src/client/src/CookbookCover.tsx) for the visual identity and the [cookbook](../../../src/client/src/RecipeBook.tsx) for how it works with family content. Sketch the narrow layout first. Decide what deserves more room on desktop, such as the original card beside an organizer’s corrections.

## Make the code carry the design

- Start with [theme.css](../../../src/client/src/theme.css). Let semantic headings, labels and buttons inherit their defaults. Use `.primary` for the main action and `.plain` for quieter choices. Use sentence case and name the outcome, such as “Save draft” or “Submit for review”.
- Reuse the [workspace shell](../../../src/client/src/main.tsx) and [artwork](../../../src/client/src/Artwork.tsx). Keep gingham at the page edge. Use `.stitched` where a group benefits from the blue fabric treatment. Give the recipe and photographs priority. Make sure the page works without a story.
- Use Fraunces for titles, blue Caveat handwriting for short credits and captions, and the body face for amounts, instructions and controls. Keep “Recipe by” and “Submitted by” distinct. When a dish photo is missing, let type and spacing carry the layout. Keep the whole original visible when checking a source.
- Extend a shared component or theme rule when the same choice belongs on multiple screens. Keep view-specific layout near its feature. Reuse the theme variables for color and type. Change the defaults there when the visual identity evolves.

## Find the right place to make a change

- The shared shell uses `.book-shell` and `.brand`. Keep the signed-in navigation in one place. Use `--page-width` and `--gutter` to align new screens with the existing pages.
- For a new reader view, follow [reader.css](../../../src/client/src/reader.css). Use `.byline` for a short attribution and `DishCaption` when pointing to a dish. For browsing, [cookbook.css](../../../src/client/src/cookbook.css) turns the same recipe entries into compact rows on phones.
- For input and review, start with `.sheet`, `.sheet-heading`, `.hint` and `.actions` in [forms.css](../../../src/client/src/forms.css). Let the available space in the form determine when fields stack. See [photos.css](../../../src/client/src/photos.css) for desktop comparison and mobile originals.

## Review in context

Follow the affected [verification journey](../verify-cast-iron-and-cursive/features/README.md). Compare fresh screenshots with a neighboring screen on desktop and phone. Try the action by touch and keyboard, then return to the list. Check focus, active filters and any unsaved work.

Stress the layout with relevant synthetic cases such as an empty cookbook, a long title, missing artwork or a two-sided recipe card. At 320 CSS pixels and 200% zoom, look for clipped fractions, obscured actions and sideways scrolling. Fix the cause and repeat the affected interaction. For recipe displays, check [recipe fidelity](../verify-recipe-fidelity/SKILL.md).
