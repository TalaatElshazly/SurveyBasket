<div align="center">

# 📊 SurveyBasket API

**A Production-Grade RESTful Platform for Online Surveys, Tamper-Proof Voting & Real-Time Analytics**

![.NET 11](https://img.shields.io/badge/.NET-11.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![Clean Architecture](https://img.shields.io/badge/Architecture-Clean%20%2B%20CQRS-0A7EA4?style=for-the-badge)
![EF Core 11](https://img.shields.io/badge/EF%20Core-11.0-512BD4?style=for-the-badge&logo=microsoftsqlserver&logoColor=white)
![MediatR 15](https://img.shields.io/badge/MediatR-15.0-2E8B57?style=for-the-badge)
![Scalar OpenAPI](https://img.shields.io/badge/Docs-OpenAPI%20%2B%20Scalar-111827?style=for-the-badge)

</div>

---

## 📖 Overview

**SurveyBasket** is an enterprise-ready ASP.NET Core Web API engineered on **.NET 11** using **Clean Architecture**, **CQRS (Command Query Responsibility Segregation)**, the **Repository & Unit of Work Pattern**, and a strict, exception-free **Result Pattern**.

It empowers organizations to author time-boxed polls, manage multi-option questions, collect verified one-vote-per-user responses under high concurrency, and inspect real-time voting analytics—protected by **fine-grained permission-based authorization (RBAC)**, **HMAC-hashed Refresh Token rotation with reuse detection**, **Security Audit Logging**, **CORS**, **Rate Limiting**, and **HybridCache**.

---

## ✨ Key Capabilities

| Domain | Highlights |
| :--- | :--- |
| **Polls Lifecycle** | Full CRUD, `DateOnly` scheduling (`StartsAt` / `EndsAt`), instant publish/unpublish toggling, duplicate-title prevention, and `HybridCache` invalidation. |
| **Questions & Answers** | Scoped per poll with search filtering, minimum 2 distinct options validation, smart answer reconciliation on update, and soft activation toggling. |
| **Secure Voting Engine** | Enforces active poll window, active question completeness, and strict single-submission guarantees via both application checks and a SQL Server composite unique index `(PollId, UserId)`. |
| **Real-Time Analytics** | Full voter breakdown, daily voting time-series (`votes-per-day`), and per-question option counts & percentages (`votes-per-question`). |
| **Identity & Token Security** | Stateless JWT (`HS256` UTF-8), **HMAC-SHA256 hashed Refresh Tokens**, automatic rotation, **Refresh Token Reuse Detection** (revokes all active sessions on replay), and account lockout protection. |
| **Dynamic RBAC Permissions** | Claim-driven `[HasPermission(...)]` authorization backed by `PermissionAuthorizationPolicyProvider`, custom Role CRUD, User management, and automatic startup seeding. |
| **Resilience & Observability** | Serilog structured logging, `GlobalExceptionHandler` translating concurrent SQL unique constraint races (`2601`/`2627`) into RFC 9457 `409 Conflict ProblemDetails`, CORS policies, 4-tier Rate Limiting, and `/health` readiness probes. |

---

## 🏗️ Architectural Design

### 1. Clean Architecture Layering

Dependencies point strictly inward toward `SurveyBasket.Domain`. Layer boundaries are continuously enforced by automated **NetArchTest** rules in `SurveyBasket.Domain.UnitTests`.

```mermaid
flowchart TB
    subgraph Presentation ["Presentation Layer (SurveyBasket.Api)"]
        Controllers["Thin REST Controllers"]
        Middleware["CORS • RateLimiter • GlobalExceptionHandler • Scalar OpenAPI"]
    end

    subgraph Infrastructure ["Infrastructure Layer (SurveyBasket.Infrastructure)"]
        EF["ApplicationDbContext (EF Core 11 / SQL Server)"]
        Repos["Generic & Specialized Repositories + UnitOfWork"]
        AuthInfra["ASP.NET Identity • JwtProvider • PermissionPolicyProvider • AuditService"]
    end

    subgraph Application ["Application Layer (SurveyBasket.Application)"]
        CQRS["CQRS Commands & Queries (MediatR 15)"]
        Behaviors["Pipeline Behaviors: LoggingBehavior & ValidationBehavior"]
        Mapping["FluentValidation • Mapster • HybridCache"]
    end

    subgraph Domain ["Domain Layer (SurveyBasket.Domain)"]
        Entities["Entities: Poll, Question, Answer, Vote, VoteAnswer, SecurityAuditLog"]
        Primitives["Result<T> • Error • ValidationError • Permissions"]
        Abstractions["IRepository<T> • IPollRepository • IQuestionRepository • IVoteRepository • IUnitOfWork"]
    end

    Presentation --> Application
    Presentation --> Infrastructure
    Infrastructure --> Application
    Application --> Domain
```

### 2. CQRS & Result Pattern Request Pipeline

Business validation and domain errors **never** rely on throwing exceptions for control flow. Every Command and Query returns `Result` or `Result<TResponse>`, which thin controllers map deterministically to HTTP `2xx` responses or RFC 9457 `ProblemDetails`.

```mermaid
sequenceDiagram
    autonumber
    participant Client as Client / Frontend
    participant MW as Middleware (CORS → Auth → RateLimit)
    participant Ctl as Thin Controller
    participant Med as MediatR Pipeline
    participant Val as ValidationBehavior (FluentValidation)
    participant Hdl as Command / Query Handler
    participant UoW as Repository + UnitOfWork
    participant DB as SQL Server

    Client->>MW: HTTP Request + Bearer JWT
    MW->>Ctl: Authorized Request
    Ctl->>Med: ISender.Send(Command / Query)
    Med->>Val: ValidateAsync(All Validators)
    alt Validation Failed
        Val-->>Ctl: Result.Failure(ValidationError)
        Ctl-->>Client: 400 Bad Request (RFC 9457 ProblemDetails)
    else Valid Request
        Val->>Hdl: Next()
        Hdl->>UoW: Domain Checks + Persistence
        UoW->>DB: Parameterized SQL / Transaction
        DB-->>UoW: Rows / Entities
        UoW-->>Hdl: Domain Data
        Hdl-->>Ctl: Result.Success(DTO) or Result.Failure(DomainError)
        Ctl-->>Client: 200 / 201 / 204 or Mapped ProblemDetails (404 / 409 / 403)
    end
```

### 3. Database Entity-Relationship Model

```mermaid
erDiagram
    ApplicationUser ||--o{ RefreshToken : "owns"
    ApplicationUser ||--o{ Vote : "submits"
    Poll ||--o{ Question : "contains"
    Poll ||--o{ Vote : "receives"
    Question ||--o{ Answer : "offers"
    Vote ||--|{ VoteAnswer : "records"
    Question ||--o{ VoteAnswer : "answered_in"
    Answer ||--o{ VoteAnswer : "selected_in"

    Poll {
        int Id PK
        string Title UK
        string Summary
        bool IsPublished
        date StartsAt
        date EndsAt
    }
    Question {
        int Id PK
        int PollId FK
        string Content
        bool IsActive
    }
    Answer {
        int Id PK
        int QuestionId FK
        string Content
        bool IsActive
    }
    Vote {
        int Id PK
        int PollId FK
        string UserId FK
        datetime2 SubmittedOn
    }
    VoteAnswer {
        int Id PK
        int VoteId FK
        int QuestionId FK
        int AnswerId FK
    }
    SecurityAuditLog {
        bigint Id PK
        datetimeoffset OccurredAtUtc
        string EventType
        bool IsSuccess
        string Severity
        string FailureReason
        string IpAddress
    }
```

---

## 📂 Solution Structure

```text
SurveyBasket/
├── .config/
│   └── dotnet-tools.json                   # Local CLI tools (dotnet-ef 11.0.0)
├── .github/workflows/
│   └── ci.yml                              # GitHub Actions Build & Test pipeline
├── src/
│   ├── SurveyBasket.Domain/                # Enterprise Domain (Zero external package dependencies)
│   │   ├── Abstractions/                   # Result, Result<T>, Error, ValidationError, PaginatedList
│   │   ├── Constants/                      # Permissions, DefaultRoles, DefaultUsers, RateLimitPolicies
│   │   ├── Entities/                       # Poll, Question, Answer, Vote, VoteAnswer, SecurityAuditLog
│   │   ├── Errors/                         # PollErrors, QuestionErrors, VoteErrors, UserErrors, RoleErrors
│   │   └── Repositories/                   # IRepository<T>, IPollRepository, IQuestionRepository, IVoteRepository, IUnitOfWork
│   ├── SurveyBasket.Application/           # Use Cases & CQRS Orchestration
│   │   ├── Abstractions/                   # ICommand, IQuery, Handlers & Service Contracts
│   │   ├── Behaviors/                      # LoggingBehavior & ValidationBehavior
│   │   ├── Common/Mapping/                 # Mapster IRegister Configurations
│   │   └── Features/                       # Vertical Slices: Polls, Questions, Votes, Results, Auth, Account, Users, Roles
│   ├── SurveyBasket.Infrastructure/        # External Concerns & Persistence
│   │   ├── Identity/                       # ApplicationUser, ApplicationRole, JwtProvider, PermissionAuthorization
│   │   ├── Persistence/                    # ApplicationDbContext, Configurations, Repositories, Migrations, DatabaseInitializer
│   │   └── Services/                       # AuthIdentityService, SecurityAuditService, Account/User/Role Services
│   └── SurveyBasket.Api/                   # HTTP Delivery Layer
│       ├── Common/                         # HasPermissionAttribute & ResultExtensions.ToProblem()
│       ├── Controllers/                    # 8 Thin MediatR Controllers
│       ├── Middleware/                     # GlobalExceptionHandler
│       └── Program.cs                      # Middleware pipeline & startup orchestration
├── tests/
│   ├── SurveyBasket.Domain.UnitTests/      # Domain rules + NetArchTest Clean Architecture tests
│   └── SurveyBasket.Application.UnitTests/ # CQRS Handler & ValidationBehavior unit tests
├── Directory.Build.props                   # Shared compiler & analyzer settings (net11.0)
├── Directory.Packages.props                # Central Package Management (CPM)
├── Dockerfile                              # Multi-stage .NET 11 container build
├── docker-compose.yml                      # One-command API + SQL Server 2022 stack
└── SurveyBasket.slnx                       # Modern XML Solution file
```

---

## 🔌 API Endpoints Catalog

### Authentication & Account

| Method | Route | Access | Rate Limit | Purpose |
| :--- | :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/register` | Public | `auth-sliding` | Register a new `Member` voter account |
| `POST` | `/api/auth/login` | Public | `auth-sliding` | Authenticate & receive JWT + Refresh Token |
| `POST` | `/api/auth/refresh` | Public | `auth-sliding` | Rotate JWT & Refresh Token (with reuse detection) |
| `PUT` | `/api/auth/revoke` | Authenticated | `auth-sliding` | Revoke an active Refresh Token |
| `GET` | `/api/account` | Authenticated | `api-bucket` | View current user profile |
| `PUT` | `/api/account/info` | Authenticated | `api-bucket` | Update first & last name |
| `PUT` | `/api/account/change-password` | Authenticated | `api-bucket` | Change current user password |

### Polls, Questions, Voting & Analytics

| Method | Route | Permission / Access | Purpose |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/polls` | `polls:read` | List all polls |
| `GET` | `/api/polls/current` | Authenticated | List currently active published polls (Cached via `HybridCache`) |
| `GET` | `/api/polls/{id}` | `polls:read` | Get poll details by ID |
| `POST` | `/api/polls` | `polls:add` | Create a new poll |
| `PUT` | `/api/polls/{id}` | `polls:update` | Update an existing poll |
| `DELETE` | `/api/polls/{id}` | `polls:delete` | Delete a poll |
| `PUT` | `/api/polls/{id}/toggle-publish` | `polls:update` | Publish or unpublish a poll |
| `GET` | `/api/polls/{pollId}/questions` | `questions:read` | List questions & active answers (`?search=...`) |
| `GET` | `/api/polls/{pollId}/questions/{id}` | `questions:read` | Get question details |
| `POST` | `/api/polls/{pollId}/questions` | `questions:add` | Add question with ≥ 2 distinct answers |
| `PUT` | `/api/polls/{pollId}/questions/{id}` | `questions:update` | Update question & reconcile answers |
| `PUT` | `/api/polls/{pollId}/questions/{id}/toggle-status` | `questions:update` | Activate or deactivate a question |
| `GET` | `/api/polls/{pollId}/votes` | Authenticated | Fetch active ballot questions for voting |
| `POST` | `/api/polls/{pollId}/votes` | Authenticated | Submit ballot answers (one vote per user per poll) |
| `GET` | `/api/polls/{pollId}/results` | `results:read` | Detailed voter submissions for a poll |
| `GET` | `/api/polls/{pollId}/results/votes-per-day` | `results:read` | Daily vote count aggregation |
| `GET` | `/api/polls/{pollId}/results/votes-per-question` | `results:read` | Answer distribution counts & percentages |

### Administration (Users, Roles & Health)

| Method | Route | Permission / Access | Purpose |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/users` | `users:read` | List all users and assigned roles |
| `GET` | `/api/users/{id}` | `users:read` | Get user by ID |
| `POST` | `/api/users` | `users:add` | Create user with specific roles |
| `PUT` | `/api/users/{id}` | `users:update` | Update user details & roles |
| `PUT` | `/api/users/{id}/toggle-status` | `users:update` | Enable or disable a user account |
| `PUT` | `/api/users/{id}/unlock` | `users:update` | Clear account lockout |
| `GET` | `/api/roles` | `roles:read` | List roles (`?includeDisabled=true`) |
| `GET` | `/api/roles/{id}` | `roles:read` | Get role details and permission claims |
| `POST` | `/api/roles` | `roles:add` | Create a custom role with permissions |
| `PUT` | `/api/roles/{id}` | `roles:update` | Update role name & permission claims |
| `PUT` | `/api/roles/{id}/toggle-status` | `roles:update` | Soft-disable or restore a role |
| `GET` | `/health` | Public | Database & API health probe |

---

## 🚀 Getting Started

### Prerequisites

- **.NET 11 SDK** (`11.0.100` or newer)
- **SQL Server** (Local/Developer/Express or Docker)

### Option A: Run Locally

1. **Clone the repository**
   ```bash
   git clone https://github.com/TalaatElshazly/SurveyBasket.git
   cd SurveyBasket
   ```

2. **Configure User Secrets (Connection String, JWT Key, Optional Seed Admin & MediatR License)**
   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=SurveyBasketDb;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;" --project src/SurveyBasket.Api
   dotnet user-secrets set "Jwt:Key" "<YOUR_RANDOM_SIGNING_KEY_MIN_32_CHARS>" --project src/SurveyBasket.Api
   dotnet user-secrets set "AdminSeed:Email" "<YOUR_ADMIN_EMAIL>" --project src/SurveyBasket.Api
   dotnet user-secrets set "AdminSeed:Password" "<YOUR_STRONG_ADMIN_PASSWORD>" --project src/SurveyBasket.Api
   dotnet user-secrets set "MediatR:LicenseKey" "<YOUR_MEDIATR_COMMUNITY_OR_COMMERCIAL_KEY>" --project src/SurveyBasket.Api
   ```
   > **Note on MediatR v15:** Claim a free Community Edition key (for individuals, education, and qualifying organizations) at [mediatr.io](https://mediatr.io) and set `MediatR:LicenseKey` via User Secrets or environment variable `MediatR__LicenseKey`.

3. **Configure CORS**
   Adjust `Cors:AllowedOrigins` in `src/SurveyBasket.Api/appsettings.json` to match your frontend hostnames.

4. **Run the API (Auto-Migrates & Seeds Default Roles + Configured Admin)**
   ```bash
   dotnet run --project src/SurveyBasket.Api
   ```
   - **Interactive Scalar API Reference:** `http://localhost:5136/scalar/v1` (or `https://localhost:7057/scalar/v1`)
   - **OpenAPI JSON Spec:** `http://localhost:5136/openapi/v1.json`
   - **Health Check:** `http://localhost:5136/health`

### Option B: Run with Docker Compose

1. Copy `.env.example` to `.env` (ignored by Git) and fill in your secrets:
   ```bash
   cp .env.example .env
   ```
2. Launch the stack:
   ```bash
   docker compose up --build -d
   ```
   - API will be available at `http://localhost:8080/scalar/v1` and `/health`.

---

## 🧪 Running Automated Tests

The test suite includes **NetArchTest** architectural boundary verification, Domain invariant unit tests, and Application CQRS handler + `ValidationBehavior` unit tests:

```bash
dotnet test SurveyBasket.slnx --configuration Release
```

---

## 🛡️ Security & CORS Configuration

- **CORS (`Cors:AllowedOrigins`)**: Pre-configured in `appsettings.json` for modern SPA ports (`http://localhost:3000`, `http://localhost:4200`, `http://localhost:5173`) with `AllowCredentials()`, `AllowAnyHeader()`, and `AllowAnyMethod()`.
- **Rate Limiting**: Four granular policies (`auth-sliding`, `api-bucket`, `concurrency`, `public-fixed`) returning standard `429 Too Many Requests` `ProblemDetails` with `Retry-After` headers.
- **Security Audit Trail**: Every registration, login, token refresh, token revocation, reuse anomaly, and `403 Forbidden` access attempt is recorded in `SecurityAuditLogs` using an isolated `DbContext` scope.
