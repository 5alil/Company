# Company

Company is a business application built as **microservices**. It has a React frontend, an API gateway
(Backend for Frontend), and one .NET service for each business area. Every service owns its own Oracle schema.

It includes two working end-to-end examples that go from a React screen all the way to the database:

- **Sales → Customers**: name, email, phone
- **Inventory → Warehouses**: code, name, location

Both have full CRUD: list with search and paging, create, update and delete. Use them as the reference pattern when you build new features.

---

## Contents

- [Architecture](#architecture)
- [Tech stack](#tech-stack)
- [Repository layout](#repository-layout)
- [Services](#services)
- [Backend design](#backend-design)
- [Frontend design](#frontend-design)
- [How a request flows](#how-a-request-flows)
- [Getting started](#getting-started)
- [API documentation (Swagger)](#api-documentation-swagger)
- [Tests and quality checks](#tests-and-quality-checks)
- [Adding new work](#adding-new-work)
- [Project status](#project-status)
- [More documentation](#more-documentation)

---

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        UI["React app<br/>(Vite, :5173)"]
    end

    subgraph Gateway
        BFF["Web.Bff<br/>YARP reverse proxy<br/>:5016"]
    end

    subgraph Services
        SALES["Sales.Api<br/>:5087"]
        INV["Inventory.Api<br/>:5071"]
        MORE["Payments, Authorization,<br/>Audit ... (scaffolded)"]
    end

    subgraph Oracle["Oracle Free 23 (Docker, :1521)"]
        S[("SALES schema")]
        I[("INVENTORY schema")]
    end

    UI -- "/api/*" --> BFF
    BFF -- "/api/sales/*" --> SALES
    BFF -- "/api/inventory/*" --> INV
    BFF -. future routes .-> MORE
    SALES --> S
    INV --> I
```

Key ideas:

- **One service per bounded context.**
  - Sales, Inventory, Payments and the others are separate deployable APIs.
  - A service never references another service's code. It may only use that service's `*.Contracts` or a `Platform.*.Client` package. Architecture tests enforce this.
- **Database per service.**
  - Each service connects with its own Oracle user/schema (`SALES`, `INVENTORY`).
  - A service cannot read another service's tables.
- **Single entry point.**
  - The browser talks only to `Web.Bff`, a YARP gateway.
  - The gateway routes `/api/<service>/*` to the right service and strips the prefix.
  - It also adds the `X-Gateway` and `X-Upstream-Service` response headers, so you can see the hop in the browser's Network tab.
- **Domain-Driven Design inside each service.**
  - Each service has Domain, Application, Infrastructure, Api and Contracts layers, with strict reference rules.
- **Contract-first frontend.**
  - Every service publishes an OpenAPI document.
  - The frontend generates typed React Query clients from it with orval. Nobody writes these clients by hand.

---

## Tech stack

| Area | Technology |
|---|---|
| Backend | .NET 10 (SDK 10.0.404), ASP.NET Core minimal APIs, C# |
| Persistence | EF Core 10 + Oracle.EntityFrameworkCore, EF migrations |
| Database | Oracle Database Free 23 in Docker (`gvenzl/oracle-free`) |
| Gateway / BFF | YARP reverse proxy (`Web.Bff`) |
| API docs | Microsoft.AspNetCore.OpenApi + Swagger UI |
| Errors | RFC 7807 Problem Details (`400` / `404` / `409` with per-field errors) |
| Frontend | React 19, TypeScript, Vite |
| Data fetching | TanStack Query + orval-generated clients |
| Forms | react-hook-form + Zod |
| UI / i18n | SCSS Modules, i18next (Arabic default, RTL, plus English) |
| Testing | xUnit (backend), Vitest + Testing Library + MSW (frontend) |
| Quality | `TreatWarningsAsErrors`, central package management, ESLint (incl. folder boundaries), stylelint |

---

## Repository layout

```
Company/
├── backend/                     .NET solution (Company.sln)
│   ├── BuildingBlocks/          shared technical libraries (BB.*); never reference a service
│   │   ├── BB.Domain            Entity, AggregateRoot, ValueObject, Result, Error, domain events
│   │   ├── BB.Web               Result → ProblemDetails, OpenAPI + Swagger setup
│   │   └── BB.Application, BB.Infrastructure, BB.Messaging, BB.Security, BB.Observability
│   │                            (empty projects reserved for shared code)
│   ├── Services/                business services
│   │   ├── Sales/               src/ (Domain, Application, Infrastructure, Api, Contracts), tests/, docs/, deploy/
│   │   ├── Inventory/
│   │   └── Payments/
│   ├── Platform/                cross-cutting platform services
│   │   ├── Authorization/       AuthZ.* + Platform.Authorization.Client
│   │   ├── Audit/               Audit.* + Platform.Audit.Client
│   │   └── Files, MasterData, Notification, Scheduler, Workflow   (placeholders)
│   ├── BFF/Web.Bff/             API gateway (YARP)
│   ├── Tests/                   solution-wide architecture tests
│   ├── *.slnf                   one solution filter per service
│   ├── Directory.Build.props    shared build settings
│   └── Directory.Packages.props central NuGet versions
├── frontend/                    React application
│   ├── src/app/                 shell, router, layout, auth wiring
│   ├── src/modules/             one folder per business module (sales, inventory, ...)
│   ├── src/shared/              api client, ui kit, i18n, auth, hooks, styles
│   ├── generators/              plop generators for modules and features
│   └── orval.config.ts          OpenAPI → TypeScript client generation
└── SCAFFOLD-REVIEW.md           full backend tree and project references
```

---

## Services

| Service | Port (dev) | Gateway route | Database schema | Status |
|---|---|---|---|---|
| `Web.Bff` (gateway) | 5016 | — | — | Running: routes Sales and Inventory, combined Swagger page |
| `Sales.Api` | 5087 | `/api/sales/*` | `SALES` | Working: Customers CRUD |
| `Inventory.Api` | 5071 | `/api/inventory/*` | `INVENTORY` | Working: Warehouses CRUD |
| `Payments.Api` | — | — | — | Scaffolded |
| `AuthZ.Api` (Authorization) | — | — | — | Scaffolded |
| `Audit.Api` | — | — | — | Scaffolded |
| Files, MasterData, Notification, Scheduler, Workflow | — | — | — | Folders reserved |

---

## Backend design

Each service follows the same layering:

| Layer | Responsibility | May reference |
|---|---|---|
| `*.Domain` | Aggregates, value objects, business rules, repository interfaces. Returns `Result`, never throws for business errors. | `BB.Domain` |
| `*.Contracts` | Public messages / DTOs other services may use | nothing |
| `*.Application` | Use cases: one folder per command/query with its handler; read-store and unit-of-work ports | Domain, Contracts, `BB.Application` |
| `*.Infrastructure` | EF Core `DbContext`, configurations, repositories, read models, migrations | Application, `BB.Infrastructure`, `BB.Messaging` |
| `*.Api` | Minimal-API endpoints, request records, permissions, `Program.cs` host | Application, Infrastructure, `BB.Web`, `BB.Security`, `BB.Observability` |

How a feature is laid out, using Sales → Customers as the example:

```
Sales.Domain/Customers/                 Customer (aggregate), CustomerId, CustomerErrors, ICustomerRepository
Sales.Domain/Shared/ValueObjects/       Email
Sales.Application/Features/Customers/   Commands/{Create,Update,Delete}Customer, Queries/{ListCustomers,GetCustomerById}
Sales.Infrastructure/Persistence/       SalesDbContext, Configurations/, Repositories/, ReadModels/, Migrations/
Sales.Api/Endpoints/Customers/          CustomerEndpoints.cs
Sales.Api/Requests/                     CustomerRequest.cs
```

Conventions:

- **Errors are values.**
  - Domain and application code return `Result` / `Result<T>` with typed `Error`s (Validation, NotFound, Conflict).
  - `BB.Web` turns them into Problem Details:
    - **400:** validation, with an `errors` object keyed by field.
    - **404:** not found.
    - **409:** conflict, such as "email already used", also with per-field `errors`.
- **Writes vs reads.**
  - Commands go through the aggregate, the repository and `IUnitOfWork.SaveChangesAsync`. One `SaveChanges` is one transaction.
  - Queries use a read store with `AsNoTracking`.
- **Migrations.**
  - Each service has its own EF migrations and migration-history table in its own schema.
  - In `Development` they are applied automatically on startup.
- **Time** comes from `IClock` (`SystemClock` in Infrastructure), so it can be faked in tests.

---

## Frontend design

- `src/app/` is the app shell: router, layout (topbar, sidebar, mobile drawer), auth provider, error pages.
  - `app/modules.ts` lists the mounted business modules.
- `src/modules/<module>/` holds one folder per business area, each exporting routes, navigation and permissions.
  - Every feature is a vertical slice:
    ```
    modules/sales/features/customers/
      CustomersPage.tsx          page: list, search, paging, dialogs
      api/                       React Query hooks (the only place that imports generated clients at runtime)
      components/                table, form dialog
      schema.ts                  Zod schema (same rules as the backend aggregate)
      customers.test.tsx         Vitest + MSW tests
    ```
- `src/shared/` holds code shared across modules:
  - `api/`: the single HTTP client, Problem Details → `ApiError`, query client, and generated clients under `api/generated/<service>/`
  - `ui/`, `i18n/`, `auth/`, `hooks/`, `styles/`
- ESLint boundary rules stop modules from importing `app/` or each other. `shared/` cannot import modules.
- Routes declare `handle: { permission }` and the router wraps them in a permission guard.

---

## How a request flows

Example: saving a new customer.

1. **Frontend:**
   - `CustomerFormDialog` validates the input with Zod. If it is invalid, no request is sent.
   - `CustomersPage` calls `useCreateCustomerMutation()`.
   - The mutation calls the generated `createCustomer()`, which uses `httpClient.httpRequest`. The client adds:
     - the `/api` prefix
     - `X-Correlation-Id`
     - the bearer token
     - JSON headers
   - In development, the Vite dev server proxies `/api/*` to `Web.Bff` on `:5016`.
2. **Gateway:** `Web.Bff` matches `/api/sales/{**}`. It then:
   - strips `/api/sales`
   - adds the `X-Forwarded-*` headers, including `X-Forwarded-Prefix`
   - forwards the request to `Sales.Api` on `:5087`
3. **Service:**
   - `CustomerEndpoints.CreateCustomer` maps the request to a `CreateCustomerCommand`.
   - `CreateCustomerCommandHandler` runs `Customer.Create(...)`, which applies the domain rules.
   - The handler checks that the email is unique and adds the customer through the repository.
   - `UnitOfWork.SaveChangesAsync` runs the `INSERT` into `SALES.CUSTOMERS`.
4. **Response:**
   - On success: `201 Created` with a `CustomerDto`. The frontend invalidates the customers list, which refetches.
   - On failure: `400` or `409` Problem Details. The frontend maps them to messages under each form field.

---

## Getting started

### Prerequisites

- .NET SDK 10.0.404 or later 10.0.x (`backend/global.json`)
- Node.js 22 LTS or newer, and npm
- Docker Desktop

### 1. Start Oracle and create the service users

```bash
docker run -d --name company-oracle -p 1521:1521 \
  -e ORACLE_PASSWORD=OracleDev123 \
  -e APP_USER=SALES -e APP_USER_PASSWORD=SalesDev123 \
  gvenzl/oracle-free:23-slim-faststart

# once the container is healthy:
docker exec company-oracle createAppUser INVENTORY InventoryDev123 FREEPDB1
```

> These passwords are throwaway local values. They match the `appsettings.Development.json` files.
> Never reuse them in a shared or production environment. Give real environments their own credentials through configuration or a secret store.

### 2. Build and run the backend

The commands below are run from the `backend/` folder. Run each one in its own terminal.

```bash
dotnet tool restore
dotnet build Company.sln

dotnet run --project Services/Sales/src/Sales.Api --launch-profile http          # :5087, applies migrations
dotnet run --project Services/Inventory/src/Inventory.Api --launch-profile http  # :5071, applies migrations
dotnet run --project BFF/Web.Bff --launch-profile http                           # :5016 gateway
```

Health checks: `http://localhost:5016/health`, `http://localhost:5087/health`, `http://localhost:5071/health`.

### 3. Run the frontend

```bash
cd frontend
npm install
npm run dev        # http://localhost:5173
```

Open:

- http://localhost:5173/sales/customers
- http://localhost:5173/inventory/warehouses

Sign-in is not implemented in the backend yet. In development, `VITE_API_MOCKING=true` (`.env.development`) makes MSW mock **only** the `/bff/auth` endpoints with a dev user. All `/api` calls go through the real gateway and services.

---

## API documentation (Swagger)

Swagger UI is available in the Development environment only.

| URL | What |
|---|---|
| http://localhost:5016/swagger | All services on one page through the gateway. Pick one in "Select a definition". |
| http://localhost:5016/api/sales/swagger | Sales, through the gateway |
| http://localhost:5016/api/inventory/swagger | Inventory, through the gateway |
| http://localhost:5087/swagger, http://localhost:5071/swagger | Each service directly |
| `<service>/openapi/v1.json` | Raw OpenAPI document (used by orval) |

"Try it out" on the gateway pages sends real requests through `Web.Bff`.

---

## Tests and quality checks

Backend, from `backend/`:

```bash
dotnet build Company.sln     # warnings are errors
dotnet test Company.sln      # domain, application, integration and architecture tests
```

Frontend, from `frontend/`:

```bash
npm run typecheck
npm run lint                 # ESLint (incl. folder boundaries) + stylelint
npm test                     # Vitest
npm run build                # production build to dist/
```

---

## Adding new work

- **New backend feature:** copy the Customers/Warehouses pattern. You need:
  - an aggregate and its errors in Domain
  - a command or query with its handler in Application
  - the EF configuration and repository in Infrastructure
  - the endpoints and request record in Api

  Then add a migration:
  ```bash
  dotnet ef migrations add <Name> \
    --project Services/<Svc>/src/<Svc>.Infrastructure \
    --startup-project Services/<Svc>/src/<Svc>.Api \
    --output-dir Persistence/Migrations
  ```
- **Expose a service through the gateway:**
  - Add a route and a cluster in `backend/BFF/Web.Bff/appsettings.json`. Copy the `sales` route, including its transforms.
  - Add its Swagger endpoint in `Web.Bff/Program.cs`.
  - In the service's `Program.cs`, call `AddServiceApiDocs` / `UseGatewayForwardedHeaders` / `MapServiceApiDocs`.
- **Regenerate frontend clients** after an API change, with the gateway and the service running:
  ```bash
  cd frontend && npm run generate:api
  ```
  For a new service, first add it to `orval.config.ts`.
- **New frontend module or feature:**
  ```bash
  npm run generate:module -- <name>
  npm run generate:feature -- <module> <feature> page
  ```

---

## Project status

- **Working:**
  - Sales → Customers and Inventory → Warehouses, from React through the gateway, the services and Oracle.
  - Swagger for both services.
- **Not wired yet:**
  - **Authentication / authorization:**
    - The services define permissions such as `Sales.Customers.View` / `Sales.Customers.Manage`, but do not enforce them yet.
    - `Web.Bff` has no `/bff/auth` endpoints yet. The frontend mocks them in development.
  - **Other services:** Payments, Authorization, Audit and the remaining platform services are scaffolds.
  - **Docker images and containers:**
    - The gateway's base config targets `http://sales-api:8080` / `http://inventory-api:8080`.
    - `appsettings.Development.json` points it at `localhost`.
- **Out of scope for now:** messaging between services and production deployment.

---

## More documentation

- [`backend/README.md`](backend/README.md): backend rules, solution filters, how to run the reference examples
- [`frontend/README.md`](frontend/README.md): frontend scripts, decisions, open items
- [`SCAFFOLD-REVIEW.md`](SCAFFOLD-REVIEW.md): full backend project tree and references
