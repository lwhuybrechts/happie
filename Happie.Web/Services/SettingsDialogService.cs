namespace Happie.Web.Services;

/// <summary>Holds the open state of the Settings dialog so every layout (sidebar and mobile header) shares one dialog.</summary>
public class SettingsDialogService
{
    /// <summary>Whether the Settings dialog is open.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Whether the dialog opens directly on the release notes view.</summary>
    public bool ShowReleaseNotesOnOpen { get; private set; }

    /// <summary>Raised when <see cref="IsOpen"/> or <see cref="ShowReleaseNotesOnOpen"/> changed.</summary>
    public event Action? OnChanged;

    /// <summary>Opens the dialog on its main view.</summary>
    public void Open()
    {
        Update(isOpen: true, showReleaseNotesOnOpen: false);
    }

    /// <summary>Opens the dialog on the release notes view.</summary>
    public void OpenReleaseNotes()
    {
        Update(isOpen: true, showReleaseNotesOnOpen: true);
    }

    /// <summary>Closes the dialog.</summary>
    public void Close()
    {
        Update(isOpen: false, showReleaseNotesOnOpen: ShowReleaseNotesOnOpen);
    }

    private void Update(bool isOpen, bool showReleaseNotesOnOpen)
    {
        if (IsOpen == isOpen && ShowReleaseNotesOnOpen == showReleaseNotesOnOpen)
            return;

        IsOpen = isOpen;
        ShowReleaseNotesOnOpen = showReleaseNotesOnOpen;
        OnChanged?.Invoke();
    }
}
