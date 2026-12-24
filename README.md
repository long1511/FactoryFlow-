# FactoryFlow: production orders & materials for a small factory

![CI](https://github.com/long1511/FactoryFlow-/actions/workflows/ci.yml/badge.svg)
![.NET](https://img.shields.io/badge/ASP.NET_Core-8-512BD4)
![Next.js](https://img.shields.io/badge/Next.js-14_+_TypeScript-black)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-336791)
![Security](https://github.com/long1511/FactoryFlow-/actions/workflows/security.yml/badge.svg)
![Deploy](https://github.com/long1511/FactoryFlow-/actions/workflows/deploy.yml/badge.svg)

A digital-transformation style system for a furniture workshop: planners create **production orders**,
release them (which issues the **bill of materials** from the warehouse), operators run and report them,
and every stock change lands in an append-only **stock ledger**. A dashboard shows open and overdue orders,
low-stock materials and the last 7 days of output, cached in **Redis**.

**Stack:** ASP.NET Core 8 Web API · EF Core 8 · PostgreSQL · Redis · JWT · Next.js 14 (App Router) ·
TypeScript · Tailwind CSS · xUnit · Docker · GitHub Actions.

---

## Features

| Role | Can |
| --- | --- |
| Planner | create materials and products (with BOM), receive stock, create / release / cancel production orders |
| Operator | start orders, report produced and scrap quantities |
| Admin | everything, plus stock adjustments after a physical count |

- **Release is all-or-nothing:** if any material is short, nothing is consumed and the error lists every shortage.
- **Cancelling a released order** returns its materials, with `Return` rows in the ledger.
- **Order workflow** is a state machine: `Draft → Released → InProgress → Completed`, `Draft/Released → Cancelled`.
- **Requirements preview** before release: needed vs. in stock, per material.

## Architecture

```
backend/src/FactoryFlow.Api/
├── Controllers/    thin controllers: routing, [Authorize(Roles=...)], status codes
├── Features/       services with the business rules + DTOs (records with validation attributes)
├── Domain/         entities, roles, order state machine
├── Data/           DbContext (indexes, check constraints, concurrency token), migration, seed
├── Auth/           JWT issuing
└── Common/         DomainException → RFC 7807 ProblemDetails
frontend/src/
├── app/            Next.js routes: dashboard, orders, materials, products, login
└── lib/            typed API client, session, workflow rules shared by the UI
```

### Data model

```mermaid
erDiagram
    Users ||--o{ ProductionOrders : creates
    Users ||--o{ StockMovements : records
    Products ||--|{ BomLines : "bill of materials"
    Materials ||--o{ BomLines : "used in"
    Products ||--o{ ProductionOrders : "made by"
    Materials ||--o{ StockMovements : ledger
```

- Quantities are integers in the material's smallest unit (sheet, piece, ml): no rounding errors.
- `CHECK` constraints keep stock non-negative and BOM / order quantities positive, even if code has a bug.
- Indexes follow the queries: `ProductionOrders(Status, DueDate)`, `StockMovements(MaterialId, CreatedAt)`,
  unique `BomLines(ProductId, MaterialId)`.
- `StockMovements` is append-only, so the stock of any material can be explained line by line.

### Releasing an order (sequence)

```mermaid
sequenceDiagram
    participant UI as Next.js
    participant API as ProductionOrdersController
    participant S as ProductionOrderService
    participant DB as PostgreSQL
    UI->>API: POST /api/production-orders/{code}/release (JWT, Planner)
    API->>S: ReleaseAsync(code)
    S->>DB: load order + BOM + materials
    alt any material short
        S-->>UI: 422 ProblemDetails "Thiếu vật tư: ..."
    else enough stock
        S->>DB: UPDATE Materials SET Stock, Version+1 WHERE Version = old
        S->>DB: INSERT StockMovements (Consumption, ref = order code)
        alt someone changed the same material first
            DB-->>S: 0 rows → DbUpdateConcurrencyException
            S->>S: reload and retry (max 3), else 409
        end
        S->>S: invalidate dashboard cache
        S-->>UI: 200 order (Released)
    end
```

### Concurrency

Two planners releasing orders that use the same material at the same moment must not both succeed on stale stock.
`Material.Version` is an **optimistic concurrency token**: the update only applies if the version is unchanged;
the loser gets `DbUpdateConcurrencyException`, the service reloads and re-checks stock (up to 3 times), then answers
409. It works the same on PostgreSQL and SQLite, and a test proves the stale writer is rejected.

### Caching

The dashboard runs several aggregate queries, so the result is stored in `IDistributedCache`
(Redis via `ConnectionStrings:Redis`, in-memory otherwise) and **invalidated on every stock or order change**,
so it is never stale. A test checks the dashboard updates right after a new order.

## API

`/swagger` in Development. All endpoints except login need `Authorization: Bearer <token>`.

| Method | Path | Roles |
| --- | --- | --- |
| POST | `/api/auth/login` (10/min per IP), GET `/api/auth/me` | any |
| GET | `/api/materials?search=&lowStock=`, `/api/materials/{id}/movements` | any |
| POST | `/api/materials`, `/api/materials/{id}/receipts` | Admin, Planner |
| POST | `/api/materials/{id}/adjustments` | Admin |
| GET / POST | `/api/products` | any / Admin, Planner |
| GET | `/api/production-orders?status=`, `/{code}`, `/{code}/requirements` | any |
| POST | `/api/production-orders`, `/{code}/release`, `/{code}/cancel` | Admin, Planner |
| POST | `/{code}/start`, `/{code}/complete` | Admin, Operator |
| GET | `/api/dashboard` | any |

Errors are RFC 7807 `application/problem+json`: `400` validation, `401`, `403`, `404`, `409` duplicate or
concurrency conflict, `422` business rule, `429` login rate limit.

## Running

```bash
docker compose up --build      # http://localhost:3000  (PostgreSQL + Redis + API + Next.js)
```

Local without Docker (SQLite, in-memory cache):

```bash
cd backend && dotnet run --project src/FactoryFlow.Api     # http://localhost:5080/swagger
cd frontend && npm install && npm run dev                  # http://localhost:3000 (proxies /api)
```

Demo users (password `password123`): `planner@`, `operator@`, `admin@factoryflow.test`.

## Infrastructure (deploy/)

| Path | What |
| --- | --- |
| `deploy/k8s/` | Kustomize base + `ci` / `prod` overlays: PostgreSQL StatefulSet, Redis, API and web Deployments, migration Job, backup CronJob, Ingress, HPA, PodDisruptionBudgets, NetworkPolicies |
| `deploy/helm/factoryflow/` | Helm chart of the same stack: values for images, replicas, autoscaling, secrets (or `existingSecret`), ingress, network policies, backups; migration as a `post-install,pre-upgrade` hook; refuses to render without secrets |
| `deploy/monitoring/` | kube-prometheus-stack values and `PrometheusRule` alerts (degraded deployment, crash loop, memory near limit, backup failed / too old, volume almost full) |
| `deploy/ansible/` | Playbook for a fresh Ubuntu 24.04 host: packages, automatic security updates, firewall, deploy user with limited sudo, SSH hardening, Docker with log rotation, nginx access log without static assets |
| `scripts/` | `deploy.sh` (ordered rollout), `smoke-test.sh` (login → order → release → dashboard) |

Pods run as non-root with a read-only root filesystem, dropped capabilities and seccomp; readiness checks the
database while liveness only checks the process, so a database outage removes pods from rotation instead of
restarting them in a loop. Rolling updates use `maxUnavailable: 0`.

The **Deploy** workflow (`.github/workflows/deploy.yml`) runs on every push:

1. **lint** – ShellCheck, `kubeconform` on both rendered overlays and the CRD, `promtool check rules`, `ansible-lint`.
2. **kubernetes** – builds the images, creates a kind cluster, runs `deploy.sh`, smoke-tests through the web front,
   pushes a broken image to prove the old pods keep serving, rolls back, and runs a real backup.
3. **helm** – installs the chart on kind (migration hook), smoke-tests, upgrades (pre-upgrade hook), rolls back and smoke-tests again.
4. **monitoring** – installs kube-prometheus-stack and checks Prometheus has loaded the alert rules.
5. **ansible** – converges the playbook on a fresh Ubuntu container, runs it again and requires zero changes,
   then verifies `sshd -t`, `nginx -t`, `visudo -c` and the docker log rotation.

## Security

`.github/workflows/security.yml` runs on every push and weekly: gitleaks (secrets, full history), Semgrep (SAST),
Trivy + npm audit + `dotnet list package --vulnerable` (SCA, repo and images), OWASP ZAP baseline (DAST) and
`security/api_security.py`, 14 black-box checks mapped to the OWASP API Security Top 10 (JWT tampering, BFLA,
mass assignment, brute force with spoofed `X-Forwarded-For`, error leakage, headers).
Findings, evidence, CVSS and fixes are in [`security/ASSESSMENT.md`](security/ASSESSMENT.md).

## Tests

- **Backend:** 18 xUnit integration tests through the real HTTP pipeline (`WebApplicationFactory`): auth,
  roles, validation, the order workflow, all-or-nothing release, material return on cancel, ledger,
  optimistic concurrency, dashboard cache invalidation.
- They run twice in CI: on SQLite and on **PostgreSQL with migrations**. On PostgreSQL a test also applies the
  migration to an empty database and compares the schema (columns, keys, indexes, check constraints) with what
  EF Core builds from the model.
- **Frontend:** Vitest for the workflow rules and API error parsing; ESLint, `tsc`, production build.
- **Docker job:** builds the images, starts the stack and drives login → create order → release → dashboard
  through the Next.js proxy.

## License

MIT
