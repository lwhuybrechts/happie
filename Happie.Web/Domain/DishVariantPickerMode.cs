namespace Happie.Web.Domain;

/// <summary>Describes what the variant picker is used for, which decides the confirm action.</summary>
public enum DishVariantPickerMode
{
    // The housemate picks a version to copy.
    Copy,

    // The housemate picks a version to compare with the own version.
    Compare,
}
