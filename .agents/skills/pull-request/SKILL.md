---
name: pull-request
description: Create or update any Cast Iron & Cursive pull request, including drafts and nonvisual changes. Generate PNG change and architecture diagrams, then publish actual verification results and screenshots in the PR body.
---

# Prepare a Cast Iron & Cursive pull request

Compare the proposed head with the target branch. Recheck the diff after new commits and refresh affected evidence. Keep existing issue links and reviewer context. Open new PRs as drafts unless the user requests otherwise.

## Assemble the PR body in this order

1. **Change diagram.** The very first line must embed a generated PNG with descriptive alt text. Show the trigger, changed behavior and observable outcome from the actual diff. For tooling or documentation, show the changed workflow.
2. **Architecture diagram when applicable.** If the change affects components, dependencies, persistence, trust boundaries, data flow or deployment, embed a second PNG immediately after the first. Orient a returning reader by labeling components and connections and identifying what changed.
3. **Summary.** Explain the purpose and link the relevant issues. Call out any migration or setup steps.
4. **Verification.** List each command or manual check actually performed, where it ran and the observed result. Include failures and relevant skips with reasons. Separate pending checks from completed checks. Use [verify-cast-iron-and-cursive](../verify-cast-iron-and-cursive/SKILL.md) for the affected journeys and [verify-recipe-fidelity](../verify-recipe-fidelity/SKILL.md) for content changes.
5. **Screenshots.** Embed actual screenshots with descriptive alt text and a short caption identifying what each proves. Capture the changed states on relevant devices. For a nonvisual PR, show the observable effect in a real API response, test run, rendered document or tool output. A diagram alone does not satisfy this requirement.

## Make diagrams easy to review

Use a clear takeaway as the title, short labels, generous space, aligned lines and a consistent reading direction. Use the cookbook's warm paper, dark red type and deep blue accents where appropriate. Choose an opaque background so dark mode works too. Use explicit labels in addition to color. Separate the diagrams so a reader can understand the change before exploring the architecture. Do not use Mermaid, text diagrams or a screenshot of diagram source.

One local option is to draw a self-contained SVG with explicit pixel dimensions around 800 CSS pixels wide, then render a 2x PNG with the [diagram helper](scripts/render-png.mjs). Install the repository browser test dependencies and Chromium as described in the root README. From the repository root run the helper with the source and destination paths, for example `node .agents/skills/pull-request/scripts/render-png.mjs artifacts/change.svg artifacts/change.png`. Use a fresh filename for each output. Inspect the PNG at about 760 pixels wide, checking labels, clipping, arrows and contrast. Publish only the PNG.

## Check the evidence

Use synthetic data. Inspect images for private names, paths, account details, credentials and invitation or dashboard URLs. Recapture safely if needed. Keep review images in the ignored `artifacts/` directory and upload them directly to the PR. Do not commit PNG evidence. With GitHub CLI 2.99 or newer, reference each local image in Markdown and repeat `--attach` with the identical path for each image on `gh pr create` or `gh pr edit`. For example, `![What changed](./artifacts/change.png)` pairs with `--attach ./artifacts/change.png`. Preserve existing attachment links for unchanged evidence. Local paths and expiring CI links will leave reviewers without evidence.

Preview the PR and verify anonymous access to every image, PNG content for diagrams and correct image order. If evidence is blocked, state exactly what is missing and why. Preserve the review status of existing PRs. Never fabricate results or substitute placeholders.
