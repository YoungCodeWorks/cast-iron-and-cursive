---
name: pull-request
description: Create or update any Cast Iron & Cursive pull request, including drafts and nonvisual changes. Get a first-principles review from GPT-6.2 Sol, flag decisions for human review, and publish PNG diagrams, verification results and screenshots.
---

# Prepare a Cast Iron & Cursive pull request

Compare the proposed head with the target branch. Recheck the diff after new commits and refresh affected evidence. Keep existing issue links and reviewer context. Open new PRs as drafts unless the user requests otherwise.

Check whether the change alters a lasting [product](../../../docs/PRODUCT.md), [design](../../../docs/DESIGN.md) or [security](../../../docs/SECURITY.md) decision. If it does, update the relevant principle and explain the tradeoff in the summary.

## Get a first-principles review from GPT-6.2 Sol

Before creating or updating a PR, including a draft, spawn an independent, read-only reviewer with `model="gpt-6.2-sol"` and `fork_turns="none"`. Give it the original request, relevant issue or acceptance criteria, explicit non-goals, the base and proposed head, and available verification evidence. Include any local changes intended for the PR. Ask it to inspect the actual diff, surrounding code and tests.

Have the reviewer state the problem in one sentence and identify the smallest observable outcome that solves it. Trace how the change produces that outcome and what must keep working. For each added abstraction, dependency or special case, ask what current requirement would fail without it. Skip speculative future needs, unrelated cleanup and style preferences.

Classify actionable findings by file and line, in order of impact.

- **Must fix** — Show a concrete failure or unmet requirement, its impact and the smallest correction.
- **Simplify** — Identify what can be removed or combined, why the simpler approach preserves the required behavior and how to verify it.
- **Needs human review** — When the evidence leaves a consequential choice unresolved, state what is uncertain, the precise question for the author, and the tradeoff or risk. Say whether the decision affects merging.

Check findings against the code and evidence. Resolve questions you can verify locally. Report a clean review when there are no findings. Recheck affected areas with the reviewer after changes. If GPT-6.2 Sol is unavailable, disclose the missing review and leave it pending.

## Assemble the PR body in this order

1. **Change diagram.** The very first line must embed a generated PNG with descriptive alt text. Show the trigger, changed behavior and observable outcome from the actual diff. For tooling or documentation, show the changed workflow.
2. **Architecture diagram when applicable.** If the change affects components, dependencies, persistence, trust boundaries, data flow or deployment, embed a second PNG immediately after the first. Orient a returning reader by labeling components and connections and identifying what changed.
3. **Summary.** Explain the purpose and link the relevant issues. Call out any migration or setup steps.
4. **Verification.** List each command or manual check actually performed, where it ran and the observed result. Include failures and relevant skips with reasons. Separate pending checks from completed checks. Use [verify-cast-iron-and-cursive](../verify-cast-iron-and-cursive/SKILL.md) for the affected journeys and [verify-recipe-fidelity](../verify-recipe-fidelity/SKILL.md) for content changes.
5. **First-principles review.** Summarize the verdict from GPT-6.2 Sol and any fixes or simplifications made. Flag outstanding findings under their classifications above. Make questions for the author easy to find and include the affected code locations.
6. **Screenshots.** Embed actual screenshots with descriptive alt text and a short caption identifying what each proves. Capture the changed states on relevant devices. For a nonvisual PR, show the observable effect in a real API response, test run, rendered document or tool output. A diagram alone does not satisfy this requirement.

## Make diagrams easy to review

Use a clear takeaway as the title, short labels, generous space, aligned lines and a consistent reading direction. Use the cookbook's warm paper, dark red type and deep blue accents where appropriate. Choose an opaque background so dark mode works too. Use explicit labels in addition to color. Separate the diagrams so a reader can understand the change before exploring the architecture. Do not use Mermaid, text diagrams or a screenshot of diagram source.

One local option is to draw a self-contained SVG with explicit pixel dimensions around 800 CSS pixels wide, then render a 2x PNG with the [diagram helper](scripts/render-png.mjs). Install the repository browser test dependencies and Chromium as described in the [verification instructions](../../../docs/development.md#verify-a-change). From the repository root run the helper with the source and destination paths, for example `node .agents/skills/pull-request/scripts/render-png.mjs artifacts/change.svg artifacts/change.png`. Use a fresh filename for each output. Inspect the PNG at about 760 pixels wide, checking labels, clipping, arrows and contrast. Publish only the PNG.

## Check the evidence

Use synthetic data. Inspect images for private names, paths, account details, credentials and invitation or dashboard URLs. Recapture safely if needed. Keep review images in the ignored `artifacts/` directory and upload them directly to the PR. Do not commit PNG evidence. With GitHub CLI 2.99 or newer, reference each local image in Markdown and repeat `--attach` with the identical path for each image on `gh pr create` or `gh pr edit`. For example, `![What changed](./artifacts/change.png)` pairs with `--attach ./artifacts/change.png`. Preserve existing attachment links for unchanged evidence. Local paths and expiring CI links will leave reviewers without evidence.

Preview the PR and verify anonymous access to every image, PNG content for diagrams and correct image order. If evidence is blocked, state exactly what is missing and why. Preserve the review status of existing PRs. Never fabricate results or substitute placeholders.
