using Happie.Web.Services;

namespace Happie.Web.Tests.Services;

public class SettingsDialogServiceTests
{
    private readonly SettingsDialogService _sut = new();

    // --- Open ---

    [Fact]
    public void Open_WhenClosed_OpensOnMainView()
    {
        // Arrange.
        // Act.
        _sut.Open();

        // Assert.
        Assert.True(_sut.IsOpen && !_sut.ShowReleaseNotesOnOpen);
    }

    [Fact]
    public void Open_AfterOpenReleaseNotes_ResetsReleaseNotesFlag()
    {
        // Arrange.
        _sut.OpenReleaseNotes();

        // Act.
        _sut.Open();

        // Assert.
        Assert.False(_sut.ShowReleaseNotesOnOpen);
    }

    [Fact]
    public void Open_WhenClosed_RaisesOnChangedOnce()
    {
        // Arrange.
        var raisedCount = SubscribeCounter();

        // Act.
        _sut.Open();

        // Assert.
        Assert.Equal(1, raisedCount());
    }

    [Fact]
    public void Open_WhenAlreadyOpenOnMainView_DoesNotRaiseOnChanged()
    {
        // Arrange.
        _sut.Open();
        var raisedCount = SubscribeCounter();

        // Act.
        _sut.Open();

        // Assert.
        Assert.Equal(0, raisedCount());
    }

    [Fact]
    public void Open_WhenOpenOnReleaseNotes_RaisesOnChanged()
    {
        // Arrange.
        _sut.OpenReleaseNotes();
        var raisedCount = SubscribeCounter();

        // Act.
        _sut.Open();

        // Assert.
        Assert.Equal(1, raisedCount());
    }

    // --- OpenReleaseNotes ---

    [Fact]
    public void OpenReleaseNotes_WhenClosed_OpensOnReleaseNotes()
    {
        // Arrange.
        // Act.
        _sut.OpenReleaseNotes();

        // Assert.
        Assert.True(_sut.IsOpen && _sut.ShowReleaseNotesOnOpen);
    }

    [Fact]
    public void OpenReleaseNotes_WhenAlreadyOpenOnReleaseNotes_DoesNotRaiseOnChanged()
    {
        // Arrange.
        _sut.OpenReleaseNotes();
        var raisedCount = SubscribeCounter();

        // Act.
        _sut.OpenReleaseNotes();

        // Assert.
        Assert.Equal(0, raisedCount());
    }

    // --- Close ---

    [Fact]
    public void Close_WhenOpen_Closes()
    {
        // Arrange.
        _sut.Open();

        // Act.
        _sut.Close();

        // Assert.
        Assert.False(_sut.IsOpen);
    }

    [Fact]
    public void Close_WhenOpen_RaisesOnChangedOnce()
    {
        // Arrange.
        _sut.Open();
        var raisedCount = SubscribeCounter();

        // Act.
        _sut.Close();

        // Assert.
        Assert.Equal(1, raisedCount());
    }

    [Fact]
    public void Close_WhenAlreadyClosed_DoesNotRaiseOnChanged()
    {
        // Arrange.
        var raisedCount = SubscribeCounter();

        // Act.
        _sut.Close();

        // Assert.
        Assert.Equal(0, raisedCount());
    }

    private Func<int> SubscribeCounter()
    {
        var count = 0;
        _sut.OnChanged += () => count++;
        return () => count;
    }
}
