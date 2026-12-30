---
name: verify-recipe-fidelity
description: Check that a recipe keeps its meaning, author credit and approved revision through transcription, editing, storage, display or print. Use when changing a path that reads, transforms or presents recipe content.
---

# Verify recipe fidelity

Trace a synthetic recipe through the changed path. Pick checks that apply to that path and record any unavailable stages. Use a fixed transcription for downstream tests. A simulated transcription establishes nothing about handwriting recognition accuracy.

## Establish the source

Use an existing synthetic fixture or make a two-sided card with distinct author and submitter. For example, credit the recipe to “Aunt A” and have “Cousin B” submit it.

| Side | Source text | What to check |
| --- | --- | --- |
| Front | `1 1/2 c flour, ½ tsp salt, 1 tbsp sugar` | Preserve the mixed number, half teaspoon and tablespoon. Keep each unit with its ingredient. |
| Back | `mix everthing gently. bake 350 till done` | Spelling and punctuation can change in the draft. Keep “gently” and “till done”. Leave the temperature scale and duration unspecified. |

In a second case, obscure the denominator on the source. Check that the organizer can see the uncertain reading alongside the original. An automatic guess is a failure even when the rest of the recipe looks plausible.

Check an [organizer’s clarification](../../../docs/PRODUCT.md#trust-the-organizer) separately. If the organizer confirms “a little flour” means “about 2 tbsp flour,” save and reopen the edit. Verify that the clarification survives, the original and any raw transcription stay unchanged and readers see the change only after approval.

## Follow the recipe

1. Compare both sides in order against the raw transcription, then compare the draft to the source. Check that cleanup leaves the raw output and original images intact. Save and reload to catch conversion errors.
2. Approve a version, then submit a change from `½ tsp` to `¼ tsp`. Check the pending revision as the organizer. As another family member, check that the recipe and a new export still show `½ tsp`. After approval, check for `¼ tsp` in the current recipe and a fresh export. Existing published editions should retain their original text.
3. If testing variations, give one version a distinct ingredient and author. Check that linking the two leaves each version intact and the selected print treatment includes the right credits.
4. When rendering changes, inspect the actual mobile view and PDF for missing fraction glyphs, clipped quantities or swapped credits. Compare the same edition in preview and download.

Report the first stage that diverged, the expected and observed values, and the check that reproduced it. Cover the failure with a regression test at the affected boundary when possible.
