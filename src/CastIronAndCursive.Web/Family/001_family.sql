CREATE TABLE families (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name text NOT NULL CHECK (btrim(name) <> '')
);

CREATE TABLE members (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    family_id uuid NOT NULL REFERENCES families(id),
    name text NOT NULL CHECK (btrim(name) <> ''),
    role text NOT NULL CHECK (role IN ('owner', 'organizer', 'contributor')),
    google_subject text UNIQUE CHECK (btrim(google_subject) <> ''),
    session_version uuid NOT NULL DEFAULT gen_random_uuid(),
    invite_hash bytea UNIQUE,
    invite_expires_at timestamptz,
    UNIQUE (family_id, id),
    CHECK (role = 'contributor' OR google_subject IS NOT NULL),
    CHECK ((invite_hash IS NULL) = (invite_expires_at IS NULL)),
    CHECK (google_subject IS NULL OR invite_hash IS NULL)
);
