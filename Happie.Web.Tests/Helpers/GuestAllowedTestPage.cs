using Happie.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Happie.Web.Tests.Helpers;

/// <summary>Test page that opts in to guest sessions.</summary>
[AllowGuests]
public class GuestAllowedTestPage : ComponentBase
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddMarkupContent(0, "<p class=\"test-page\">Page</p>");
    }
}
