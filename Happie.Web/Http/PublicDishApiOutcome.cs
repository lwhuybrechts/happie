namespace Happie.Web.Http;

/// <summary>Outcome of a public dish API call that callers must tell apart.</summary>
public enum PublicDishApiOutcome
{
    /// <summary>The call succeeded and the result carries a value.</summary>
    Success,

    /// <summary>The API answered 404 NOT_FOUND.</summary>
    NotFound,

    /// <summary>The API answered 409 DISH_ALREADY_EXISTS.</summary>
    AlreadyExists,

    /// <summary>The API answered 422 VALIDATION_ERROR.</summary>
    ValidationError,
}
