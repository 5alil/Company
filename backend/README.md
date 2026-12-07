# Company

Backend solution organised by Domain-Driven Design: one isolated service per bounded context.

| Folder | Content |
|---|---|
| `BuildingBlocks/` | Shared technical building blocks (`BB.*`). Must never reference a service. |
| `Services/` | Business services (Sales, Inventory, Payments). Each has `docs/`, `src/`, `tests/`, `deploy/`. |
| `Platform/` | Platform services (Authorization, Audit, ...) + the `Platform.*.Client` packages used by services. |
| `BFF/` | `Web.Bff`: Backend for Frontend built on YARP. |
| `Tests/` | `Solution.ArchitectureTests`: enforces isolation between services. |

Per service: `Domain` → `BB.Domain` only; `Contracts` → nothing; `Application` → `Domain` + `Contracts` + `BB.Application`;
`Infrastructure` → `Application` + `BB.Infrastructure` + `BB.Messaging`; `Api` (host) → `Application` + `Infrastructure` + `BB.Web/Security/Observability`.
Cross-service references are allowed **only** to another service's `*.Contracts` or a `Platform.*.Client` package.

Solution filters: `Sales.slnf`, `Inventory.slnf`, `Payments.slnf`, `Authorization.slnf`, `Audit.slnf`.

```
dotnet build Company.sln
dotnet test Company.sln
```

## Reference example: Sales → Customers (full CRUD down to Oracle)

`React (Vite :5173) → /api/sales/* → Web.Bff (YARP :5016) → Sales.Api (:5087) → EF Core → Oracle (SALES schema)`

| Layer | Where |
|---|---|
| Domain | `Sales.Domain/Customers` (aggregate, id, errors, repository port), `Shared/ValueObjects/Email.cs` |
| Application | `Sales.Application/Features/Customers` (one folder per command/query + handler) |
| Infrastructure | `Sales.Infrastructure/Persistence` (`Configurations/`, `Repositories/`, `ReadModels/`, `Migrations/`, DbContext) |
| API | `Sales.Api/Endpoints/Customers/CustomerEndpoints.cs`, body in `Sales.Api/Requests/CustomerRequest.cs`; errors → ProblemDetails via `BB.Web/ResultHttpExtensions.cs` |
| Gateway | `BFF/Web.Bff/appsettings*.json` → `ReverseProxy` |
| Frontend | `frontend/src/modules/sales/features/customers` |

Run it locally (dev only; the passwords below are throwaway local values):

```
docker run -d --name company-oracle -p 1521:1521 -e ORACLE_PASSWORD=OracleDev123 -e APP_USER=SALES -e APP_USER_PASSWORD=SalesDev123 gvenzl/oracle-free:23-slim-faststart
dotnet run --project Services/Sales/src/Sales.Api --launch-profile http   # applies EF migrations on start (Development)
dotnet run --project BFF/Web.Bff --launch-profile http
cd ../frontend && npm run dev                                             # open http://localhost:5173/sales/customers
```

- New migration: `dotnet ef migrations add <Name> --project Services/Sales/src/Sales.Infrastructure --startup-project Services/Sales/src/Sales.Api --output-dir Persistence/Migrations` (`dotnet tool restore` first).
- Regenerate the TS client after an API change (Web.Bff + Sales.Api running): `cd frontend && npm run generate:api`.
### Second example: Inventory → Warehouses (separate service, separate schema)

Same layering, in `Services/Inventory`: `Inventory.Domain/Warehouses`, `Inventory.Application/Features/Warehouses`,
`Inventory.Infrastructure/Persistence`, `Inventory.Api/Endpoints/Warehouses` + `Requests/WarehouseRequest.cs`.
Own Oracle user/schema `INVENTORY` (cannot see `SALES`), own API on :5071, routed by Web.Bff as `/api/inventory/*`.
Frontend: module `frontend/src/modules/inventory`, screen `/inventory/warehouses`.

```
docker exec company-oracle createAppUser INVENTORY InventoryDev123 FREEPDB1   # once, after the container is created
dotnet run --project Services/Inventory/src/Inventory.Api --launch-profile http
```

### API documentation (Swagger UI, Development only)

| URL | What |
|---|---|
| http://localhost:5016/swagger | All services on one page (gateway), pick one in "Select a definition" |
| http://localhost:5016/api/sales/swagger, http://localhost:5016/api/inventory/swagger | One service, through the gateway |
| http://localhost:5087/swagger, http://localhost:5071/swagger | One service, direct |
| `<service>/openapi/v1.json` | The OpenAPI document (also what orval reads) |

- Set up once in `BB.Web/ApiDocumentationExtensions.cs` (`AddServiceApiDocs`, `UseGatewayForwardedHeaders`, `MapServiceApiDocs`); a new service calls these three in `Program.cs`.
- The gateway sends `X-Forwarded-Prefix: /api/<service>`, so the document's server URL and "Try it out" go through Web.Bff.
- Describe endpoints with `WithSummary`/`WithDescription`/`Produces*` and `[Description]` on request records (see `CustomerEndpoints.cs`).

- Auth is not wired yet: the frontend mocks only `/bff/auth` with MSW, and the API does not enforce `SalesPermissions` (TODO in `CustomerEndpoints`).
