using Happie.Api.Constants;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>
/// Minimal <see cref="FunctionContext"/> for tests that call functions directly. Only <see cref="Items"/> is
/// functional, which is all the functions and <c>GuestSessionGuard</c> read from the context.
/// </summary>
internal sealed class GuestSessionFunctionContext : FunctionContext
{
    /// <summary>Initializes a new instance of <see cref="GuestSessionFunctionContext"/> with the session values the middleware would store.</summary>
    private GuestSessionFunctionContext(IDictionary<object, object> items)
    {
        Items = items;
    }

    /// <inheritdoc/>
    public override string InvocationId => throw new NotSupportedException();

    /// <inheritdoc/>
    public override string FunctionId => throw new NotSupportedException();

    /// <inheritdoc/>
    public override TraceContext TraceContext => throw new NotSupportedException();

    /// <inheritdoc/>
    public override BindingContext BindingContext => throw new NotSupportedException();

    /// <inheritdoc/>
    public override RetryContext RetryContext => throw new NotSupportedException();

    /// <inheritdoc/>
    public override IServiceProvider InstanceServices { get; set; } = null!;

    /// <inheritdoc/>
    public override FunctionDefinition FunctionDefinition => throw new NotSupportedException();

    /// <inheritdoc/>
    public override IDictionary<object, object> Items { get; set; }

    /// <inheritdoc/>
    public override IInvocationFeatures Features => throw new NotSupportedException();

    /// <summary>Creates the context of a guest session pinned to the given guest.</summary>
    public static GuestSessionFunctionContext CreateGuest(Guid householdId, Guid guestId) =>
        new(new Dictionary<object, object>
        {
            [FunctionContextKeys.HouseholdId] = householdId,
            [FunctionContextKeys.HousemateId] = guestId,
            [FunctionContextKeys.PersonId] = guestId,
            [FunctionContextKeys.Role] = "guest",
        });

    /// <summary>Creates the context of a housemate session acting as the given housemate.</summary>
    public static GuestSessionFunctionContext CreateHousemate(Guid householdId, Guid housemateId) =>
        new(new Dictionary<object, object>
        {
            [FunctionContextKeys.HouseholdId] = householdId,
            [FunctionContextKeys.HousemateId] = housemateId,
        });
}
