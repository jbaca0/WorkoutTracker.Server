#!/usr/bin/env bash
# Starts a published build on an empty SQLite database, the way a new environment would.
# The unit tests use an in-memory database, so this is what exercises the real migrations.
#
# usage: startup-test.sh <publish folder> <expected commit>
set -euo pipefail

app_dir=$1
expected=$2
work=$(mktemp -d)
url=http://127.0.0.1:5399

export ASPNETCORE_ENVIRONMENT=Production
export ASPNETCORE_URLS=$url
export ConnectionStrings__DefaultConnection="Data Source=$work/startup-test.db;Foreign Keys=True"
export AdminSeed__Email=admin@example.test
export AdminSeed__Password=startup-test-only
Jwt__Secret=$(openssl rand -base64 48)
export Jwt__Secret

(cd "$app_dir" && exec dotnet WorkoutTracker.Server.dll) > "$work/log.txt" 2>&1 &
pid=$!
trap 'kill $pid 2>/dev/null || true' EXIT

fail() {
  echo "::error::$1"
  tail -40 "$work/log.txt"
  exit 1
}

status=""
for _ in $(seq 30); do
  kill -0 $pid 2>/dev/null || fail "The app stopped while starting on an empty database."
  status=$(curl -sf --max-time 5 "$url/monitoring/status") && break
  sleep 1
done
[ -n "$status" ] || fail "The app did not respond within 30 seconds."

commit=$(jq -r '.commit // "none"' <<< "$status")
[ "$commit" = "$expected" ] || fail "The app reports commit $commit, expected $expected."

# Logging in reads and writes the migrated tables.
code=$(curl -s -o /dev/null -w '%{http_code}' --max-time 15 -H 'Content-Type: application/json' \
  -d "{\"email\":\"$AdminSeed__Email\",\"password\":\"$AdminSeed__Password\"}" "$url/auth/login")
[ "$code" = 200 ] || fail "Logging in as the seeded admin returned $code."

echo "Started on an empty database, reported commit $commit, and the admin could log in."
