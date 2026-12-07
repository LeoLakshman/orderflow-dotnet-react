# OrderFlow — Full-Stack Enterprise Orders & Billing Platform

A production-grade full-stack application built with **ASP.NET Core 8**, **Entity Framework Core**, **SQL Server 2022** (with automatic `USE_SQLITE=true` fallback), **Redis read-through caching**, and a **React 18 + TypeScript + Vite** frontend orchestrated with **Docker Compose** and **GitHub Actions CI/CD**.

---

## Architecture Diagram

```
+-----------------------------------------------------------------------------------+
|                        CLIENT & FRONTEND (orderflow-web :3000)                    |
|   React 18 + TypeScript + Vite (WCAG 2.1 AA Portal)                               |
|   - KPI Summary Cards (Revenue, Pending Invoices, Fulfillment SLA, Cache Ratio)   |
|   - Orders & Billing Table (Search, Status Filter, Pagination, X-Cache Badge)     |
|   - Create Order Modal (Line-item calculation, validation, optimistic UI)         |
|   - Nginx Reverse Proxy (/api/* -> orderflow-api:8080)                            |
+-----------------------------------------+-----------------------------------------+
                                          |
                                          v
+-----------------------------------------------------------------------------------+
|                        BACKEND API (orderflow-api :8080)                          |
|   ASP.NET Core 8 Web API (Layered: Controllers -> Services -> Data/EF Core)       |
|   - GlobalExceptionMiddleware (RFC 7807 ProblemDetails)                           |
|   - FluentValidation + DataAnnotations                                            |
|   - Swagger / OpenAPI (/swagger)                                                  |
+----------------------------+------------------------------------+-----------------+
                             |                                    |
         1. Cache Lookup /   |                                    | 2. Transactional
            Epoch Invalidate |                                    |    EF Core Queries
                             v                                    v
            +------------------------------+     +----------------------------------+
            |   Redis Cache (redis :6379)  |     |  SQL Server 2022 (:1433)         |
            |   - Read-through caching     |     |  (or SQLite via USE_SQLITE=true) |
            |   - X-Cache: HIT | MISS      |     |  - Customers, Products           |
            |   - Versioned key invalidation|    |  - Orders, OrderItems, Invoices  |
            +------------------------------+     +----------------------------------+
```

---

## Repository Structure

```text
orderflow-dotnet-react/
├── backend/
│   ├── OrderFlow.Api/                  # ASP.NET Core 8 Web API
│   │   ├── Controllers/                # Orders, Invoices, Analytics, Catalog controllers
│   │   ├── Services/                   # OrderService (transactions) & CacheService (Redis)
│   │   ├── Data/                       # OrderFlowDbContext, DbSeeder & EF Core Migrations
│   │   ├── Models/                     # Customer, Product, Order, OrderItem, Invoice
│   │   ├── DTOs/                       # Request/Response records & PagedResult<T>
│   │   ├── Validators/                 # FluentValidation request validators
│   │   ├── Middleware/                 # GlobalExceptionMiddleware (ProblemDetails)
│   │   ├── Dockerfile
│   │   └── Program.cs
│   └── OrderFlow.Tests/                # xUnit integration tests (WebApplicationFactory)
│       ├── OrderFlowWebFactory.cs
│       └── OrderFlowIntegrationTests.cs
├── frontend/                           # React 18 + TypeScript + Vite Dashboard
│   ├── src/
│   │   ├── api/client.ts               # Fetch client extracting X-Cache & latency headers
│   │   ├── components/                 # KpiCards, OrdersTable, InvoicesPanel, CreateOrderModal
│   │   ├── types/orderflow.ts
│   │   ├── __tests__/OrderFlow.test.tsx# Vitest + React Testing Library suite
│   │   ├── App.tsx
│   │   └── index.css                   # High-contrast WCAG 2.1 AA styling
│   ├── Dockerfile
│   └── nginx.conf
├── .github/workflows/ci.yml            # Runs dotnet test, npm test/build, and docker build
├── docker-compose.yml                  # SQL Server 2022 + Redis + API + Nginx/React Web
└── .env.example
```

---

## API Endpoints

| Method | Route | Description | Caching / Behavior |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/orders` | Paginated & filtered orders (`search`, `status`, `page`, `pageSize`) | Read-through Redis (`X-Cache: HIT\|MISS`, `X-Response-Time-Ms`) |
| `GET` | `/api/orders/{id}` | Single order with line items and linked invoice | Read-through Redis (`X-Cache: HIT\|MISS`) |
| `POST` | `/api/orders` | Transactional order creation, stock decrement, invoice issuance | Invalidates order & analytics caches |
| `PATCH` | `/api/orders/{id}/status` | Transition order status (`Pending` -> `Processing` -> `Fulfilled` -> `Invoiced`) | Invalidates caches & records `FulfilledAt` |
| `GET` | `/api/invoices` | Paginated invoice reconciliation feed (`status` filter) | Direct EF Core `AsNoTracking()` query |
| `POST` | `/api/invoices/{id}/pay` | Mark invoice paid and transition linked order to `Invoiced` | Invalidates order & analytics caches |
| `GET` | `/api/analytics/summary` | Revenue, pending A/R, avg fulfillment hours, cache hit ratio | Read-through Redis (`X-Cache: HIT\|MISS`) |
| `GET` | `/api/customers`, `/api/products` | Customer accounts and SKU catalog with live stock levels | Direct EF Core `AsNoTracking()` query |
| `GET` | `/health` | Database and cache connectivity probe | Returns provider (`sqlserver` or `sqlite`) |

---

## Local Quickstart

### Option 1: Full Docker Compose Stack (SQL Server 2022 + Redis + API + React)

```bash
docker compose up --build -d
```

- **Frontend Portal:** http://localhost:3000
- **API Swagger Docs:** http://localhost:8080/swagger
- **Health Check:** http://localhost:8080/health

Tear down cleanly:

```bash
docker compose down -v
```

### Option 2: Local Development (SQLite Fallback Mode, No Docker Required)

**Backend:**

```bash
cd backend/OrderFlow.Api
USE_SQLITE=true REDIS_CONNECTION="" dotnet run --urls http://localhost:8080
```

**Frontend:**

```bash
cd frontend
npm install
npm run dev
```

### Option 3: One-Click Deploy to Render (`render.yaml` Blueprint)

1. Push/connect this repository in the [Render Dashboard](https://dashboard.render.com/blueprints).
2. Click **New Blueprint Instance** and select `orderflow-dotnet-react`.
3. Render provisions:
   - `orderflow-redis` (free managed Key Value cache)
   - `orderflow-api` (ASP.NET Core 8 Docker Web Service running SQLite + Redis cache)
   - `orderflow-web` (free React Static Site automatically wired to `orderflow-api`'s `RENDER_EXTERNAL_URL`)

---

## Running Automated Tests

```bash
# Backend xUnit integration & cache invalidation suite
dotnet test backend/OrderFlow.Tests/OrderFlow.Tests.csproj

# Frontend Vitest component/API tests + TypeScript production build
cd frontend
npm test
npm run build
```

---

## Interview Talking Points

1. **EF Core Query & Transaction Optimization:** Read endpoints use `AsNoTracking()` with server-side pagination (`Skip`/`Take`) and explicit `.Include()` projections. Write paths (`CreateOrderAsync`) wrap stock validation, inventory decrements, order creation, and invoice issuance in an explicit `BeginTransactionAsync()` boundary—preventing partial writes or overselling.
2. **Atomic Cache-Epoch Invalidation in Redis:** Instead of scanning and deleting wildcard keys (`KEYS orders:*`), `CacheService` embeds a shared version token (`orderflow:cache_version`) into read keys. Any write (`POST /api/orders`, `PATCH /status`, `POST /pay`) rotates the version token in `O(1)` time, instantly invalidating all paginated and filtered query caches.
3. **Resilient Layered REST Design:** Input validation is enforced declaratively with `FluentValidation`, domain errors (`KeyNotFoundException`, `InvalidOperationException`) map cleanly to RFC 7807 `ProblemDetails` via `GlobalExceptionMiddleware`, and transient Redis outages degrade gracefully without dropping requests.
