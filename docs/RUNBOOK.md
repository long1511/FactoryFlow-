# Runbook: FactoryFlow on Kubernetes

## Deploy a release

```bash
cp deploy/k8s/base/secrets.env.example deploy/k8s/base/secrets.env   # first time only, fill real values
# bump images.newTag in deploy/k8s/overlays/prod/kustomization.yaml
scripts/deploy.sh prod
scripts/smoke-test.sh https://factoryflow.example.com
```

`deploy.sh` renders the overlay, recreates the `migrate` Job (EF Core migrations + seed, run once per release),
applies everything, waits for the migration, then for every rollout. API replicas start with
`Database__MigrateOnStartup=false`, so they never race on a migration.

## Roll back

```bash
kubectl -n factoryflow rollout history deployment/api
kubectl -n factoryflow rollout undo deployment/api        # or --to-revision=N
kubectl -n factoryflow rollout status deployment/api
```

Rolling updates use `maxUnavailable: 0`: a release whose pods never become ready leaves the old pods serving.
CI rehearses this on every push (bad image → still serving → `rollout undo`).
Migrations must stay backward compatible with the previous release (add columns, never rename in one step).

## Backups

- CronJob `pg-backup` runs `pg_dump` at 02:00 (UTC+7), keeps the last 7 files on the `backups` PVC and fails if a dump
  is suspiciously small. Alert `FactoryFlowBackupFailed` / `FactoryFlowBackupTooOld` fires otherwise.
- On demand: `kubectl -n factoryflow create job backup-$(date +%s) --from=cronjob/pg-backup`
- Restore: `gunzip -c factoryflow-<stamp>.sql.gz | kubectl -n factoryflow exec -i postgres-0 -- psql -U factory -d factoryflow`

## Incident checklist

1. `kubectl -n factoryflow get pods` – anything not Running/Ready? `describe` it, read events.
2. API not ready but running → readiness checks the database: `kubectl -n factoryflow logs postgres-0`.
3. CrashLoopBackOff → `kubectl logs --previous`; a release just went out → roll back first, investigate after.
4. Disk → `FactoryFlowVolumeAlmostFull`; expand the PVC or prune backups.
5. Write down timeline, cause and fix in the ticket.

## Security notes

- Every pod runs as non-root, no privilege escalation, all capabilities dropped, seccomp `RuntimeDefault`,
  read-only root filesystem where the app allows it.
- NetworkPolicies deny all ingress by default; only ingress → web → api → postgres/redis is open
  (needs a CNI that enforces policies, e.g. Calico or Cilium).
- Secrets come from `secrets.env` through `secretGenerator` and are never committed.
- Ansible: SSH keys only, no root login; the deploy user has limited sudo and is not in the `docker` group.
