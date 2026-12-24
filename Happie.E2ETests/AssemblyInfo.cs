using Happie.E2ETests.Infrastructure;
using Xunit.Sdk;
using Xunit.v3;

// One running app and one browser are shared by every test in the assembly.
[assembly: AssemblyFixture(typeof(HappieAppFixture))]

// Every test runs in its own browser context, so tests can run in parallel, also within a class. Each test boots the
// Blazor app, which is CPU-heavy, so more parallel tests than this slow each other down instead of finishing sooner.
[assembly: Parallelization(Mode = ParallelMode.All, MaxThreads = 4)]
