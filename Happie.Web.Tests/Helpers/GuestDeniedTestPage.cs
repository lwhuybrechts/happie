using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Happie.Web.Tests.Helpers;

/// <summary>Test page that does not opt in to guest sessions.</summary>
public class GuestDeniedTestPage : ComponentBase
{
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.AddMarkupContent(0, "<p class=\"test-page\">Page</p>");
    }
}
