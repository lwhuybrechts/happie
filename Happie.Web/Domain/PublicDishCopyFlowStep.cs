namespace Happie.Web.Domain;

/// <summary>The dialog that the public dish copy flow currently shows.</summary>
public enum PublicDishCopyFlowStep
{
    // No dialog is shown and the flow is idle.
    None,

    // The variants are being fetched, shown as an empty preview.
    Loading,

    // The housemate chooses between several versions.
    Picker,

    // The housemate previews one version and can copy it.
    Preview,

    // The housemate is asked for a different description after a conflict.
    Prompt,

    // A message is shown that the housemate must dismiss.
    Notice,
}
