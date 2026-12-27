using Bunit;
using Happie.Web.Components;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;

namespace Happie.Web.Tests.Components;

public class VersionLinkTests : BunitContext
{
    public VersionLinkTests()
    {
        this.RegisterSettingsServices();
    }

    [Fact]
    public void Render_Always_ShowsVersionWithPrefixAsTextButton()
    {
        // Arrange & Act.
        var cut = RenderLink();

        // Assert.
        var button = cut.Find("button");
        Assert.Equal(
            ("button", "version-link", $"v{SettingsServicesExtensions.AppVersion}"),
            (button.GetAttribute("type"), button.GetAttribute("class"), button.TextContent.Trim()));
    }

    [Fact]
    public void Render_Always_HasAccessibleName()
    {
        // Arrange & Act.
        var cut = RenderLink();

        // Assert.
        Assert.Equal("VersionLink_AriaLabel", cut.Find("button").GetAttribute("aria-label"));
    }

    [Fact]
    public void Click_Link_InvokesOnClick()
    {
        // Arrange.
        var clickCount = 0;
        var cut = RenderLink(() => clickCount++);

        // Act.
        cut.Find("button").Click();

        // Assert.
        Assert.Equal(1, clickCount);
    }

    private IRenderedComponent<VersionLink> RenderLink(Action? onClick = null)
    {
        return Render<VersionLink>(parameters => parameters
            .Add(x => x.OnClick, EventCallback.Factory.Create(this, onClick ?? (() => { }))));
    }
}
