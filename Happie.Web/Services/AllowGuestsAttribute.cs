namespace Happie.Web.Services;

/// <summary>
/// Opts a page in to guest sessions. A page without this attribute is closed to guests, so a new page stays
/// inaccessible to guests until it declares <c>@attribute [AllowGuests]</c>. <see cref="Components.GuestAwareRouteView"/>
/// enforces it, mirroring the backend's <c>AllowGuests</c> policy.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class AllowGuestsAttribute : Attribute
{
}
