# Cast Iron & Cursive

Help families collect recipes, review them against the originals, and publish a private cookbook for screens and spiral binding. Keep contributions simple on a phone. Leave social features and meal planning outside this scope.

## Work in the solution

- Start with [README.md](README.md) for prerequisites and commands. Use `CastIronAndCursive.slnx` with .NET 11.
- Run local integration through `src/CastIronAndCursive.AppHost`. Declare resources such as PostgreSQL there and consume configuration from Aspire. Avoid fixed local ports or credentials.
- Keep shared infrastructure such as health checks and telemetry in `src/CastIronAndCursive.ServiceDefaults`. Put cookbook behavior in `src/CastIronAndCursive.Web` and the React, TypeScript and Vite UI in `src/client`.
- Keep the ASP.NET Core app deployable with the built client on Railway, independent of the local Aspire dashboard.

## Protect family content

- This repository is public. Use synthetic examples in fixtures, screenshots, issues and logs. Keep real submissions, invitation URLs, connection strings and provider keys private.
- Check family membership and permissions on the server for each resource, including photos and exports. Google sign-in alone grants no family access.
- Keep original sources, raw transcriptions and edited recipes distinct. Preserve author credit separately from the submitter. An organizer approves publication. Keep the last approved version visible while edits await review.
- Keep paid extraction off read, edit and print paths. Use a provider fake in tests. Preserve uploads and manual entry when extraction is unavailable or over budget.

## Verify changes

Use [verify-cast-iron-and-cursive](.agents/skills/verify-cast-iron-and-cursive/SKILL.md) to exercise the real build. Update its [feature map](.agents/skills/verify-cast-iron-and-cursive/features/README.md) when adding or changing a user journey. For orchestration changes, check the affected service through Aspire. For print changes, inspect the generated PDF alongside the preview. Report what ran and any checks still outstanding.

For changes that could alter recipe content, use [verify-recipe-fidelity](.agents/skills/verify-recipe-fidelity/SKILL.md). Add future project skills under `.agents/skills/<skill-name>/SKILL.md` with a matching frontmatter name and a description of when to use the skill.

## Pull requests

Use [pull-request](.agents/skills/pull-request/SKILL.md) for every new or updated PR, including drafts. Lead with an embedded PNG change diagram. When the architecture changes, follow it with a separate PNG architecture diagram. Include the checks performed, their results and screenshots of the changed behavior. Keep both diagrams legible at GitHub's reading width. Do not use Mermaid.
