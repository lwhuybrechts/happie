using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Moq;

namespace Happie.Api.Tests.Authorization;

// Feature: guest-past-day-access, Property 3: Guest write guard ignores attendance
/// <summary>Property-based tests for <see cref="GuestSessionGuard.CheckDate"/>.</summary>
public class GuestSessionGuardPropertyTests
{
    private static readonly DateOnly _windowStart = new(2025, 1, 1);

    private const int WindowDays = 60;

    /// <summary>
    /// For any session role, date, and earliest date, the write guard returns 403 FORBIDDEN exactly when the
    /// session is a guest session and the date is before the earliest date. The decision does not depend on
    /// whether the guest attended that day, because the guard takes no attendance input.
    /// **Validates: Requirements 3.1, 3.3, 4.1**
    /// </summary>
    [Property(MaxTest = 100)]
    public Property CheckDate_AnyRoleAndDate_ForbidsOnlyGuestOnPastDate()
    {
        return Prop.ForAll(
            ScenarioArb(),
            scenario =>
            {
                // Arrange.
                var context = CreateContext(scenario.IsGuest, scenario.HasPinnedPerson);
                var shouldForbid = scenario.IsGuest && scenario.Date < scenario.EarliestDate;

                // Act.
                var result = GuestSessionGuard.CheckDate(context, scenario.Date, scenario.EarliestDate);

                // Assert.
                var isForbidden = result is ObjectResult
                {
                    StatusCode: 403,
                    Value: ApiErrorResponse { Code: ApiErrorCodes.Forbidden },
                };
                var matches = shouldForbid ? isForbidden : result is null;

                return matches
                    .Label($"Guest={scenario.IsGuest}, date={scenario.Date}, earliest={scenario.EarliestDate}, shouldForbid={shouldForbid}, result={result}");
            });
    }

    private static Arbitrary<GuardScenario> ScenarioArb()
    {
        // Dates come from a small window, so the date and earliest date regularly coincide or sit next to each other.
        var dateGen = Gen.Choose(0, WindowDays - 1).Select(x => _windowStart.AddDays(x));

        var gen = Gen.Elements(true, false).SelectMany(isGuest =>
            Gen.Elements(true, false).SelectMany(hasPinnedPerson =>
                dateGen.SelectMany(date =>
                    dateGen.Select(earliestDate =>
                        new GuardScenario(isGuest, hasPinnedPerson, date, earliestDate)))));

        return Arb.From(gen);
    }

    private static FunctionContext CreateContext(bool isGuest, bool hasPinnedPerson)
    {
        var items = new Dictionary<object, object>();
        if (isGuest)
            items[FunctionContextKeys.Role] = SessionClaims.GuestRoleValue;

        if (hasPinnedPerson)
            items[FunctionContextKeys.PersonId] = Guid.NewGuid();

        var contextMock = new Mock<FunctionContext>();
        contextMock.Setup(x => x.Items).Returns(items);

        return contextMock.Object;
    }

    private sealed record GuardScenario(bool IsGuest, bool HasPinnedPerson, DateOnly Date, DateOnly EarliestDate);
}
