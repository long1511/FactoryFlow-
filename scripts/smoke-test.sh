#!/usr/bin/env bash
# End-to-end check through the web front: login -> create order -> release -> dashboard.
#   scripts/smoke-test.sh http://localhost:3000
set -euo pipefail

BASE=${1:-http://localhost:3000}
json() { curl -fsS -H 'Content-Type: application/json' "$@"; }

for _ in $(seq 1 30); do curl -fsS "$BASE/login" > /dev/null && break; sleep 2; done

TOKEN=$(json -X POST "$BASE/api/auth/login" -d '{"email":"planner@factoryflow.test","password":"password123"}' | jq -r .accessToken)
[ -n "$TOKEN" ] && [ "$TOKEN" != null ] || { echo "login failed" >&2; exit 1; }
AUTH="Authorization: Bearer $TOKEN"

DUE=$(date -u -d '+3 days' +%F)
CODE=$(json -X POST "$BASE/api/production-orders" -H "$AUTH" -d "{\"productId\":1,\"quantity\":2,\"dueDate\":\"$DUE\"}" | jq -r .code)
echo "created $CODE"
json -X POST "$BASE/api/production-orders/$CODE/release" -H "$AUTH" | jq -e '.status == "Released"' > /dev/null
json "$BASE/api/dashboard" -H "$AUTH" | jq -e '.ordersByStatus.Released >= 1' > /dev/null
echo "smoke test ok"
