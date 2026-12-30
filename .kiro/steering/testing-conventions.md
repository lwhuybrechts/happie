---
inclusion: fileMatch
fileMatchPattern: "**/*Tests*/**,**/*Test*/**"
---

# Happie — Testing Conventions

## General

- Unit tests: xUnit
- Property-based tests: FsCheck, minimum 100 iterations per property
- Each property test must be tagged: `// Feature: happie, Property {N}: {property_text}`
- Both client-side and server-side validation must be enforced for all field length rules

## Running tests

All test projects use xUnit v3 (`xunit.v3`, property tests through `FsCheck.Xunit.v3`) on Microsoft Testing Platform (MTP). `global.json` turns on the MTP mode of `dotnet test`, so every test project must support MTP; a VSTest-only project makes `dotnet test` fail. The projects have no `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio` or `coverlet.collector`: Visual Studio runs xUnit v3 projects through MTP, and the Kiro IDE has no .NET test explorer.

- Run a project with `dotnet test --project Happie.Web.Tests` (not `dotnet test Happie.Web.Tests`).
- Filter with the xUnit options instead of `--filter`: `--filter-class`, `--filter-method`, `--filter-namespace`, `--filter-trait "Category=Screenshots"` or `--filter-query`. Several values can follow one option: `--filter-class Namespace.ClassA Namespace.ClassB`.
- VSTest options such as `--logger` and `--verbosity normal` do not apply. `--output Detailed` also lists passed tests.
- A run with a failed test exits with code 2.

## Shared test helpers

Helpers shared across multiple test classes MUST live in their own file, not be duplicated. For example, `HttpRequestFactory` in `Happie.Api.Tests/Functions/` provides `HttpRequestFactory.Create<T>(body)` for all function tests that need to build an `HttpRequest` with a JSON body.

## File naming

`{ClassUnderTest}Tests.cs`

## One class/record per file

Every class, record, and interface MUST live in its own file. This applies to production code and test helpers alike. Never define multiple types in a single `.cs` file.

## Test method naming

Use the **Act_Arrange_Assert** pattern. **Act (the method under test) comes first** so tests group alphabetically by the method being tested:

```
MethodUnderTest_Scenario_ExpectedOutcome
```

Examples:
- `HandleAsync_CorrectPassword_ReturnsActiveHousemates`
- `Run_NullBody_ReturnsBadRequest`
- `TryValidateToken_ExpiredToken_Rejects`

❌ BAD: `CorrectPassword_HandleAsync_ReturnsHousemates` — scenario first breaks alphabetical grouping
✅ GOOD: `HandleAsync_CorrectPassword_ReturnsActiveHousemates` — act first, groups with all other `HandleAsync_*` tests

## System under test naming

The instance of the class being tested MUST be named `_sut` (System Under Test). This makes it immediately clear which object is the focus of the test.

```csharp
// ❌ BAD: named after the type.
private readonly LoginHandler _handler;
private readonly LoginFunction _function;

// ✅ GOOD: always _sut.
private readonly LoginHandler _sut;
```

## Mock field initialization

Mock dependencies MUST be initialized inline at the field declaration using `new()`, not inside the constructor. This keeps the constructor focused solely on wiring up `_sut`.

```csharp
// ❌ BAD: initialized in constructor.
private readonly Mock<ILoginHandler> _loginHandlerMock;

public LoginFunctionTests()
{
    _loginHandlerMock = new Mock<ILoginHandler>();
    _sut = new LoginFunction(_loginHandlerMock.Object);
}

// ✅ GOOD: initialized inline, constructor only wires _sut.
private readonly Mock<ILoginHandler> _loginHandlerMock = new();

public LoginFunctionTests()
{
    _sut = new LoginFunction(_loginHandlerMock.Object);
}
```

## Setup and create helper methods

To keep test methods readable, extract mock setups and object construction into **private helper methods** at the bottom of the test class. This removes noise from the Arrange section and makes helpers reusable across tests.

- **Setup methods** configure mock behavior. Name them `Setup{MethodName}(...)`.
- **Create methods** construct domain objects or DTOs. Name them `Create{TypeName}(...)`. Make them `static` when they don't reference instance fields.
- Only add a value as a parameter to a create method if the test needs to assert or reference that specific value. If a property is irrelevant to the test, define it inside the create method instead.
- Place all helper methods **at the bottom of the class**, after all test methods. This applies to every private `Setup*`, `Create*` and verify helper, in every test class, including when a class has only setup methods. Never put a helper above the first test, directly under the constructor or fields.
- Keep the helpers grouped: all setup (and verify) methods first, followed by all create methods, with no separating comments and no tests in between.
- When you touch a test class that violates this, move its helpers to the bottom in the same change.
- Tests that call `It.IsAny<T>()` inside a helper argument do not work with Moq, because matchers are only recorded inside the setup expression. Give the helper a nullable parameter (`Guid? id`) and use `It.Is<Guid>(x => id == null || x == id)` inside the expression.

```csharp
// ❌ BAD: householdId is passed in but never asserted — it's noise in the test.
var loginResult = CreateLoginResult(token, housemateId, householdId);

private static LoginResult CreateLoginResult(string token, Guid housemateId, Guid householdId) =>
    new(token, new List<Housemate>
    {
        new(housemateId, householdId, "Alice", HousemateColors.Palette[0], false),
    });

// ✅ GOOD: householdId is irrelevant to the test, so it lives inside the create method.
var loginResult = CreateLoginResult(token, housemateId);

private static LoginResult CreateLoginResult(string token, Guid housemateId) =>
    new(token, new List<Housemate>
    {
        new(housemateId, Guid.NewGuid(), "Alice", HousemateColors.Palette[0], false),
    });
```

```csharp
// ✅ GOOD: Arrange is concise; all setup methods first, then create methods at the bottom.
[Fact]
public async Task HandleAsync_CorrectPassword_ReturnsActiveHousemates()
{
    // Arrange.
    var housemates = CreateHousemates(householdId, aliceId, bobId);
    SetupGetAllHouseholds(new List<Household> { new(householdId, "Test Household", passwordHash) });
    SetupGetAllHousemates(householdId, housemates);

    // Act.
    var result = await _sut.HandleAsync("correct-password");

    // Assert.
    housemates.ToExpectedObject().ShouldEqual(result!.Housemates);
}

private void SetupGetAllHouseholds(List<Household> returns)
{
    _householdRepositoryMock
        .Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
        .ReturnsAsync(returns);
}

private void SetupGetAllHousemates(Guid householdId, List<Housemate> returns)
{
    _housemateRepositoryMock
        .Setup(r => r.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
        .ReturnsAsync(returns);
}

private static List<Housemate> CreateHousemates(Guid householdId, Guid aliceId, Guid bobId) =>
    new()
    {
        new(aliceId, householdId, "Alice", HousemateColors.Palette[0], false),
        new(bobId, householdId, "Bob", HousemateColors.Palette[1], false),
    };
```

Every test body MUST contain the three section comments exactly as shown:

```csharp
// Arrange.
// Act.
// Assert.
```

## Assertions — prefer single assert with ExpectedObjects

- Prefer **one assert per test** — when a test has multiple asserts, only the first failure is reported, hiding subsequent failures.
- When asserting multiple properties of an object, use the **`ExpectedObjects`** package instead of multiple `Assert.*` calls.
- Add `ExpectedObjects` to the test project: `dotnet add package ExpectedObjects --version 2.2.0`
- **Prefer actual typed objects over anonymous objects** when comparing with `ExpectedObjects`. This improves discoverability and ensures tests break when properties are renamed.

```csharp
// ❌ BAD: multiple asserts — later failures are hidden when the first one fails.
Assert.Equal("Alice", result.Name);
Assert.Equal(housemateId, result.Id);
Assert.Equal("#FF0000", result.Color);

// ❌ ALSO BAD: anonymous object — property renames silently break the comparison.
new { Name = "Alice", Id = housemateId, Color = "#FF0000" }
    .ToExpectedObject()
    .ShouldEqual(new { Name = result.Name, Id = result.Id, Color = result.Color });

// ✅ GOOD: actual typed object — rename-safe and discoverable.
new Housemate(housemateId, householdId, "Alice", "#FF0000", false)
    .ToExpectedObject()
    .ShouldEqual(result);
```

Use plain `Assert.*` only when asserting a single scalar value (e.g., `Assert.Null`, `Assert.True`, `Assert.IsType`).

## Full example

```csharp
private readonly LoginHandler _sut;

[Fact]
public async Task HandleAsync_CorrectPassword_ReturnsActiveHousemates()
{
    // Arrange.
    var householdId = Guid.NewGuid();
    _repositoryMock.Setup(...).ReturnsAsync(...);

    // Act.
    var result = await _sut.HandleAsync("correct-password");

    // Assert.
    new LoginResult("expected-token", expectedHousemates)
        .ToExpectedObject()
        .ShouldEqual(result);
}
```

## Test isolation

- **DO NOT use `IDisposable`** for Azure Table Storage test cleanup — it doesn't guarantee execution order
- **ALWAYS use `TableHelper.TruncateTable`** in the constructor to clean tables BEFORE each test
- Truncate all tables the test will use to ensure a clean state

```csharp
public class MyRepositoryTests
{
    private readonly TableServiceClient _tableServiceClient;
    private readonly IMyRepository _repository;

    public MyRepositoryTests()
    {
        var connectionString = IntegrationStorage.ConnectionString;

        _tableServiceClient = new TableServiceClient(connectionString);

        // Truncate tables BEFORE test execution.
        TableHelper.TruncateTable(_tableServiceClient, "MyTable");
        TableHelper.TruncateTable(_tableServiceClient, "RelatedTable");

        _repository = new MyRepository(_tableServiceClient, NullLogger<MyRepository>.Instance);
    }

    [Fact]
    public async Task MyTest_ShouldWork()
    {
        // Test implementation.
    }
}
```

## Integration tests — own Azurite (MUST follow)

Integration tests that hit Azure Table Storage get their connection string from `IntegrationStorage.ConnectionString` (`Happie.Api.IntegrationTests/Infrastructure/`). Never use `UseDevelopmentStorage=true` in a test. The first use starts a private Azurite with an empty data folder on ports 10200-10202 and stops it when the test process exits. Azurite only needs to be installed (`npm install -g azurite`); do not start it yourself. The tests never touch the Azurite on the default ports (10000-10002) that the local app uses, so the local database needs no re-seeding afterwards. Setting `AZURE_STORAGE_CONNECTION_STRING` points the tests at another storage instead.

When port 10202 is already in use, the run fails at once with a message: a run that was stopped halfway may have left its Azurite running. Stop that process and run the tests again.

**When to run them (MUST follow):** Run `Happie.Api.IntegrationTests` in addition to the unit tests whenever a change touches repositories, entities, mappers, handlers, statistics, the calendar or day plan, `Program.cs` registrations, or a task that lists integration or property tests. Do this before reporting the task as done, not only when the task text explicitly says "integration tests". Mention in the final report which test projects ran and their results.

**Progress:** in a terminal, `dotnet test` shows a live counter per test project (`[✓293/x0/↓0] Happie.Web.Tests.dll (23s)`), and every failed test with its name, error and stack trace. No project setting is needed for this; do not add `VSTestLogger` or other VSTest settings, because the projects run on Microsoft Testing Platform (see "Running tests").

## Integration tests — disable parallel execution (MUST follow)

Any integration test project that shares Azure Table Storage tables across test classes MUST disable xUnit's parallel test execution. Without this, multiple test class constructors truncate the same tables simultaneously, causing cross-test contamination.

Add an `AssemblyInfo.cs` file to the integration test project with the following content (xUnit v3 marks `CollectionBehavior(DisableTestParallelization = true)` as obsolete):

```csharp
using Xunit.Sdk;
using Xunit.v3;

// Disable parallel test execution for integration tests because they share Azure Table Storage tables.
// Running tests in parallel causes cross-test contamination when multiple test class constructors
// truncate and write to the same tables simultaneously.
[assembly: Parallelization(Mode = ParallelMode.None)]
```

This file already exists in `Happie.Api.IntegrationTests/AssemblyInfo.cs`. Any new integration test project that uses shared tables MUST include the same file.

## End-to-end tests — Playwright (MUST follow)

`Happie.E2ETests` runs the real app in headless Chromium, at a phone and a desktop viewport. Use it for behavior that bUnit cannot see because bUnit has no browser: layout and scrolling, touch gestures and swiping, body scroll lock, and anything that depends on JavaScript in `wwwroot`.

**When to run them (MUST follow):** run `dotnet test --project Happie.E2ETests` before reporting a task as done whenever a change touches modals (`ModalShell` and everything built on it), swipe or touch handling, scroll behavior, `wwwroot/index.html` or `wwwroot/js/`, or the CSS layout of a page. Do not ask the user to check these by hand when an end-to-end test can check them; add a test instead. Mention the result in the final report.

**How it runs:** `HappieAppFixture` starts a private copy of the app for every run and never reuses a server it did not start, so a developer can keep the app running on the usual ports (API 7071, dev server 5195, Azurite 10000-10002) while the tests run, and the local data stays untouched:
- It builds the current `Happie.Api` and `Happie.Web` code into `bin/<configuration>/net10.0/app-under-test/` of the test project (`dotnet build --artifacts-path`), so the build never touches the `bin` folders of a running app. The build sets `WasmApplicationEnvironmentName=E2E`, so the Blazor app loads `wwwroot/appsettings.E2E.json` and calls the test API. That file is not published.
- It starts Azurite with an empty data folder on ports 10100-10102 (`HappieAppFixture.StorageConnectionString`), the API on port 7171 (`HappieAppFixture.ApiUrl`; storage settings and CORS come from environment variables and command line options, which take precedence over `local.settings.json`) and the dev server on port 5295 (`HappieAppFixture.WebUrl`). It stops them afterwards, also when the start fails.
- When one of these ports is already in use, the run fails at once: a run that was stopped halfway may have left a server running. Stop that process and run the tests again.
- It opens the app once in the browser and fails the run within 10 seconds when Blazor does not start or does not load `appsettings.E2E.json`, with the failed requests and browser errors in the message.
- It writes every start-up step with the elapsed seconds to the console (`[E2E 8.0 s] Build done ...`), which `dotnet test` shows live above the progress counter. Do not use xUnit diagnostic messages (`IMessageSink`, `diagnosticMessages`) for this: `dotnet test` in MTP mode does not show them.

It seeds the test household (password `happie`) and long lists of saved dishes and guests through the API, then puts the login state in `localStorage`, so tests start logged in as Alice. Code that reads or writes test data directly uses `HappieAppFixture.StorageConnectionString` and `HappieAppFixture.ApiUrl`, never the default ports. One-time setup on a new machine: build the project, then run `bin/Debug/net10.0/playwright.ps1 install chromium`.

**Writing tests:**
- Inherit from `E2ETestBase`. Do not add a `[Collection]` attribute: the app is an assembly fixture (`AssemblyInfo.cs`), shared by every test.
- Open pages with `NewPageAsync(device)` and take the `DeviceType` as a theory parameter.
- Open dialogs through `ModalScenarios.OpenAsync` and use its shared selectors. Add a `ModalScenario` value for a new dialog.
- Reach the day plan through `ModalScenarios.GotoDayPlanAsync`. It waits until the swipe handler is registered. A swipe made before that is ignored, which makes swipe tests pass for the wrong reason.
- Look up day plan elements inside `ModalScenarios.ActivePanelSelector`: the carousel also renders the previous and next day.
- Use `TouchGestures.SwipeAsync` for swipes. Playwright itself only offers taps.
- Wait for states (`WaitForAsync`, `WaitForFunctionAsync`) instead of fixed delays. To prove that something does not happen, record the first sign it would leave instead of waiting it out, as `WatchCarouselAsync` does by watching the carousel's style for a drag offset.
- Prove that a new test can fail: break the behavior it covers once, check that the test fails, then restore the code.
- Tests create their own throwaway data when they change or delete it, so they never depend on each other.
- A dialog that a layout component (`Sidebar`, `MobileHeader`, `MobileBottomNav`) can open needs a layout switch test: open the dialog, resize the viewport across 641px (desktop to phone size and back) and assert that the dialog stays visible and keeps its state. The matching bUnit test (state in a service or host, no dialog inside the layout components) is described in `bunit-testing.md`.

**Parallel execution:** the project runs up to 4 tests at the same time, also within a class. Booting the Blazor app takes about 2 seconds of every test, so more parallel tests barely help. Every test has its own browser context, so tests must not depend on shared page state, and they must cope with slower responses under load: wait for loading to finish (as `ModalScenarios.OpenAsync` does for the add guest dialog) before measuring. A test that depends on timing, such as `GuestSelectionModalOpenTests`, uses `DisableParallelization = true` so it runs alone after the others.

**Devices:** every test that does not depend on touch runs on both `DeviceType.Phone` (390×844, touch, mobile header and bottom nav) and `DeviceType.Desktop` (1280×800, mouse, sidebar). The app switches layout at 641 pixels, so a dialog can break in one layout only. Swipe tests run on the phone only, because swiping is touch-only.

**Pipeline:** the `e2e-tests` job in `.github/workflows/deploy.yml` runs these tests on every pipeline run, in parallel with `build-and-test`. Both deploy jobs wait for it, so a failing end-to-end test blocks the deployment. The job writes a throwaway `Happie.Api/local.settings.json`, because that file is not in source control. When a new API setting becomes required at startup, add it to that step as well.

**Screenshot capture:** `Category=Screenshots` tests are skipped unless `HAPPIE_SCREENSHOT_LABEL` is set. They are a review tool for UI changes, not assertions. See `screenshot-comparison.md`.

## Property-based tests (FsCheck)

- Use **FsCheck 3.1+** which supports `async` property callbacks natively — **never use `GetAwaiter().GetResult()`**
- Property test methods return `Task<Property>`; the lambda passed to `Prop.ForAll` is `async`; call `.ToProperty()` on the result
- Mid-iteration cleanup (`DeleteAsync` etc.) is sometimes necessary even when tables are truncated at construction time, because FsCheck runs all iterations within a single test invocation — data written in iteration N persists into iteration N+1

```csharp
[Property(MaxTest = 100)]
public Property MyRepository_SomeProperty()
{
    return Prop.ForAll(
        MyArb(),
        async input =>
        {
            await _repository.UpsertAsync(input);
            var result = await _repository.GetAsync(input.Id);

            // Clean up if leftover data could affect subsequent iterations.
            await _repository.DeleteAsync(input.Id);

            return (result != null)
                .Label($"Expected to find {input.Id} after upsert");
        });
}
```
