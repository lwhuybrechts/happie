using Happie.Web.Services;

namespace Happie.Web.Tests.Helpers;

/// <summary>Version tracker whose previous version task is controlled by the test.</summary>
public class FakeVersionTracker : VersionTracker
{
    private readonly Task<string?> _previousVersionTask;

    public FakeVersionTracker(Task<string?> previousVersionTask)
        : base(null!, null!, null!)
    {
        _previousVersionTask = previousVersionTask;
    }

    /// <summary>The number of times the previous version was requested.</summary>
    public int CallCount { get; private set; }

    public override Task<string?> GetPreviousVersionAsync()
    {
        CallCount++;
        return _previousVersionTask;
    }
}
