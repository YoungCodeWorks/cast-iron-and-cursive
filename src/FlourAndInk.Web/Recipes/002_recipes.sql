CREATE TABLE IF NOT EXISTS recipe_revisions (
    family_id uuid NOT NULL,
    recipe_id uuid NOT NULL,
    version integer NOT NULL CHECK (version > 0),
    submitter_id uuid NOT NULL,
    changed_by uuid NOT NULL,
    changed_at timestamptz NOT NULL DEFAULT now(),
    status text NOT NULL CHECK (status IN ('draft', 'pending', 'approved', 'returned', 'archived')),
    reason text,
    title text NOT NULL,
    author text NOT NULL,
    section text NOT NULL,
    ingredients text NOT NULL,
    directions text NOT NULL,
    recipe_yield text NOT NULL,
    temperature text NOT NULL,
    timing text NOT NULL,
    story text NOT NULL,
    PRIMARY KEY (family_id, recipe_id, version),
    FOREIGN KEY (family_id, submitter_id) REFERENCES members (family_id, id),
    FOREIGN KEY (family_id, changed_by) REFERENCES members (family_id, id),
    CHECK (status <> 'returned' OR (reason IS NOT NULL AND btrim(reason) <> ''))
);

CREATE INDEX IF NOT EXISTS latest_approved_recipes
    ON recipe_revisions (family_id, recipe_id, version DESC)
    WHERE status = 'approved';
