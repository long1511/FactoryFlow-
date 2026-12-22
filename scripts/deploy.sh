#!/usr/bin/env bash
# Deploy FactoryFlow to the current kube context.
#   scripts/deploy.sh ci|prod
# Order: render manifests -> recreate the migration Job -> apply -> wait for migration -> wait for rollouts.
set -euo pipefail

OVERLAY=${1:?usage: deploy.sh <ci|prod>}
DIR="$(cd "$(dirname "$0")/.." && pwd)/deploy/k8s/overlays/$OVERLAY"
NS=factoryflow
TIMEOUT=${TIMEOUT:-300s}

[ -f "$DIR/../../base/secrets.env" ] || { echo "missing deploy/k8s/base/secrets.env (see secrets.env.example)" >&2; exit 1; }

echo "==> rendering $OVERLAY"
kubectl kustomize "$DIR" > /tmp/factoryflow.yaml

# Jobs are immutable: delete the previous migration Job so this release runs its own.
kubectl -n "$NS" delete job migrate --ignore-not-found --wait=true

echo "==> applying"
kubectl apply -f /tmp/factoryflow.yaml

echo "==> waiting for database migration"
if ! kubectl -n "$NS" wait --for=condition=complete job/migrate --timeout="$TIMEOUT"; then
  kubectl -n "$NS" logs job/migrate --tail=50 || true
  exit 1
fi

for d in redis api web; do
  echo "==> rollout $d"
  kubectl -n "$NS" rollout status "deployment/$d" --timeout="$TIMEOUT"
done
kubectl -n "$NS" rollout status statefulset/postgres --timeout="$TIMEOUT"
kubectl -n "$NS" get pods -o wide
