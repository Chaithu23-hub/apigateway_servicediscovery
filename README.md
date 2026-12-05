# Microservices Demo

A .NET 8 learning application with an Ocelot gateway, Consul discovery, three independently deployable services, JWT bearer authentication, SQL Server persistence, and Docker Compose.

> This is a runnable educational baseline, not a production deployment template. Before production use, replace symmetric demo signing with a managed identity provider/asymmetric keys, use EF migrations, provision secrets with a secret manager, add rate limiting and distributed tracing, and harden SQL Server/network policies.

## Architecture

```mermaid
flowchart LR
    C[Client / Postman] --> G[Ocelot API Gateway]
    G -->|healthy instance lookup| R[(Consul)]
    P1[Product Service 1] -->|register + health check| R
    P2[Product Service 2] -->|register + health check| R
    U[User Service] -->|register + health check| R
    O[Order Service] -->|register + health check| R
    G --> P1
    G --> P2
    G --> U
    G --> O
    O -. synchronous HTTP via Docker DNS .-> P1
    P1 --> PD[(ProductsDb)]
    P2 --> PD
    U --> UD[(UsersDb)]
    O --> OD[(OrdersDb)]
    PD --> SQL[(SQL Server)]
    UD --> SQL
    OD --> SQL
```

Clients call only the gateway (`http://localhost:8080`). The User Service creates JWTs. The gateway authenticates protected routes, and the Product and Order services independently validate the same token before authorization. Public product reads and authentication endpoints do not require a token.

Product is deployed twice and shares `ProductsDb`. Each service owns a separate database. Order Service calls Product Service synchronously using an internal Docker DNS name and a 3-second timeout; internal requests do not loop through the public gateway.

### Clean Architecture and project dependencies

```text
MicroservicesDemo.slnx
├── ApiGateway/ApiGateway.API
├── BuildingBlocks/{Microservices.Security, Microservices.ServiceDiscovery}
└── Services/
    ├── ProductService/{ProductService.Domain, ProductService.Application,
    │                   ProductService.Infrastructure, ProductService.API, ProductService.UnitTests}
    ├── UserService/{UserService.Domain, UserService.Application,
    │                UserService.Infrastructure, UserService.API, UserService.UnitTests}
    └── OrderService/{OrderService.Domain, OrderService.Application,
                      OrderService.Infrastructure, OrderService.API, OrderService.UnitTests}
```

- **Domain** contains business entities, invariants, enums, and exceptions. It has no project dependencies.
- **Application** contains use cases, DTOs, and interfaces (ports) required by the use cases. It depends only on Domain.
- **Infrastructure** implements persistence and external integration ports using EF Core and SQL Server.
- **API** is the composition root: HTTP controllers, FluentValidation, JWT authentication, Swagger, logging, and health endpoints.
- **ServiceDiscovery** is a small cross-cutting infrastructure building block. It registers a service's configured address/health endpoint with Consul at host start and deregisters it at graceful shutdown.
- **Security** binds JWT settings to typed options, validates the configured signing key at startup, and applies the same token rules at the gateway and each protected service.

Controllers translate HTTP input/output and delegate work. The sample uses focused repository interfaces rather than generic repositories or a mediator framework. API DTOs are returned instead of EF entities.

## Technology notes

- **Ocelot** matches upstream routes, performs JWT checks for configured routes, resolves Consul service instances, and applies its Round Robin load balancer for Product routes.
- **Consul** stores instances and their health status. Registration includes an HTTP `/health` check every 10 seconds; critical instances are removed after the configured threshold.
- In this single-agent Compose demo, Ocelot uses a small custom Consul service builder to forward to each registered service address instead of the shared Consul node name. In a multi-node deployment, run a Consul agent alongside each host and revisit this builder.
- **Docker DNS** resolves stable container/service names within a Compose network. It is suitable for infrastructure and the Order-to-Product demo call. It does not provide health-aware registry queries by itself.
- **Consul discovery** returns registered, health-checked instances to the gateway. It is better suited to changing instance sets. Round Robin selects among instances available to Ocelot; health status changes propagate after checks and provider refresh.
- **EF Core** persists each service's data independently. `EnsureCreated` is used for zero-step local startup; it is not a substitute for versioned EF migrations in a real deployment.
- **JWT** is bearer-authenticated, issuer/audience/signature/lifetime validated, and carries a subject, email, and role. A configurable bootstrap Admin user makes role-protected Product writes testable.
- **FluentValidation** validates HTTP request fields. Domain constructors still enforce invariants so non-HTTP callers cannot bypass business rules.
- **Serilog** writes structured request/application logs to container stdout.

## Implementation roadmap (completed)

1. Established the solution, inward-only service layers, shared typed JWT configuration, and cross-cutting Consul registration.
2. Implemented Product CRUD/read use cases, SQL Server persistence, request validation, and role-protected writes.
3. Implemented customer registration/login, PBKDF2 password hashing, JWT issuance, and optional environment-configured Admin bootstrap.
4. Implemented authenticated order creation with synchronous Product lookup, bounded timeout, and explicit unavailable-service handling.
5. Configured Consul health-checked registration, Ocelot discovery, protected routes, and Round Robin Product routing.
6. Added Dockerfiles, SQL persistence volume, Compose health/dependency checks, xUnit unit/API tests, a Postman collection, a live-stack verification script, and this guide.

## Prerequisites

- .NET 8 SDK to build and test locally. A compatible newer SDK can also build the `net8.0` projects.
- Docker Desktop with the Linux container engine running.
- Postman (optional) or `curl`.

The project has been compiled using the .NET 10 SDK against the .NET 8 target. Docker Compose syntax is validated. Container startup requires an active Docker engine.

## Configuration and start

1. Copy `.env.example` to `.env`.
2. Replace `SQL_SA_PASSWORD`, `JWT_SIGNING_KEY`, and `ADMIN_PASSWORD` with local-only values. The JWT key must be at least 32 bytes. Keep `.env` out of source control.
3. Start the stack from the repository root:

   ```powershell
   docker compose up --build
   ```

4. Wait for all containers to become healthy. Gateway: `http://localhost:8080`; Consul UI: `http://localhost:8500`.
5. Shut down while preserving the database volume:

   ```powershell
   docker compose down
   ```

   To intentionally remove the local database volume as well, run `docker compose down -v`.

The Compose network is private except for gateway port 8080 and the Consul UI on port 8500. SQL Server and individual service ports are not published to the host. The named `sqlserver-data` volume persists SQL data.

## API endpoints

Base URL: `http://localhost:8080`

| Method | Path | Auth | Purpose |
|---|---|---|---|
| `GET` | `/api/products?page=1&pageSize=20` | Public | List products (maximum page size 100) |
| `GET` | `/api/products/{guid}` | Public | Get a product |
| `POST` | `/api/products` | Admin | Create a product |
| `POST` | `/api/auth/register` | Public | Register a Customer |
| `POST` | `/api/auth/login` | Public | Issue a one-hour JWT |
| `GET` | `/api/orders` | Authenticated | List the caller's orders |
| `GET` | `/api/orders/{id}` | Authenticated | Get one of the caller's orders |
| `POST` | `/api/orders` | Authenticated | Create an order after checking product availability |

Product request:

```json
{ "name": "Desk lamp", "description": "LED", "price": 24.50, "stock": 12 }
```

Order request:

```json
{ "productId": "PRODUCT_GUID_FROM_GET", "quantity": 1 }
```

### JWT walkthrough

Register a customer:

```powershell
curl.exe -X POST http://localhost:8080/api/auth/register `
  -H "Content-Type: application/json" `
  -d "{\"email\":\"customer@example.com\",\"password\":\"Correct-Horse-Battery-1\"}"
```

Log in with either that customer or the bootstrap Admin configured in `.env`. Use separate tokens: the Admin token is for creating products; the Customer token is for order requests.

```powershell
curl.exe -X POST http://localhost:8080/api/auth/login `
  -H "Content-Type: application/json" `
  -d "{\"email\":\"admin@example.local\",\"password\":\"YOUR_ADMIN_PASSWORD\"}"
```

Copy the Admin `accessToken` to `POST /api/products`, and the Customer `accessToken` to the Order endpoints using `Authorization: Bearer <token>`. Customer tokens cannot create products; the service enforces the Admin role even if a request bypasses the gateway.

Import [`postman/MicroservicesDemo.postman_collection.json`](./postman/MicroservicesDemo.postman_collection.json) into Postman, set the collection variables `adminPassword`, and run the login/create-product/customer-register/customer-login/order requests in sequence.

## Consul and load balancing

Open `http://localhost:8500`, then choose **Services**. `ProductService` should show `product-1` and `product-2`, both passing their `/health` checks. User and Order services also register by their configured names.

The gateway's Product routes specify `ServiceName: ProductService` and `LoadBalancerOptions.Type: RoundRobin`. Ocelot looks up healthy Consul instances for the service and selects them in round-robin order. Product responses include `X-Service-Instance` to make distribution observable:

```powershell
1..8 | ForEach-Object {
  (Invoke-WebRequest http://localhost:8080/api/products).Headers["X-Service-Instance"]
}
```

To observe health-aware selection, stop one instance, wait for its Consul health check to fail, then repeat the requests:

```powershell
docker compose stop product-service-2
docker compose start product-service-2
```

Allow a health-check interval/provider refresh before judging removal or recovery. A stopped service may produce temporary failures during that propagation window.

### Service-to-service calls and failures

Order Service uses an injected `HttpClient` to call Product Service over the private Compose network. Its timeout is three seconds. A missing product returns 404, insufficient stock returns 409, and downstream HTTP/timeout failures return 503. Caller cancellation is propagated to persistence and HTTP operations. The example uses Docker DNS (`product-service-1`) for this internal call; Ocelot uses Consul for client-to-service routing. For deployments where internal instances scale dynamically, replace that fixed internal address with a Consul-aware client or a dedicated internal load-balanced endpoint.

This initial order flow checks the available quantity but does not reserve/decrement inventory, so it is not safe against concurrent stock races. A production workflow needs an atomic Product-side reservation and a compensating action/outbox strategy for partial failures. Keep the dependency graph acyclic. If future workflows need asynchronous decoupling or reliable cross-service transactions, introduce messaging and an outbox deliberately rather than adding them to this baseline.

## Build and tests

```powershell
dotnet restore MicroservicesDemo.slnx
dotnet build MicroservicesDemo.slnx --no-restore
dotnet test MicroservicesDemo.slnx --no-build
```

The xUnit tests cover domain invariants, password hashing, API authentication/authorization, JWT issuance, and downstream failure handling using Arrange/Act/Assert. After Compose starts, run the live gateway/Consul/load-balancing/failure check:

```powershell
.\scripts\verify-compose.ps1
```

The script checks two registered healthy instances, verifies both instance IDs are returned through Ocelot, stops one Product instance, verifies Consul excludes it, and restarts it in a `finally` block. Container-level validation requires Docker Desktop to be running.

## Troubleshooting

- **Compose says a required variable is missing:** create `.env` from `.env.example` in the repository root.
- **SQL Server fails immediately:** use a strong SQL Server SA password, give SQL Server time to initialize, and inspect `docker compose logs sqlserver`.
- **API exits with a signing-key error:** configure `JWT_SIGNING_KEY` with at least 32 bytes; all services and the gateway must use the same value.
- **Gateway returns 401:** send a valid bearer token; confirm issuer, audience, and key match. Product writes require the configured Admin account.
- **Gateway returns 404 / services are missing:** inspect `docker compose logs consul product-service-1 product-service-2 user-service order-service api-gateway`; verify Consul services are healthy and check exact service names in `ocelot.json`.
- **Order create returns 503:** confirm Product Service is healthy and reachable at `product-service-1:8080` from the Compose network.
- **Port conflict:** change the host-side mapping (left side) in Compose, e.g. `18080:8080`; the internal container port remains 8080.
- **No Docker engine:** start Docker Desktop's Linux engine before `docker compose up`.

## Interview review

- **Why layers?** To keep business rules independent from web frameworks, databases, and deployment mechanisms.
- **Why validate at both API and Domain boundaries?** API validators provide useful field errors; domain invariants protect correctness regardless of the caller.
- **Why validate JWTs downstream as well as at the gateway?** Internal callers can bypass the gateway, so a service must not trust the network boundary alone.
- **Docker DNS vs Consul?** DNS resolves a network name; Consul adds service registration and health-aware discovery for changing instances.
- **How does Round Robin work here?** Ocelot's configured load balancer rotates across currently available instances returned for `ProductService`.
- **Why not use a generic repository or mediator?** The use cases are small; narrow interfaces communicate the real persistence needs without framework ceremony.
- **What changes for production?** Use migrations, managed identities/keys, a secret manager, resiliency policies with carefully bounded retries, tracing/metrics, rate limits, deployment orchestration, and transactional messaging/outbox only where requirements justify them.

## Saturday Learning & Task Assignment

**Assigned topic:** Explore the ASP.NET Core API Gateway using Ocelot, including routing, authentication, and load balancing; understand service discovery, service registration, dynamic lookup, and communication between microservices.

### Work Summary

Reviewed how this project combines Ocelot with Consul to route gateway requests to services, protect selected routes with JWT authentication, and load-balance Product Service requests across healthy instances.

### What I Learned

- Ocelot matches upstream paths and HTTP methods, then forwards requests using the configured service name. Product routes use Consul discovery and Round Robin load balancing.
- Protected routes require a bearer token at the gateway, and Product and Order services validate tokens themselves rather than trusting the gateway alone.
- Each service registers its configured address and health check with Consul and deregisters during graceful shutdown. Consul health status affects which Product Service instances are available to gateway routing.
- Gateway discovery and internal service communication are separate in this demo: Ocelot uses Consul, while Order Service calls `product-service-1` by its Docker DNS name.

### Steps Followed

- Read the existing architecture and technology notes in this guide and reviewed `docker-compose.yml`.
- Traced route templates, JWT settings, service names, and the Product load-balancer configuration in `ApiGateway/ApiGateway.API/ocelot.json`.
- Reviewed gateway setup in `ApiGateway/ApiGateway.API/Program.cs` and Consul registration, health-check, and deregistration behavior in `BuildingBlocks/Microservices.ServiceDiscovery/ConsulRegistrationService.cs`.
- Compared the gateway's Consul-based routing with the documented Order-to-Product Docker DNS call. No live Compose test or runtime experiment was performed for this report.

### Attachments Added

No separate attachment was added for this learning report. The repository includes the existing Postman collection at `postman/MicroservicesDemo.postman_collection.json`.

### Challenges Faced

The main distinction to keep clear is that gateway requests use Consul's registered, health-checked instances, while the Order-to-Product request uses a fixed Docker service name and does not perform Consul lookup.

### Time Spent

Learner study time was not provided. Add the actual time spent before submitting the Saturday utilization record.

### Action Status

Pending Review.
