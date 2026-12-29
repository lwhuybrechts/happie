using System.Net;
using System.Net.Http.Json;
using Bunit;
using ExpectedObjects;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;
using RichardSzalay.MockHttp;

namespace Happie.Web.Tests.Components;

public class NudgeModalResultViewTests : BunitContext
{
    private const string Date = "2030-01-15";

    private static readonly Guid SenderId = Guid.NewGuid();
    private static readonly Guid BobId = Guid.NewGuid();
    private static readonly Guid CarolId = Guid.NewGuid();
    private static readonly Guid DaveId = Guid.NewGuid();

    private readonly RichardSzalay.MockHttp.MockHttpMessageHandler _mockHttp = new();

    public NudgeModalResultViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");
        var connectivityMock = new Mock<IConnectivityService>();
        connectivityMock.Setup(x => x.IsOnline).Returns(true);

        Services.AddSingleton(httpClient);
        Services.AddSingleton(connectivityMock.Object);
        Services.AddSingleton<IStringLocalizer<AppStrings>>(new EnglishStringLocalizer());
    }

    [Fact]
    public void Send_SomeRecipientsSkipped_ShowsPartialHeadingAndSkippedNamesWithReasons()
    {
        // Arrange.
        SetupNudgeResponse(
            new NudgeSkippedDto(BobId, NudgeSkipReasons.PushNotEnabled),
            new NudgeSkippedDto(CarolId, NudgeSkipReasons.TypeDisabled));
        var cut = RenderOpenedModal();

        // Act.
        Send(cut);

        // Assert.
        (Localize("NudgeResult_HeadingPartial"),
                $"Bob|{Localize("NudgeResult_Reason_PushNotEnabled")};Carol|{Localize("NudgeResult_Reason_TypeDisabled")}")
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".modal-shell__title").TextContent.Trim(), ReadSkippedItems(cut)));
    }

    [Fact]
    public void Send_SomeRecipientsSkipped_ShowsReceivedNamesAndSuggestion()
    {
        // Arrange.
        SetupNudgeResponse(
            new NudgeSkippedDto(BobId, NudgeSkipReasons.PushNotEnabled),
            new NudgeSkippedDto(CarolId, NudgeSkipReasons.TypeDisabled));
        var cut = RenderOpenedModal();

        // Act.
        Send(cut);

        // Assert.
        ("Dave", Localize("NudgeResult_Suggestion"))
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".nudge-modal__result-received").TextContent.Trim(),
                cut.Find(".nudge-modal__result-suggestion").TextContent.Trim()));
    }

    [Fact]
    public void Send_OneRecipientSkipped_ShowsSuggestionWithRecipientName()
    {
        // Arrange.
        SetupNudgeResponse(new NudgeSkippedDto(BobId, NudgeSkipReasons.TypeDisabled));
        var cut = RenderOpenedModal();

        // Act.
        Send(cut);

        // Assert.
        Assert.Equal(Localize("NudgeResult_SuggestionSingle", "Bob"), cut.Find(".nudge-modal__result-suggestion").TextContent.Trim());
    }

    [Fact]
    public void Send_AllRecipientsSkipped_ShowsNoneSentHeadingWithoutReceivedSection()
    {
        // Arrange.
        SetupNudgeResponse(
            new NudgeSkippedDto(BobId, NudgeSkipReasons.PushNotEnabled),
            new NudgeSkippedDto(CarolId, NudgeSkipReasons.PushNotEnabled),
            new NudgeSkippedDto(DaveId, NudgeSkipReasons.TypeDisabled));
        var cut = RenderOpenedModal();

        // Act.
        Send(cut);

        // Assert.
        (Localize("NudgeResult_HeadingNoneSent"), 0)
            .ToExpectedObject()
            .ShouldEqual((cut.Find(".modal-shell__title").TextContent.Trim(), cut.FindAll(".nudge-modal__result-received").Count));
    }

    [Fact]
    public void Send_UnknownSkipReason_ShowsFallbackText()
    {
        // Arrange.
        SetupNudgeResponse(new NudgeSkippedDto(BobId, "SOMETHING_NEW"));
        var cut = RenderOpenedModal();

        // Act.
        Send(cut);

        // Assert.
        Assert.Equal($"Bob|{Localize("NudgeResult_Reason_Unknown")}", ReadSkippedItems(cut));
    }

    [Fact]
    public void Send_SomeRecipientsSkipped_ReplacesSendButtonWithCloseButton()
    {
        // Arrange.
        SetupNudgeResponse(new NudgeSkippedDto(BobId, NudgeSkipReasons.PushNotEnabled));
        var cut = RenderOpenedModal();

        // Act.
        Send(cut);

        // Assert.
        (0, Localize("NudgeResult_Close"))
            .ToExpectedObject()
            .ShouldEqual((cut.FindAll(".nudge-modal__send-btn").Count, cut.Find(".modal-shell__footer button").TextContent.Trim()));
    }

    [Fact]
    public void Click_CloseButton_ClosesModal()
    {
        // Arrange.
        SetupNudgeResponse(new NudgeSkippedDto(BobId, NudgeSkipReasons.PushNotEnabled));
        var cut = RenderOpenedModal();
        Send(cut);

        // Act.
        cut.Find(".modal-shell__footer button").Click();

        // Assert.
        Assert.Empty(cut.FindAll("[role='dialog']"));
    }

    [Fact]
    public void Send_NoRecipientsSkipped_ClosesModalWithoutResultView()
    {
        // Arrange.
        SetupNudgeResponse();
        var cut = RenderOpenedModal();

        // Act.
        Send(cut);

        // Assert.
        Assert.Empty(cut.FindAll("[role='dialog']"));
    }

    // Formats each skipped item as "name|reason text" and joins the items with semicolons.
    private static string ReadSkippedItems(IRenderedComponent<NudgeModal> cut) =>
        string.Join(
            ";",
            cut.FindAll(".nudge-modal__result-item").Select(x =>
            {
                var name = x.QuerySelector("strong")!.TextContent.Trim();
                return $"{name}|{x.TextContent.Replace(name, string.Empty).Trim()}";
            }));

    private static void Send(IRenderedComponent<NudgeModal> cut)
    {
        cut.Find(".nudge-modal__send-btn").Click();
        cut.WaitForState(() => cut.FindAll(".nudge-modal__send-btn").Count == 0);
    }

    private void SetupNudgeResponse(params NudgeSkippedDto[] skipped)
    {
        var response = new NudgeResponse([], skipped);
        _mockHttp.When(HttpMethod.Post, $"http://localhost/api/days/{Date}/nudge")
            .Respond(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(response) });
    }

    private IRenderedComponent<NudgeModal> RenderOpenedModal()
    {
        var cut = Render<NudgeModal>(parameters => parameters
            .Add(x => x.Attendance, CreateAttendance())
            .Add(x => x.ActiveHousemateId, SenderId)
            .Add(x => x.Date, Date));
        cut.Instance.Open();
        cut.Render();
        return cut;
    }

    private string Localize(string key) =>
        Services.GetRequiredService<IStringLocalizer<AppStrings>>()[key].Value;

    private string Localize(string key, params object[] arguments) =>
        Services.GetRequiredService<IStringLocalizer<AppStrings>>()[key, arguments].Value;

    private static List<AttendanceDto> CreateAttendance() =>
    [
        new(SenderId, "Alice", HousemateColors.Palette[0], AttendanceStatus.EatingIn, false),
        new(BobId, "Bob", HousemateColors.Palette[1], AttendanceStatus.Unknown, false),
        new(CarolId, "Carol", HousemateColors.Palette[2], AttendanceStatus.Unknown, false),
        new(DaveId, "Dave", HousemateColors.Palette[3], AttendanceStatus.Unknown, false),
    ];
}
