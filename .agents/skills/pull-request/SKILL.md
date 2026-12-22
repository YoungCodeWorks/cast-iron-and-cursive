---
name: pull-request
description: Create or update any Flour & Ink pull request, including drafts and nonvisual changes. Generate the opening change diagram, add an architecture diagram when needed, and publish actual verification results and screenshots in the PR body.
---

# Prepare a Flour & Ink pull request

Compare the proposed head with the target branch. Recheck the diff after new commits and refresh affected evidence. Keep existing issue links and reviewer context. Open new PRs as drafts unless the user requests otherwise.

## Assemble the PR body in this order

1. **Change diagram.** Begin the body with a fenced `mermaid` block so GitHub renders it above all prose. Generate a small flowchart or sequence diagram from the actual diff. Show the trigger, changed behavior and observable outcome. For tooling or documentation, show the changed workflow.
2. **Architecture diagram when applicable.** If the change affects components, dependencies, persistence, trust boundaries, data flow or deployment, add a separate Mermaid diagram directly below the first. Orient a returning reader by showing the surrounding components, labeling connections and identifying what changed.
3. **Summary.** Explain the purpose and link the relevant issues. Call out any migration or setup steps.
4. **Verification.** List each command or manual check actually performed, where it ran and the observed result. Include failures and relevant skips with reasons. Separate pending checks from completed checks. Use [verify-flour-and-ink](../verify-flour-and-ink/SKILL.md) for the affected journeys and [verify-recipe-fidelity](../verify-recipe-fidelity/SKILL.md) for content changes.
5. **Screenshots.** Embed actual screenshots with descriptive alt text and a short caption identifying what each proves. Capture the changed states on relevant devices. For a nonvisual PR, show the observable effect in a real API response, test run, rendered document or tool output. A diagram alone does not satisfy this requirement.

## Check the evidence

Use synthetic data. Inspect images for private names, paths, account details, credentials and invitation or dashboard URLs. Recapture safely if needed. Embed GitHub attachments or publicly readable raw image URLs pinned to a commit. Local paths and expiring CI links will leave reviewers without evidence.

Preview the PR and verify both diagram rendering and image access. If evidence is blocked, state exactly what is missing and why. Preserve the review status of existing PRs. Never fabricate results or substitute placeholders.
