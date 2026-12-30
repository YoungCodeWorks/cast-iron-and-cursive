# Cast Iron & Cursive

Help families collect recipes, review them against the originals, and publish a private cookbook for screens and spiral binding. Keep contributions simple on a phone. Leave social features and meal planning outside this scope.

## Make decisions for the cookbook

Use the [product principles](docs/PRODUCT.md) to decide what belongs, the [design principles](docs/DESIGN.md) to shape the experience and the [threat model](docs/SECURITY.md) to weigh risks. Apply them when planning, implementing and reviewing changes.

When a correction reveals a lasting preference, update the relevant principle with the reason and a cookbook example. Keep feature details and temporary decisions in the guides or issues.

## Work in the solution

- Start with the [development guide](docs/development.md) for prerequisites and commands. Use `CastIronAndCursive.slnx` with .NET 11.
- Run local integration through `src/CastIronAndCursive.AppHost`. Declare resources such as PostgreSQL there and consume configuration from Aspire. Avoid fixed local ports or credentials.
- Keep shared infrastructure such as health checks and telemetry in `src/CastIronAndCursive.ServiceDefaults`.
- Use [cast-iron-and-cursive-design](.agents/skills/cast-iron-and-cursive-design/SKILL.md) when building or reviewing client UI. Start with the shared theme and components so new features inherit the cookbook’s design.

## Design API-first features

- Start each capability with its HTTP contract and permissions. Give operations stable names, typed request and response schemas, and documented error responses. Test the API directly before wiring up the UI.
- Keep [OpenAPI](docs/openapi.json) and the [generated TypeScript types](src/client/src/contract.d.ts) in sync using the [contract commands](docs/development.md#work-on-the-api). Review the contract diff and preserve compatibility with independently deployed clients. Use generated types in the client.
- Keep the backend a modular monolith. Compose modules in `src/CastIronAndCursive.Web`. Put each use case in a vertical slice inside its owning module, with routing, authorization, validation, behavior and persistence together. Share code within the module when several slices need it.
- Family owns sessions, membership and invitations. Recipes owns revisions, review and publication. Keep implementation details internal. Integrate through explicit contracts such as `ICurrentMember` and family-scoped queries owned by Family. Only the owning module writes its tables. Add new modules for distinct business capabilities.

## Keep deployments independent

- Publish the ASP.NET Core API without Node or client assets. Keep React, TypeScript and Vite in `src/client`. Serve the built client from `src/CastIronAndCursive.Frontend`. Both hosts must deploy independently on Railway without Aspire.
- Configure the frontend with `ApiOrigin`. Preserve same-origin browser access to API and authentication routes through its proxy. Keep database access, provider credentials and permission checks on the backend.

## Evolve the database with EF Core

- Use EF Core for all application data access, including preview data and test fixtures. Write queries, joins and projections in LINQ and keep filtering on the database server. Use tracked entities and `SaveChangesAsync` for writes or conditional `ExecuteUpdateAsync` and `ExecuteDeleteAsync` for atomic set operations. Avoid handwritten SQL, database views, functions and stored procedures.
- Define tables, relationships, indexes and constraints in the owning module. Compose them in `CookbookDbContext` with one EF Core migration history for PostgreSQL. Use `dotnet ef migrations add` to generate the entire migration and snapshot. Keep `Up` and `Down` generated. Correct the model and re-scaffold unshipped migrations instead of writing DDL by hand.
- Follow the [schema workflow](docs/development.md#change-the-schema). Use the EF Core migration bundle from `CastIronAndCursive.Database`. Aspire runs it before the API locally. Keep schema changes and pending migration checks out of request handling and API startup. Verify fresh installation, rollback, repeat application and the pending model changes check on disposable databases.

## Protect family content

- This repository is public. Use synthetic examples in fixtures, screenshots, issues and logs. Keep real submissions, invitation URLs, connection strings and provider keys private.
- Check family membership and permissions on the server for each resource, including photos and exports. Descope sign-in alone grants no family access.
- Keep original sources, raw transcriptions and edited recipes distinct. Preserve author credit separately from the submitter. An organizer approves publication. Keep the last approved version visible while edits await review.
- Never send family material to external processing services. Run transcription on the device or in software we host, and use a fake in tests. Keep extraction off read, edit and print paths. Preserve uploads and manual entry when extraction is unavailable or over budget.

## Verify changes

Use [verify-cast-iron-and-cursive](.agents/skills/verify-cast-iron-and-cursive/SKILL.md) to exercise the real build. Update its [feature map](.agents/skills/verify-cast-iron-and-cursive/features/README.md) when adding or changing a user journey. For orchestration changes, check the affected service through Aspire. For print changes, inspect the generated PDF alongside the preview. Report what ran and any checks still outstanding.

For changes that could alter recipe content, use [verify-recipe-fidelity](.agents/skills/verify-recipe-fidelity/SKILL.md). Add future project skills under `.agents/skills/<skill-name>/SKILL.md` with a matching frontmatter name and a description of when to use the skill.

## Pull requests

Use [pull-request](.agents/skills/pull-request/SKILL.md) for every new or updated PR, including drafts. Lead with an embedded PNG change diagram. When the architecture changes, follow it with a separate PNG architecture diagram. Include the checks performed, their results and screenshots of the changed behavior. Keep both diagrams legible at GitHub's reading width. Do not use Mermaid.
