# CLAUDE.md - Barkfest

This file is read by Claude Code at the start of every session. Follow every rule
defined here without exception. These conventions were deliberately chosen - do not
substitute alternatives, even if they seem equivalent.

---

## Solution Overview

**Barkfest** is a .NET 10 Clean Architecture pet management application.
Owners register themselves and their pets. All relational data lives in SQL Server
via EF Core. All images (binary files) are stored in Azure Blob Storage - SQL Server
holds only metadata (blob name + content type).

---

## Target Framework

- `.NET 10` for all projects - no exceptions

---

## Architecture

Clean Architecture with five layers, plus two Aspire orchestration projects (`AppHost`, `ServiceDefaults`):

```
Barkfest.API  →  Barkfest.Application  →  Barkfest.Domain
                         ↑                        ↑
              Barkfest.Persistence ───────────────┘
              Barkfest.Infrastructure ─────────────┘
```

- `Domain` has zero external dependencies
- `Application` references only `Domain`
- `Persistence` and `Infrastructure` reference `Domain` and `Application`
- `API` references `Application`, `Persistence`, `Infrastructure`, and `ServiceDefaults`
- `AppHost` references `API` only (as an Aspire IProjectResource)
- Dependency direction always points inward - never outward

---

## Project Structure

```
Barkfest.slnx
└── src/
    ├── Barkfest.AppHost
    ├── Barkfest.ServiceDefaults
    ├── Barkfest.Domain
    ├── Barkfest.Application
    ├── Barkfest.Persistence
    ├── Barkfest.Infrastructure
    ├── Barkfest.API
    └── tests/
        ├── Barkfest.Tests.Common
        ├── Barkfest.Domain.Tests
        ├── Barkfest.Application.Tests
        ├── Barkfest.Persistence.Tests
        ├── Barkfest.Infrastructure.Tests
        ├── Barkfest.API.Tests
        └── Barkfest.Integration.Tests
```

---

## C# Type Conventions

This is one of the most important rules in this file. The choice between `class`,
`record`, and `sealed record` is deliberate and must be followed consistently.

| What | Type | Reason |
|---|---|---|
| Domain Entities (`Owner`, `Pet`, `PetImage`) | `class` | Mutable state, identity-based equality |
| Value Objects (`ProfileImage`) | `sealed record` | Immutable, structural equality, no boilerplate |
| DTOs (`OwnerDto`, `PetDto`, `PetImageDto`, `ProfileImageDto`) | `record` | Immutable data carriers |
| MediatR Commands (`CreatePetCommand` etc.) | `record` | Immutable, concise syntax |
| MediatR Queries (`GetOwnerByIdQuery` etc.) | `record` | Immutable, concise syntax |
| Handlers, Validators, Repositories, Services | `class` | Behaviour, dependencies, mutable state |
| EF Core Configurations, DbContext | `class` | Infrastructure concerns |

### Examples

```csharp
// Value Object - sealed record with private constructor and static factory
public sealed record ProfileImage
{
    public string BlobName { get; }
    public string ContentType { get; }
    // No manual Equals/GetHashCode - record provides it
    private ProfileImage(string blobName, string contentType) { ... }
    public static ProfileImage Create(string blobName, string contentType) { ... }
}

// DTO - record
public record OwnerDto(
    Guid Id,
    string Username,
    string? DisplayName,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    bool IsVisible,
    ProfileImageDto? ProfileImage,
    DateTime CreatedAt);

// Command - record (handlers return Result<T, Error> - see Error Handling)
public record CreatePetCommand(
    string Name,
    string? Description,
    DateOnly? DateOfBirth,
    int PetTypeValue,
    int BreedValue) : IRequest<Result<Guid, Error>>;

// Query - record (fallible query returns Result; id param named after the entity)
public record GetOwnerByIdQuery(Guid OwnerId) : IRequest<Result<OwnerDto, Error>>;

// Entity - class with static Create() factory
public class Owner
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    // ...

    // All domain entities expose a static Create() factory that constructs a
    // fully valid instance in one call. Field setters are internal to Domain.
    public static Owner Create(string username, string firstName, ...) { ... }
}
```

### Entity factory method rule

All domain entities expose a `static Create(...)` factory method. Handlers that
create new entity instances must use `Create()`. `Create()` delegates to the same
validation the setters use, so all validation has a single source of truth.

### Entity mutation rule

**Field setters are `internal`.** Code outside `Domain` changes an entity only through
public methods that represent a single action or a whole update:

| Entity | Public mutation methods |
|---|---|
| `Owner` | `Update`, `SetPasswordHash`, `SetIsActive`, `SetIsVisible`, `SetProfileImage`, `RemoveProfileImage`, `SetVerificationToken`, `MarkEmailVerified` |
| `Pet` | `Update`, `AddImage`, `RemoveImage`, `RemoveImages`, `SetFeaturedImage`, `IncrementLikes`, `DecrementLikes` |
| `Administrator` | `SetPasswordHash` |
| `PetImage` | none - images are featured through `Pet` |

- `Update` methods validate every value before assigning any, so a rejected update leaves
  the entity unchanged.
- Values that are only valid together are set together (`Pet.SetTypeAndBreed`).
- A new editable field goes into `Update` (and `Create`), not into a new public setter.
- Only `Barkfest.Domain.Tests` and `Barkfest.Tests.Common` have `InternalsVisibleTo`
  access. Do not grant it to other projects.

Every entity's only constructor is a **private** parameterless one, so `Create()` is the
only way to construct a new entity from outside the class - tests included. EF Core still
uses the private constructor to materialise entities from database rows. Never widen it
to `public` or `internal`.

---

## Primary Keys

- All primary keys are `Guid`
- Initialised application-side using `Guid.CreateVersion7()` (sequential, no index fragmentation)
- SQL Server column default set to `newsequentialid()` as a safety net
- Never use `int` auto-increment keys

---

## Database Column Naming

All primary key `Id` properties **must** map to `{EntityName}Id` in the database
using `HasColumnName()` in EF Core configuration.

| Entity | C# Property | DB Column |
|---|---|---|
| `Owner` | `Id` | `OwnerId` |
| `Pet` | `Id` | `PetId` |
| `PetImage` | `Id` | `PetImageId` |

**Why:** Raw SQL queries and Dapper queries become self-describing in joins.

```sql
-- Good - immediately clear which Id belongs to which table
SELECT o.OwnerId, p.PetId, pi.PetImageId
FROM Owners o
INNER JOIN Pets p       ON o.OwnerId = p.OwnerId
LEFT JOIN  PetImages pi ON p.PetId   = pi.PetId

-- Bad - ambiguous without aliases
SELECT o.Id, p.Id, pi.Id
FROM Owners o
INNER JOIN Pets p       ON o.Id = p.OwnerId
LEFT JOIN  PetImages pi ON p.Id = pi.PetId
```

---

## Dependency Injection

Each `src` project has its own `DependencyInjection.cs` with a self-registering
extension method. The API wires everything together in `Program.cs` via two calls:

```csharp
builder.AddServiceDefaults();   // Aspire - telemetry, health checks
builder.AddBarkfestServices();  // all API-layer services - see Startup/ServiceRegistration.cs

await app.InitialiseDatabaseAsync();  // migration + admin seed - see Startup/DatabaseInitializer.cs
app.ConfigurePipeline();              // middleware + endpoints - see Startup/PipelineConfiguration.cs
```

`AddPersistence` takes `IServiceCollection` + `IConfiguration` (standard EF Core registration).
`AddInfrastructure` takes `IHostApplicationBuilder` (Aspire-aware `AddAzureBlobServiceClient`).
See DECISIONS.md - `AddSqlServerDbContext` was tried but dropped due to `WebApplicationFactory`
configuration injection limitations in .NET 10's minimal hosting model.

Never register services from one layer inside another layer's `DependencyInjection.cs`.

### Configuration (Options pattern)

Bind configuration sections to typed settings classes (`JwtSettings`, `AdminSeedSettings`,
`CorsSettings`), each with a `SectionName` constant, and consume them via `IOptions<T>`. Never read
`IConfiguration` / `builder.Configuration["Section:Key"]` directly in services, startup code, or the
seed. Framework option types (e.g. `JwtBearerOptions`, `CorsOptions`) are configured with
`AddOptions<T>().Configure<IOptions<TSettings>>(...)` so they read the bound settings lazily.
Settings that must exist are validated with `.Validate(...).ValidateOnStart()`. The remaining direct
`IConfiguration` reads are infrastructure plumbing: `ServiceDefaults` (OTEL / App Insights) and the
connection-string / `AddPersistence` wiring.

### API Startup Folder

`Barkfest.API/Startup/` contains three static classes that keep `Program.cs` minimal:

| File | Extension method | Responsibility |
|---|---|---|
| `ServiceRegistration.cs` | `AddBarkfestServices(this WebApplicationBuilder)` | Serilog, controllers, CORS, OpenAPI, Application/Persistence/Infrastructure DI, JWT auth |
| `DatabaseInitializer.cs` | `InitialiseDatabaseAsync(this WebApplication)` | `MigrateAsync()` + `SeedAdminAsync` (skipped in Testing environment) |
| `PipelineConfiguration.cs` | `ConfigurePipeline(this WebApplication)` | Middleware order, route mapping |

`AddBarkfestServices` extends `WebApplicationBuilder` (not `IServiceCollection`) because it
needs access to both `.Services` and `.Configuration`, and satisfies `IHostApplicationBuilder`
for Aspire's `AddInfrastructure()`. See DECISIONS.md for the full reasoning.

---

## Object Mapping

**No AutoMapper.** All mapping is done via manual static extension methods
co-located with the feature they serve.

```csharp
// Barkfest.Application/Features/Owners/OwnerMappings.cs
public static class OwnerMappings
{
    public static OwnerDto ToDto(this Owner owner) =>
        new(owner.Id, owner.FirstName, ...);

    public static IEnumerable<OwnerDto> ToDtoList(this IEnumerable<Owner> owners) =>
        owners.Select(o => o.ToDto());
}
```

---

## MediatR

- Commands and queries implement `IRequest<TResponse>`
- Handlers implement `IRequestHandler<TRequest, TResponse>`
- Pipeline behaviours run in registration order (see `AddApplication`): `LoggingBehavior` first
  (outermost, so requests that fail validation are still logged), then `ValidationBehavior`
- **Every handler returns `Result<T, Error>`** (CSharpFunctionalExtensions) - see Error Handling.
  A command that creates a resource returns `IRequest<Result<Guid, Error>>`; a command with no
  payload returns `IRequest<Result<Unit, Error>>` (MediatR's `Unit`); a query returns
  `IRequest<Result<TDto, Error>>`.
- **Queries that cannot fail still return `Result`** - `CheckUsernameQuery`, `CheckDisplayNameQuery` and the
  Browse queries return `Result<T, Error>` and simply always succeed (invalid input yields an empty
  or default result). A uniform response type is what lets `ValidationBehavior` drop its legacy branch.
- **The handler class is always defined in the same file as its command or query - never in a separate `*CommandHandler.cs` or `*QueryHandler.cs` file.** The record and its handler live together in `CreatePetCommand.cs`, `LoginCommand.cs`, etc.

---

## Validation

**No manual validation in handlers.** All validation uses FluentValidation
`AbstractValidator<T>` and is executed automatically by `ValidationBehavior`.

`ValidationBehavior` requires every request to return `Result<T, Error>`: a validation failure
short-circuits into a failed `Result` carrying a `ValidationError` (built via the cached-reflection
`ResultFailureFactory`), so validation flows through the railway. A non-`Result` response type throws
`InvalidOperationException` - there is no `ValidationException` path.

```csharp
public class CreatePetCommandValidator : AbstractValidator<CreatePetCommand>
{
    public CreatePetCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name is required.")
            .MaximumLength(Pet.NameMaxLength);
    }
}
```

**Always reference domain constants in validators - never hardcode numbers:**

```csharp
// Correct
.MaximumLength(Owner.FirstNameMaxLength)

// Wrong
.MaximumLength(50)
```

**Note:** Email validation uses a two-layer approach:
- **Validator** - `.EmailAddress()` as a loose sanity check that catches obvious
  garbage early (e.g. `"notanemail"`, `"missing@"`) before reaching the domain.
  It has a known flaw: it accepts spaces in the local part.
- **Domain** - `Owner.SetEmail()` / `Administrator.SetEmail()` are the authoritative
  format enforcers and backstop anything the validator misses (including spaces).

---

## Domain Constants

These constants are defined on the entity and must be used everywhere -
validators, tests, EF Core configuration.

| Constant | Value | Location |
|---|---|---|
| `AccountConstraints.UsernameMaxLength` | 50 | `ValueObjects/AccountConstraints.cs` |
| `AccountConstraints.EmailMaxLength` | 75 | `ValueObjects/AccountConstraints.cs` |
| `AccountConstraints.PasswordMinLength` | 8 | `ValueObjects/AccountConstraints.cs` |
| `AccountConstraints.PasswordMaxLength` | 72 | `ValueObjects/AccountConstraints.cs` |
| `E164PhoneNumber.MaxLength` | 25 | `ValueObjects/E164PhoneNumber.cs` |
| `Owner.DisplayNameMaxLength` | 25 | `Owner.cs` |
| `Owner.FirstNameMaxLength` | 50 | `Owner.cs` |
| `Owner.LastNameMaxLength` | 100 | `Owner.cs` |
| `Administrator.NameMaxLength` | 100 | `Administrator.cs` |
| `Pet.NameMaxLength` | 75 | `Pet.cs` |
| `Pet.MaxImages` | 6 | `Pet.cs` |
| `PetImage.BlobNameMaxLength` | 500 | `PetImage.cs` |
| `PetImage.ContentTypeMaxLength` | 100 | `PetImage.cs` |
| `PetImage.MaxImageSizeBytes` | 10 MB (10 × 1024 × 1024) | `PetImage.cs` |

---

## Business Rules

### Owner
- `Username` - required, max `AccountConstraints.UsernameMaxLength` chars, trimmed, case-sensitive, unique
- `DisplayName` - optional, max `Owner.DisplayNameMaxLength` (25) chars, trimmed if provided; shown on pet cards as the public owner attribution; null when not set - no fallback. **Unique** when set: case-insensitive and space-insensitive (`"Sir Barks"` collides with `"sirbarks"`). Enforced two ways - the Register/UpdateOwner handlers return a `DomainRuleError` ("That display name is already taken.") via `IsDisplayNameAvailableAsync`, and a filtered unique index on the persisted `Owner.DisplayNameNormalized` column (spaces stripped, lowercased - see `Owner.Normalize`) is the database backstop. `DisplayNameNormalized` is maintained by `SetDisplayName` and must never be set directly.
- `FirstName` - required, max `Owner.FirstNameMaxLength` chars, trimmed
- `LastName` - required, max `Owner.LastNameMaxLength` chars, trimmed
- `Email` - required, valid email format, max `AccountConstraints.EmailMaxLength` chars, lowercased and trimmed, unique (contact only - not used for login)
- `PhoneNumber` - optional, E.164 format if provided, max `E164PhoneNumber.MaxLength` chars
- `Password` - min `AccountConstraints.PasswordMinLength` (8) chars, max `AccountConstraints.PasswordMaxLength` (72) chars; stored as `PasswordHash` (BCrypt); 72-char max is a BCrypt limit - characters beyond it are silently ignored
- `IsEmailVerified` - defaults `false`; set to `true` via `MarkEmailVerified()`; paired with `VerificationToken` (nullable string cleared on verification)
- `IsActive` - defaults `true`; set by administrators via `SetOwnerActive`
- `IsVisible` - defaults `true`; set by the owner; controls public browse visibility
- Login uses `Username` + password; `Email` is a contact field only

### Pet
- `Name` - required, max `Pet.NameMaxLength` chars, trimmed
- `Description` - optional, no max length, trimmed if provided
- `DateOfBirth` - optional `DateOnly`, cannot be in the future
- `Age` - computed from `DateOfBirth` at runtime, **never stored in the database**
- `PetType` - required SmartEnum; only `Dog` (1) and `Cat` (2) are valid values
- `Breed` - stored as `BreedValue` (int) directly on `Pet`; must match `PetType`: Dog → `DogBreed` SmartEnum, Cat → `CatBreed` SmartEnum; `DogBreed.Other` and `CatBreed.Other` are valid values within each species. **The `PetType` → breed-enum fork lives in exactly one place: the `Breed` static helper (`Barkfest.Domain/Enums/Breed.cs`) with `IsValid` / `NameFor` / `ListFor`.** `Pet.SetTypeAndBreed` validates via `Breed.IsValid`, `Pet.BreedName` resolves via `Breed.NameFor`, and breed listing uses `Breed.ListFor`. Never re-implement the `petType == Dog ? DogBreed : CatBreed` fork at a call site - always go through `Breed`.
- `Images` - maximum `Pet.MaxImages` (6) images total; any one can be designated `IsFeaturedImage = true`; only one may be featured at a time; the UI enforces a minimum of 1 image at creation - the API does not enforce this at the endpoint level
- `Likes` - integer, default `0`, never negative; incremented via `POST /v1/pets/{id}/likes`, decremented via `DELETE /v1/pets/{id}/likes`; both endpoints are public (`[AllowAnonymous]`); decrement silently floors at zero - no exception; the API is intentionally dumb (no uniqueness enforcement); the UI owns liked state via localStorage. **Implementation exception:** the like counters use atomic relative SQL updates (`IPetRepository.IncrementLikesAsync` / `DecrementLikesAsync` via EF Core `ExecuteUpdateAsync`) and intentionally bypass the change tracker and `IUnitOfWork`. This is the one deliberate exception to the "every handler saves via `IUnitOfWork`" convention - a read-modify-write loses updates under concurrent likes. The returned count is advisory (the stored value is always correct)

### Images (applies to all image uploads across the entire application)
- Allowed content types: `image/jpeg`, `image/jpg`, `image/png`
- Allowed extensions: `.jpeg`, `.jpg`, `.png`
- Maximum file size: `PetImage.MaxImageSizeBytes` (10 MB) per file - enforced in `AddPetImagesCommandValidator` and on the frontend via react-dropzone `maxSize`
- Maximum request body: 65 MB - enforced by `[RequestSizeLimit]` and `[RequestFormLimits]` on the `AddImages` action in `PetController`
- Validated by `SupportedImageType` static class in `Barkfest.Domain`
- Enforced at two layers: Domain (entity methods) and Application (FluentValidation)
- Binary files stored in Azure Blob Storage - SQL Server stores only `BlobName` and `ContentType`

### Administrator
- `Username` - required, max `AccountConstraints.UsernameMaxLength` chars, trimmed, case-sensitive, unique
- `Name` - required, max `Administrator.NameMaxLength` chars, trimmed
- `Email` - required, valid email format, max `AccountConstraints.EmailMaxLength` chars, lowercased and trimmed, unique
- `PhoneNumber` - required, E.164 format, max `E164PhoneNumber.MaxLength` chars
- `PasswordHash` - required, set via `SetPasswordHash(string hash)`
- Login uses `Username` + password
- Any administrator can create new administrators (username + name + email + phoneNumber + password)
- Any administrator can update another administrator's password
- Any administrator can delete another administrator but **never themselves** (self-delete returns `ForbiddenError` → 403)
- Administrator accounts are fully separate from Owner accounts - different tables, different JWT claims, different identity

### Authorization
- `GET /v1/owners` - lists all owners; admin JWT required (returns `ForbiddenError` → 403 for non-admins)
- `GET /v1/admin/admins` - lists all administrators; admin JWT required (returns `ForbiddenError` → 403 for non-admins)
- `GET /v1/pets/{id}` - public (`[AllowAnonymous]`); used by the public Pet Details page
- `POST /v1/pets/{id}/likes` and `DELETE /v1/pets/{id}/likes` - public (`[AllowAnonymous]`)
- `GET /v1/browse/*` - public (`[AllowAnonymous]`)
- All other pet and owner endpoints require a valid owner JWT; ownership enforced in handlers

### Profile Images
- `Owner` has an optional profile image represented as a `ProfileImage` value object (`sealed record`) with `BlobName` and `ContentType`
- Mapped to two nullable columns on `Owners` via EF Core `OwnsOne()`:
  `ProfileImageBlobName` nvarchar(500), `ProfileImageContentType` nvarchar(100)
- `Pet` has no separate profile image - any of its gallery images can be designated as featured via `IsFeaturedImage = true` on `PetImage`

---

## EF Core

- Use `IEntityTypeConfiguration<T>` for all entity configuration - no data annotations
- SmartEnums stored as `int` using `.HasConversion(pt => pt.Value, value => PetType.FromValue(value))`
- `Pet.BreedValue` is a plain `int` column - no separate Breeds table, no TPH
- `Owner.ProfileImage` value object mapped using `OwnsOne()` - no separate table
- `Pet.Age` must be ignored: `builder.Ignore(p => p.Age)`
- `Pet.FeaturedImage` must be ignored: `builder.Ignore(p => p.FeaturedImage)`
- All cascade deletes: `Owner` → `Pets`, `Pet` → `PetImages`
- Migration applied at startup via `MigrateAsync()` - never run `dotnet ef database update`

### Migration naming

Format: `{Verb}{Subject}` in PascalCase. For compound changes use `And`.

| Verb | When to use |
|---|---|
| `Add` | New column, index, or constraint on an existing table |
| `Remove` | Drop a column, index, or constraint |
| `Create` | New table |
| `Drop` | Remove a table entirely |
| `Rename` | Rename a column or table |
| `Alter` | Change type, nullability, or length of an existing column |

```
✅ AddOwnerPasswordHash
✅ AddUniqueIndexOnOwnerEmail
✅ CreatePetImagesTable
✅ RemovePetProfileImageColumns
✅ AddPetImageIsFeaturedImage
✅ RemovePetProfileImageColumnsAndAddIsFeaturedImage

❌ UpdatePet          - says nothing about what changed
❌ FixSchema          - vague
❌ Misc / Changes     - never acceptable
```

---

## Connection Strings and Local Dev

- Connection strings are **never** committed to source control
- For local development, connection strings are injected automatically by .NET Aspire
  when running via `dotnet run --project src/Barkfest.AppHost`
- `appsettings.json` has **no** `ConnectionStrings` section - Aspire injects the connection
  strings at runtime and there are no placeholder empty values to override
- In production or CI, populate these via environment variables or a secrets manager
- User Secrets are **not used** - Aspire replaces them entirely

---

## .NET Aspire

- Run the solution locally via: `dotnet run --project src/Barkfest.AppHost`
- Aspire spins up SQL Server and Azurite containers automatically on first run
- Containers are persistent (`ContainerLifetime.Persistent`) with named volumes
  (`barkfest-sql-data`, `barkfest-blobs-data`) - data survives restarts
- Do not modify container or volume names - they are project-scoped to prevent
  collisions with other Aspire solutions on the same machine
- Docker container names will have a short hash suffix appended by Aspire (e.g. `barkfest-sql-090bc107`) - this is expected and stable per machine; volume names are not hashed
- `Barkfest.Domain.Tests`, `Barkfest.Application.Tests` - no Aspire dependency, no containers
- `Barkfest.Persistence.Tests`, `Barkfest.Infrastructure.Tests`, `Barkfest.API.Tests` - no Aspire dependency, manage their own containers via Testcontainers
- `Barkfest.Integration.Tests` - uses `WebApplicationFactory<Program>` with Testcontainers; fully self-contained, no running AppHost required

---

## API Documentation

**No Swagger/Swashbuckle.** Use Scalar.

**Why:** .NET 10 generates the OpenAPI spec itself via `AddOpenApi()`, so Swashbuckle is no
longer needed for the spec. That leaves only the UI layer, and Scalar's UI is significantly
better than Swagger UI (see DECISIONS.md - "Scalar instead of Swagger/Swashbuckle"). Scalar
only renders the spec, so it is a drop-in replacement for the UI with no custom Swashbuckle
filters or schema generators to carry over.

```csharp
builder.Services.AddOpenApi();          // built-in .NET 10 OpenAPI spec generation
app.MapOpenApi();                       // serves /openapi/v1.json
app.MapScalarApiReference();            // serves /scalar/v1
```

---

## Logging

Use Serilog. Configured in `Startup/ServiceRegistration.cs` via `builder.Host.UseSerilog()`.

---

## Error Handling

**Expected failures flow as `Result<T, Error>` (the railway), not exceptions.** Fallible handlers
return `Result<T, Error>`; controllers translate the result to HTTP at the edge. Exceptions are
reserved for the genuinely exceptional (infrastructure failures, escaped invariant violations → 500).

### The `Error` DU (`Barkfest.Domain/Errors/Error.cs`)

A closed hierarchy - `abstract record Error` with sealed cases. It is just types (zero dependencies),
so `Domain` stays dependency-free. The cases mirror the old middleware mapping 1:1:

| `Error` case | HTTP | Meaning |
|---|---|---|
| `NotFoundError(Entity, Key, Field?)` | 404 | Aggregate not found (`Field` for non-PK lookups, e.g. "username") |
| `ValidationError(Failures)` | 400 | FluentValidation failures (property → messages) |
| `ForbiddenError(Message?)` | 403 | Authorization / business-rule denial |
| `DomainRuleError(Message)` | 400 | A domain invariant violation, lifted from `DomainException` |

### How it fits together

- **Handlers** return failures by implicit conversion: `return new NotFoundError(nameof(Pet), id);`
  and successes as the value: `return pet.ToDto();` (or `Unit.Value` for no-payload commands).
- **The domain still throws `DomainException`** (Depth A - entities are unchanged). The single
  sanctioned bridge is `DomainResult.Try(...)` in `Barkfest.Application/Common/DomainResult.cs`, which
  catches `DomainException` → `DomainRuleError` and lets anything else propagate. **This is the only
  try/catch that *translates* an exception into a `Result`** (besides the middleware). Wrap entity
  construction/mutation in it.
- **Compensation try/catch is a narrow, sanctioned exception.** A handler that performs a
  non-transactional side effect *before* the DB commit (e.g. uploading a blob to Azure Storage) may
  wrap the `SaveChangesAsync` in a try/catch *solely* to undo that side effect on failure - then it
  **must rethrow** (it does not convert the exception into a `Result`; the 500 still flows to the
  middleware). The image-upload handlers (`AddPetImagesCommandHandler`,
  `UploadOwnerProfileImageCommandHandler`) delete the orphaned blob and rethrow. This is the only
  permitted hand-written try/catch in a handler; it compensates, never translates.
- **Controllers** translate via `ResultExtensions` (`Barkfest.API/Extensions/`):
  `result.ToActionResult()` (200), `result.ToActionResult(onSuccess)` (e.g. 201 Created),
  `result.ToNoContentResult()` (204). Failures map by `Error` case to the same `ProblemDetails`
  responses as before. The mapping has a `_ => throw` arm guarded by an exhaustiveness test.
- **`ExceptionHandlingMiddleware`** is now a **backstop only**: `DomainException` (escape past the
  bridge) and unhandled → 500.

Never add try/catch blocks in handlers or controllers to handle *expected* failures - return a
`Result` failure, and let `DomainResult.Try` / the middleware own the exception edges. The sole
exception is the compensation pattern above: undoing a pre-commit side effect on failure, then
rethrowing.

---

## Testing

### Libraries
- **Test framework:** xUnit
- **Assertions:** Shouldly - never FluentAssertions
- **Mocking:** NSubstitute - never Moq
- **Containers (Persistence.Tests, Infrastructure.Tests, API.Tests):** Testcontainers.MsSql, Testcontainers.Azurite
- **Integration.Tests:** Testcontainers (SQL Server + Azurite) via `WebApplicationFactory<Program>` - fully self-contained

### Rules
- `Domain.Tests`, `Application.Tests` - unit tests, no I/O, no containers, no external dependencies
- `Persistence.Tests`, `Infrastructure.Tests`, `API.Tests` - Testcontainers only, no real external services
- `Barkfest.Integration.Tests` - references `Barkfest.API`; uses `WebApplicationFactory<Program>`
  with Testcontainers (SQL Server + Azurite); fully self-contained, no running AppHost required
- All image limit tests reference `Pet.MaxImages` - never hardcode `5`
- All length tests reference domain constants - never hardcode numbers
- Test names follow `[Method]_When_[Condition]_Returns_[Result]` (happy path) and
  `[Method]_When_[Condition]_Throws_[ExceptionType]` (exception path):
  - ✅ `SetFirstName_When_ExceedsMaxLength_Throws_DomainException`
  - ❌ `Should_Throw_When_FirstName_Exceeds_50_Characters`
  - ✅ `IsContentTypeSupported_When_TypeIsNotSupported_Returns_False`
  - ❌ `Should_Fail_When_ContentType_Is_Webp`
- Validator failure tests use `Fails_For[Property]` - e.g. `Fails_ForFirstName_When_Empty`
- HTTP status codes are written as words, never numbers:
  - `200` → `Ok`, `201` → `Created`, `204` → `NoContent`
  - `400` → `BadRequest`, `404` → `NotFound`, `500` → `InternalServerError`
- `When_` is always required - never skip the condition clause
- Scenario lifecycle tests (e.g. `OwnerCrudLifecycle_*`, `FullLifecycle_*`) are exempt from
  the naming pattern - they describe an end-to-end flow, not a single method

### Test Data Builders

`Barkfest.Domain.Tests` and `Barkfest.Application.Tests` use the shared builders from
`Barkfest.Tests.Common/Builders/`. These are referenced via `GlobalUsings.cs` so the
builder classes are available without an explicit `using` in every test file.

| Builder | Default state |
|---|---|
| `OwnerBuilder` | `FirstName="Test"`, `LastName="Owner"`, unique email |
| `PetBuilder` | `OwnerId=NewGuid`, `Name="Buddy"`, `PetType=Dog`, `BreedValue=DogBreed.Beagle.Value` |
| `PetImageBuilder` | `BlobName="pets/test/gallery/photo.jpg"`, `ContentType="image/jpeg"`, `DisplayOrder=0` |
| `AdministratorBuilder` | `Name="Test Administrator"`, unique username and email, valid phone number |

**Rules:**
- Never write private `BuildXxx()` helper methods in test classes - use the shared builders
- Override only the properties relevant to the test scenario:
  ```csharp
  // Good - only the property under test is non-default
  var owner = new OwnerBuilder().WithEmail("bad-email").Build();

  // Good - build a collection with specific names
  var pets = new[]
  {
      new PetBuilder().WithOwner(owner).WithName("Max").Build(),
      new PetBuilder().WithOwner(owner).WithName("Daisy").Build()
  };
  ```
- Setter tests start from a built entity, so they must assign a value that **differs** from
  the builder default - otherwise the test passes even if the setter does nothing
- `Persistence.Tests` does not reference `Tests.Common`; it calls the `Create()` factories

### Validator Tests - NSubstitute Limitations
- Never mock `IValidator<T>` with NSubstitute - FluentValidation is strong-named and
  Castle DynamicProxy cannot proxy it for nested or private types. Use concrete
  `AbstractValidator<T>` subclasses instead.
- Never mock `RequestHandlerDelegate<TResponse>` - it is a delegate type and NSubstitute
  cannot mock delegates. Use a real lambda with a closure-based call counter instead.

### EF Core Configuration Tests
- Use the shared `ModelHelper` static class which builds the EF Core model once using
  the SQL Server provider and caches it. Never use the in-memory provider for
  configuration tests - it does not reflect real column names or SQL Server constraints.

### Test Class Member Naming

Private fields in test classes must be named after their concrete type - never `_sut` or
any other generic placeholder.

```csharp
// Correct - name reflects the concrete type
private readonly CreatePetCommandHandler _createPetCommandHandler;
private readonly CreatePetCommandValidator _createPetCommandValidator;
private readonly IPetRepository _petRepository = Substitute.For<IPetRepository>();

// Wrong - generic placeholder conveys nothing
private readonly CreatePetCommandHandler _sut;
```

The field name must match the class name in camelCase with a leading underscore,
regardless of whether the class is the primary subject under test or a dependency.

### NSubstitute Style
```csharp
var repo = Substitute.For<IOwnerRepository>();
repo.GetByIdAsync(id).Returns(owner);
await repo.Received(1).GetByIdAsync(id);
```

### Shouldly Style
```csharp
result.ShouldNotBeNull();
result.Name.ShouldBe("Buddy");

// Result-returning handlers - assert on the railway, not a thrown exception:
result.IsSuccess.ShouldBeTrue();
result.Value.Name.ShouldBe("Buddy");
result.IsFailure.ShouldBeTrue();
result.Error.ShouldBeOfType<NotFoundError>();

// Domain entities still throw - assert the exception directly:
await act.ShouldThrowAsync<DomainException>();
```

Handler error-path tests follow `..._Returns_[ErrorCase]` (e.g. `Handle_When_PetNotFound_Returns_NotFoundError`),
not `..._Throws_...`. The `..._Throws_[ExceptionType]` form remains only for domain-entity tests, which
still throw `DomainException`.

---

## What NOT To Use

| Banned | Use Instead |
|---|---|
| AutoMapper | Manual static extension methods in `*Mappings.cs` |
| Moq | NSubstitute |
| FluentAssertions | Shouldly |
| Swagger / Swashbuckle | Scalar |
| `int` primary keys | `Guid` with `Guid.CreateVersion7()` |
| Hardcoded max lengths in tests | Domain constants (`Owner.FirstNameMaxLength` etc.) |
| Hardcoded image limits in tests | `Pet.MaxImages` |
| Data annotations for EF config | `IEntityTypeConfiguration<T>` |
| Throwing for expected failures in handlers | Return `Result<T, Error>` (the railway) |
| Try/catch in handlers or controllers (to handle expected failures) | `DomainResult.Try` (the one bridge) + `ExceptionHandlingMiddleware` backstop; compensation-then-rethrow is the one exception |
| `dotnet ef database update` | `MigrateAsync()` at startup |
| User Secrets | Aspire connection string injection |

---

## Frontend (barkfest-ui) Conventions

The React UI lives in `barkfest-ui` and follows a feature/component/hook/lib layout. Shared
concerns are centralized in small modules - reuse these rather than re-duplicating the logic
inline (a dedicated cleanup pass consolidated the originals):

| Concern | Module | Use |
|---|---|---|
| React Query keys | `src/lib/queryKeys.ts` | `queryKeys.*` factory is the single source of cache keys. Never inline `['browse', ...]` / `['owner', ...]` arrays. Reads use the builder functions; invalidation relies on prefix matching. |
| Browse cache refresh | `src/lib/browseCache.ts` | `invalidateBrowse(queryClient)` after any mutation that changes the public gallery (create/edit/delete/like/visibility/profile). |
| Pet-type & breed options | `src/hooks/usePetOptions.ts` | `usePetTypeOptions()` / `useBreedOptions(petTypeValue)` - the only place the browse pet-types/breeds queries live. Breeds come pre-sorted. |
| Breed ordering | `src/lib/breeds.ts` | `sortBreeds()` - alphabetical, `Mixed`/`Other` pinned last. |
| Form field limits | `src/config/constraints.ts` | `LIMITS.*` mirrors the domain constraints. Never hardcode `maxLength`/`minLength` numbers in inputs. |
| Image upload config | `src/lib/imageUpload.ts` | `IMAGE_ACCEPT`, `MAX_IMAGE_SIZE_BYTES`, `MAX_PET_IMAGES`. |
| Object-URL lifecycle | `src/hooks/useObjectUrls.ts` | `create(file)` / `revoke(url)` with auto-cleanup on unmount - for image previews. |
| Input styling | `src/lib/formStyles.ts` | `inputBaseCls` - compose with per-field height/background/padding. |
| Email validation | `src/lib/email.ts` | `isValidEmail()` (validator-backed) for client-side UX checks. |
| Shared dialogs | `src/components/PasswordStrengthMeter.tsx`, `ForgotPasswordModal.tsx` | Reused across the auth pages and profile dialogs. |

- **No inline `<style>` blocks** - animations, keyframes, and media queries live in `src/index.css`.
- **Tests:** vitest + Testing Library with `describe`/`it`; co-locate `*.test.ts(x)` beside the
  source. Run via `pnpm --dir barkfest-ui test`. Pin the clock (`vi.setSystemTime`) for date logic.

---

## Git Workflow

### Phase 1 - Starting work

1. At the start of every session run:
   ```bash
   git branch --show-current
   git status
   ```
   Confirm you are on the correct branch with no unexpected uncommitted changes.

2. Before creating a new branch, ensure `main` is up to date:
   ```bash
   git checkout main
   git pull
   ```

3. Ask the user for the branch prefix and name before creating the branch.
   The prefix must be one of:

   | Prefix | When to use |
   |---|---|
   | `feature/<name>` | New user-facing feature |
   | `enhancement/<name>` | Improvement to an existing feature - any change the user can see or feel (UI tweaks, UX improvements, adding a field) |
   | `bug/<name>` | Bug fix |
   | `chore/<name>` | No user-visible change - dependency updates, config, renaming, docs-only changes |
   | `test/<name>` | Adding or fixing tests only |

   Do not proceed until a valid prefix is confirmed. The branch name must be
   lowercase with words separated by hyphens - e.g. `chore/change-pet-name-font`.

   Then create the branch:
   ```bash
   git checkout -b <prefix>/<name>
   ```

---

### Phase 2 - The commit cycle

Repeat this cycle as milestones complete throughout the session.

4. Stage files at any point during development - staging is just saving work in
   progress and does not require checks to pass first.

5. Before committing, run the relevant checks and confirm all pass. Never commit
   if any check is failing.

   | Check | Run when |
   |---|---|
   | `dotnet test` | Any backend changes |
   | `pnpm --dir barkfest-ui test` | Any frontend changes |
   | `pnpm --dir barkfest-ui build` | Always - run this last |

   `pnpm --dir barkfest-ui build` runs `tsc -b && vite build`, the same command the
   deployment pipeline uses. It catches TypeScript errors across the entire UI project,
   including files not directly touched in the current session.

6. Run `git status` to check for unstaged changes. If any exist, ask the user
   what to do:
   - **Stage them** - add the files and include them in the commit
   - **Leave them** - proceed with only the currently staged files

   Then propose a commit message and wait for user approval before committing.

   Commit message style: short imperative sentence, plain English. Include the why
   when it is not obvious from the what. Examples:
   ```
   ✅ Fix email validation to reject spaces in local part
   ✅ Add BreedValue to Pets - replaces phantom Breed entity
   ✅ Remove consolidate-migrations docs
   ❌ Updated stuff
   ❌ WIP
   ❌ Fix bug
   ```

   Once approved:
   ```bash
   git commit -m "Your message"
   ```

---

### Phase 3 - Shipping

7. Push in either of these situations - always ask for approval first:
   - The branch is complete and ready for a PR
   - The session is wrapping up and you want to back up work in progress

   ```bash
   git push -u origin <branch-name>
   ```

8. Before opening the PR, review `ROADMAP.md` and `SPEC.md` and update them to
   reflect the work done on this branch. Stage and commit any changes on the
   branch before pushing - these updates must land in the same PR, not a
   separate one.

   | File | Update when... |
   |---|---|
   | `ROADMAP.md` | A backlog item is started, completed, or reprioritised |
   | `SPEC.md` | User-visible behaviour changes - new endpoints, new business rules |
   | `README.md` | Setup steps, environment config, or user-facing behaviour changes |
   | `CLAUDE.md` | Session conventions change - new rules, new patterns, corrected guidance |

9. Open a PR on GitHub.
   - **Title:** short imperative sentence, same style as commit messages - e.g. `Add pet likes feature`
   - **Description:** bullet points summarising what changed; include why only when it is not obvious from the title
   - **Merge strategy:** squash and merge into `main`

10. After the PR merges, ask for approval then clean up locally:
   ```bash
   git checkout main
   git pull
   git branch -d <branch-name>
   ```

---

### Rules

- **Never switch branches with unstaged changes.** Before any `git checkout`, run
  `git status`. If unstaged changes exist, stop - do not proceed until they are
  staged or discarded.
- **Never switch branches with staged-but-uncommitted changes.** Ask the user what
  to do:
  - **WIP commit** - commit with a temporary message e.g. `WIP: <description>`
  - **Stash** - `git stash` to save and restore later
  - **Discard** - reset and discard all staged changes
- **Never push directly to `main`** - always via a PR.
- **Never use `git add .` or `git add -A`** - always stage specific files by name:
  ```bash
  git add src/Foo.cs src/Bar.cs
  ```
- **Never commit if checks are failing.**

---

## Key Files

| File | Purpose |
|---|---|
| `CLAUDE.md` | Session rules and conventions - this file |
| `README.md` | Repo landing page - updated when user-facing behaviour changes |
| `ROADMAP.md` | Feature backlog - updated as items are started, completed, or reprioritised |
| `SPEC.md` | Functional specification - updated as features ship |
| `docs/test-plans/MVP-TEST-PLAN.md` | Manual UI test plan |
| `PROGRESS.md` | Initial build history - do not update |
| `PLAN.md` | Initial build plan, phases 1–12 - do not update |
| `DECISIONS.md` | Initial build decisions - do not update |
