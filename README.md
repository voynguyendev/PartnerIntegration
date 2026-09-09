# Partner Integration BFF

A .NET 8 Backend-for-Frontend (BFF) microservice that receives partner transactions, validates them, verifies the partner via a resilient HTTP call, and queues the transaction to RabbitMQ for downstream processing.

---

## Architecture

This solution follows **Clean Architecture** principles, split into three layers:

```
PartnerIntegration.sln
├── src/
│   ├── PartnerIntegration.Application    # Core — models, interfaces, validators, use cases
│   ├── PartnerIntegration.Infrastructure # Implementations — HttpClient+Polly, RabbitMQ, Mock API
│   └── PartnerIntegration.Api            # Entry point — controllers, JWT auth, Swagger
└── tests/
    └── PartnerIntegration.UnitTests      # xUnit tests for all layers
```

**Dependency flow:** `Api` → `Application` ← `Infrastructure`  
The `Application` project has **zero external dependencies** — it is fully testable in isolation.

### Key Design Decisions

| Concern | Decision | Rationale |
|---|---|---|
| Architecture | Clean Architecture (3 projects) | Clear separation; Application layer independently testable |
| Validation | FluentValidation | Expressive rules, easy unit testing, ISO 4217 currency list |
| Resilience | Polly via `Microsoft.Extensions.Http.Resilience` | Native .NET 8 pattern; 3-layer pipeline: Timeout → Retry → CircuitBreaker |
| Messaging | RabbitMQ + `RabbitMQ.Client` v7 | Widely used, simple to run locally with Docker |
| Security | JWT Bearer Authentication | Industry standard; demonstrates auth knowledge over API Key |
| Exception Handling | `IExceptionHandler` (.NET 8) | Consistent error responses with TraceId across all endpoints |

---

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (for Docker mode or RabbitMQ)

---

## Running Locally

### Option 1 — Docker Compose (Recommended)

```bash
docker-compose up --build
```

- API: `http://localhost:8080`
- Swagger UI: `http://localhost:8080/swagger`
- RabbitMQ Management: `http://localhost:15672` (guest/guest)

### Option 2 — Run API Directly

First, start RabbitMQ:
```bash
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:3-management-alpine
```

Then run the API:
```bash
cd src/PartnerIntegration.Api
dotnet run
```

API will be available at `http://localhost:5000` (or the port shown in terminal).

---

## Running Tests

```bash
# All tests
dotnet test

# With code coverage
dotnet test --collect:"XPlat Code Coverage" --results-directory ./coverage

# Generate HTML coverage report (requires reportgenerator)
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"coverage/**/coverage.cobertura.xml" -targetdir:"coverage-report" -reporttypes:Html
```

---

## API Documentation

### `POST /api/v1/partner/transactions`

Submits a partner transaction for validation and queuing.

**Headers:**
```
Authorization: Bearer <jwt-token>
Content-Type: application/json
```

**Request Body:**
```json
{
  "partnerId": "P-1001",
  "transactionReference": "TXN-99823",
  "amount": 250.00,
  "currency": "USD",
  "timestamp": "2024-05-10T14:30:00Z"
}
```

**Responses:**
| Status | Description |
|---|---|
| `202 Accepted` | Transaction queued successfully |
| `400 Bad Request` | Validation errors (invalid amount, currency, missing fields) |
| `401 Unauthorized` | Missing or invalid JWT token |
| `503 Service Unavailable` | Partner verification failed after retries |
| `500 Internal Server Error` | Messaging failure |

---

## Security — Getting a JWT Token

For development/testing, generate a token using [jwt.io](https://jwt.io) with:
- **Algorithm:** HS256
- **Issuer:** `PartnerIntegration.Api`
- **Audience:** `PartnerIntegration.Clients`
- **Secret:** `super-secret-key-change-in-production-min32chars!!`

Or use the Swagger UI at `/swagger` — click **Authorize** and enter `Bearer <token>`.

> ⚠️ **Production Note:** Replace the `Jwt:SecretKey` with a securely generated key stored in a secrets manager (Azure Key Vault, AWS Secrets Manager, etc.).

---

## Resilience Strategy

The Partner Verification HTTP client uses a 3-layer Polly pipeline:

```
Request
  │
  ├─ [1] Timeout: 1.5s per attempt
  │
  ├─ [2] Retry: 3 attempts, exponential backoff + jitter (200ms base)
  │         Triggers on: TimeoutException, HttpRequestException, TaskCanceledException
  │
  └─ [3] Circuit Breaker: opens after 50% failure rate over 5 requests (30s break)
```

---

## Mock Partner Verification API

As required by the spec, a mock Partner Verification endpoint is embedded in the same solution under `PartnerIntegration.Infrastructure`:

- **Endpoint:** `GET /api/mock/partner-verify/{partnerId}`
- **Behavior:** Returns `200 OK` 70% of the time, throws `TimeoutException` 30% of the time
