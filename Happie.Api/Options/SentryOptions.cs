namespace Happie.Api.Options;

/// <summary>Options for Sentry error monitoring, bound from the Sentry configuration section (Sentry:Dsn), which in Azure comes from the Key Vault secret Sentry--Dsn.</summary>
public class SentryOptions
{
    public const string SectionName = "Sentry";

    // Optional by design: without a DSN the Sentry SDK stays disabled (local development and tests).
    public string? Dsn { get; set; }
}
