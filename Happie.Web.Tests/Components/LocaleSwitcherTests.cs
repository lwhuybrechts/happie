using Bunit;
using Happie.Web.Components;
using Happie.Web.Tests.Helpers;

namespace Happie.Web.Tests.Components;

public class LocaleSwitcherTests : BunitContext
{
    public LocaleSwitcherTests()
    {
        this.RegisterSettingsServices();
    }

    [Fact]
    public void Click_LocaleButton_MarksSettingsToReopenBeforeReload()
    {
        // Arrange.
        var cut = Render<LocaleSwitcher>();

        // Act.
        cut.Find("button[aria-label='Switch to English']").Click();

        // Assert.
        var invocationIdentifiers = JSInterop.Invocations.Select(x => x.Identifier).ToList();
        var markInvocation = JSInterop.Invocations
            .Single(x => x.Identifier == "sessionStorage.setItem");
        Assert.Equal(
            ("reopenSettingsAfterLocaleSwitch", true),
            (markInvocation.Arguments[0]?.ToString(), invocationIdentifiers.Contains("localStorage.setItem")));
    }
}
