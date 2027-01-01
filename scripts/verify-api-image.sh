#!/usr/bin/env bash
set -euo pipefail

# Run only against a fresh, unexposed database. Nothing reads the host's API settings.
image=${1:-cookbook-api}
api=
db=
network=$(docker network create "cookbook-$(openssl rand -hex 8)")
cleanup() {
  if [[ -n $api ]]; then docker rm -f "$api" >/dev/null; fi
  if [[ -n $db ]]; then docker rm -fv "$db" >/dev/null; fi
  docker network rm "$network" >/dev/null
}
trap cleanup EXIT

export POSTGRES_PASSWORD
POSTGRES_PASSWORD=$(openssl rand -hex 24)
db=$(docker run -d --network "$network" --network-alias cookbook -e POSTGRES_PASSWORD \
  -e PGDATA=/var/lib/postgresql/data/pgdata -v /var/lib/postgresql/data \
  ghcr.io/railwayapp-templates/postgres-ssl:18@sha256:575da0722bf214aead3e2a1a8e141e159b7de39d8baec5ed98705e40fe689d96)
for _ in {1..30}; do
  [[ $(docker inspect -f '{{.State.Running}}' "$db") == true ]] || { echo 'PostgreSQL exited' >&2; exit 1; }
  if docker exec "$db" pg_isready -q -h cookbook -U postgres; then break; fi
  sleep 1
done
docker exec "$db" pg_isready -h cookbook -U postgres

export ConnectionStrings__cookbook="Host=cookbook;Database=postgres;Username=postgres;Password=$POSTGRES_PASSWORD;SSL Mode=Require"
migrate() {
  docker run --rm --network "$network" -e ConnectionStrings__cookbook "$image" /app/efbundle
}

# A real DDL failure must produce the nonzero exit Railway uses to stop deployment.
if failure=$(ConnectionStrings__cookbook="$ConnectionStrings__cookbook;Options=-c default_transaction_read_only=on" migrate 2>&1); then
  echo 'Migration unexpectedly succeeded in a read-only transaction' >&2
  exit 1
fi
[[ "$failure" == *'25006:'* ]] || { echo 'Expected PostgreSQL read-only error 25006' >&2; exit 1; }
echo 'Read-only migration rejected as expected'
migrate
rerun=$(migrate 2>&1)
[[ "$rerun" == *'No migrations were applied.'* ]] || { echo 'Expected a no-op migration rerun' >&2; exit 1; }

# Start the production image with disposable session keys and no live sign-in.
export SessionKeys__CertificateA
SessionKeys__CertificateA=$(openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj /CN=test \
  -keyout - -out - 2>/dev/null | openssl pkcs12 -export -passout pass: | openssl base64 -A)
port=$((10000 + RANDOM))
api=$(docker run -d --network "$network" -e PORT="$port" -p "127.0.0.1::$port" \
  -e ConnectionStrings__cookbook -e SessionKeys__ActiveCertificate=A -e SESSION_ACTIVE_A=true -e SessionKeys__CertificateA \
  -e Authentication__Descope__Enabled=true -e Authentication__Descope__Issuer=https://api.descope.com/test \
  -e Authentication__Descope__ClientId=test -e Authentication__Descope__ClientSecret=test \
  -e Authentication__Descope__PublicOrigin=https://app.example.test "$image")
origin="http://$(docker port "$api" "$port/tcp")"
curl -fs --retry 10 --retry-delay 1 --retry-all-errors --max-time 5 "$origin/health" | grep -qx Healthy ||
  { echo 'API readiness check failed' >&2; exit 1; }
curl -fsS --max-time 5 "$origin/alive" | grep -qx Healthy

# A correctly shaped, nonexistent invitation forces a query against the migrated members table.
response=$(curl -sS --max-time 10 -w '%{http_code}' -H 'X-Cast-Iron-Cursive: 1' \
  -H 'Content-Type: application/json' -d '{"token":"0000000000000000000000000000000000000000000"}' "$origin/api/accept")
[[ "$response" == *'This invitation is no longer valid.'*400 ]] || { echo 'Invitation lookup failed' >&2; exit 1; }
echo 'Migration rerun, API readiness, liveness and invitation lookup passed'
