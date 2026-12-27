namespace Happie.Web.Http;

/// <summary>Result of a public dish API call: the outcome and, on success, the returned value.</summary>
/// <typeparam name="T">The type of the response body.</typeparam>
public record PublicDishApiResult<T>(PublicDishApiOutcome Outcome, T? Value = default)
    where T : class
{
    /// <summary>True when the call succeeded and <see cref="Value"/> is set.</summary>
    public bool IsSuccess => Outcome == PublicDishApiOutcome.Success;
}
