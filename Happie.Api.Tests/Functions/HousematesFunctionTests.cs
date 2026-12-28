using ExpectedObjects;
using Happie.Api.Constants;
using Happie.Api.Functions;
using Happie.Api.Handlers;
using Happie.Api.Results;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Moq;

namespace Happie.Api.Tests.Functions;

/// <summary>Unit tests for <see cref="HousematesFunction"/>.</summary>
public class HousematesFunctionTests
{
    private readonly Mock<IHousemateHandler> _housemateHandlerMock = new();
    private readonly HousematesFunction _sut;

    /// <summary>Initializes a new instance of <see cref="HousematesFunctionTests"/> with a mocked housemate handler.</summary>
    public HousematesFunctionTests()
    {
        _sut = new HousematesFunction(_housemateHandlerMock.Object);
    }

    /// <summary>When the handler returns ColorConflict, the function returns HTTP 409.</summary>
    [Fact]
    public async Task PatchAsync_ColorConflict_ReturnsConflict()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupUpdateHousemateAsync(householdId, housemateId, new UpdateHousemateResult(UpdateHousemateOutcome.ColorConflict, ErrorMessage: "This color is already in use by another housemate."));

        var request = HttpRequestFactory.Create(new UpdateHousemateRequest(null, "#FF0000"));
        var context = CreateFunctionContext(householdId);

        // Act.
        var result = await _sut.PatchAsync(request, housemateId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<ConflictObjectResult>(result);
    }

    /// <summary>When the handler returns NotFound, the function returns HTTP 404.</summary>
    [Fact]
    public async Task PatchAsync_HousemateNotFound_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupUpdateHousemateAsync(householdId, housemateId, new UpdateHousemateResult(UpdateHousemateOutcome.NotFound));

        var request = HttpRequestFactory.Create(new UpdateHousemateRequest("New Name", null));
        var context = CreateFunctionContext(householdId);

        // Act.
        var result = await _sut.PatchAsync(request, housemateId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<NotFoundObjectResult>(result);
    }

    /// <summary>When the handler returns NotFound, the delete function returns HTTP 404.</summary>
    [Fact]
    public async Task DeleteAsync_HousemateNotFound_ReturnsNotFound()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupDeleteHousemateAsync(householdId, housemateId, DeleteHousemateOutcome.NotFound);

        var request = HttpRequestFactory.Create<object?>(null);
        var context = CreateFunctionContext(householdId);

        // Act.
        var result = await _sut.DeleteAsync(request, housemateId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<NotFoundObjectResult>(result);
    }

    /// <summary>When the handler returns Success, the delete function returns HTTP 204.</summary>
    [Fact]
    public async Task DeleteAsync_Success_ReturnsNoContent()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupDeleteHousemateAsync(householdId, housemateId, DeleteHousemateOutcome.Success);

        var request = HttpRequestFactory.Create<object?>(null);
        var context = CreateFunctionContext(householdId);

        // Act.
        var result = await _sut.DeleteAsync(request, housemateId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>A successful report returns HTTP 200 with the stored version as previous version.</summary>
    [Fact]
    public async Task ReportVersionAsync_SuccessWithPreviousVersion_ReturnsOkWithPreviousVersion()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupReportVersionAsync(householdId, housemateId, "1.0.5", new ReportVersionResult(ReportVersionOutcome.Success, "1.0.4"));

        var request = HttpRequestFactory.Create(new ReportVersionRequest("1.0.5"));
        var context = CreateFunctionContext(householdId, housemateId);

        // Act.
        var result = await _sut.ReportVersionAsync(request, context, CancellationToken.None);

        // Assert.
        var okResult = Assert.IsType<OkObjectResult>(result);
        new ReportVersionResponse("1.0.4")
            .ToExpectedObject()
            .ShouldEqual(okResult.Value);
    }

    /// <summary>A successful report without stored version returns HTTP 200 with a null previous version.</summary>
    [Fact]
    public async Task ReportVersionAsync_SuccessWithoutPreviousVersion_ReturnsOkWithNullPreviousVersion()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupReportVersionAsync(householdId, housemateId, "1.0.5", new ReportVersionResult(ReportVersionOutcome.Success, null));

        var request = HttpRequestFactory.Create(new ReportVersionRequest("1.0.5"));
        var context = CreateFunctionContext(householdId, housemateId);

        // Act.
        var result = await _sut.ReportVersionAsync(request, context, CancellationToken.None);

        // Assert.
        var okResult = Assert.IsType<OkObjectResult>(result);
        new ReportVersionResponse(null)
            .ToExpectedObject()
            .ShouldEqual(okResult.Value);
    }

    /// <summary>A skipped report (version 1.0.0) returns HTTP 204.</summary>
    [Fact]
    public async Task ReportVersionAsync_Skipped_ReturnsNoContent()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupReportVersionAsync(householdId, housemateId, "1.0.0", new ReportVersionResult(ReportVersionOutcome.Skipped));

        var request = HttpRequestFactory.Create(new ReportVersionRequest("1.0.0"));
        var context = CreateFunctionContext(householdId, housemateId);

        // Act.
        var result = await _sut.ReportVersionAsync(request, context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>An unknown, deleted or guest housemate returns HTTP 404 with the NOT_FOUND code.</summary>
    [Fact]
    public async Task ReportVersionAsync_NotFound_ReturnsNotFoundWithErrorBody()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupReportVersionAsync(householdId, housemateId, "1.0.5", new ReportVersionResult(ReportVersionOutcome.NotFound));

        var request = HttpRequestFactory.Create(new ReportVersionRequest("1.0.5"));
        var context = CreateFunctionContext(householdId, housemateId);

        // Act.
        var result = await _sut.ReportVersionAsync(request, context, CancellationToken.None);

        // Assert.
        var notFoundResult = Assert.IsType<NotFoundObjectResult>(result);
        new ApiErrorResponse("Housemate not found.", ApiErrorCodes.NotFound)
            .ToExpectedObject()
            .ShouldEqual(notFoundResult.Value);
    }

    /// <summary>When the handler reports a validation error, the function returns HTTP 422.</summary>
    [Fact]
    public async Task ReportVersionAsync_ValidationError_ReturnsUnprocessableEntity()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();

        SetupReportVersionAsync(householdId, housemateId, "1.0.5", new ReportVersionResult(ReportVersionOutcome.ValidationError));

        var request = HttpRequestFactory.Create(new ReportVersionRequest("1.0.5"));
        var context = CreateFunctionContext(householdId, housemateId);

        // Act.
        var result = await _sut.ReportVersionAsync(request, context, CancellationToken.None);

        // Assert.
        var unprocessableResult = Assert.IsType<UnprocessableEntityObjectResult>(result);
        new ApiErrorResponse("Version is invalid.", ApiErrorCodes.ValidationError)
            .ToExpectedObject()
            .ShouldEqual(unprocessableResult.Value);
    }

    /// <summary>A whitespace version is rejected by request validation with HTTP 422 before the handler is called.</summary>
    [Fact]
    public async Task ReportVersionAsync_WhitespaceVersion_ReturnsUnprocessableEntityWithoutHandlerCall()
    {
        // Arrange.
        var request = HttpRequestFactory.Create(new ReportVersionRequest("   "));
        var context = CreateFunctionContext(Guid.NewGuid(), Guid.NewGuid());

        // Act.
        var result = await _sut.ReportVersionAsync(request, context, CancellationToken.None);

        // Assert.
        Assert.IsType<UnprocessableEntityObjectResult>(result);
        _housemateHandlerMock.Verify(
            x => x.ReportVersionAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>A missing request body returns HTTP 400.</summary>
    [Fact]
    public async Task ReportVersionAsync_NullBody_ReturnsBadRequest()
    {
        // Arrange.
        var request = HttpRequestFactory.Create<object?>(null);
        var context = CreateFunctionContext(Guid.NewGuid(), Guid.NewGuid());

        // Act.
        var result = await _sut.ReportVersionAsync(request, context, CancellationToken.None);

        // Assert.
        Assert.IsType<BadRequestObjectResult>(result);
    }

    /// <summary>The response serializes the previous version under the wire name previousVersion.</summary>
    [Fact]
    public void ReportVersionResponse_Serialized_UsesCamelCaseWireName()
    {
        // Act.
        var json = System.Text.Json.JsonSerializer.Serialize(new ReportVersionResponse("1.0.4"));

        // Assert.
        Assert.Equal("{\"previousVersion\":\"1.0.4\"}", json);
    }

    private void SetupReportVersionAsync(Guid householdId, Guid housemateId, string version, ReportVersionResult returns)
    {
        _housemateHandlerMock
            .Setup(x => x.ReportVersionAsync(householdId, housemateId, version, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupUpdateHousemateAsync(Guid householdId, Guid housemateId, UpdateHousemateResult returns)
    {
        _housemateHandlerMock
            .Setup(x => x.UpdateHousemateAsync(householdId, housemateId, It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupDeleteHousemateAsync(Guid householdId, Guid housemateId, DeleteHousemateOutcome returns)
    {
        _housemateHandlerMock
            .Setup(x => x.DeleteHousemateAsync(householdId, housemateId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private static FunctionContext CreateFunctionContext(Guid householdId, Guid? housemateId = null)
    {
        var items = new Dictionary<object, object>
        {
            [FunctionContextKeys.HouseholdId] = householdId,
        };

        if (housemateId.HasValue)
            items[FunctionContextKeys.HousemateId] = housemateId.Value;

        var contextMock = new Mock<FunctionContext>();
        contextMock.Setup(x => x.Items).Returns(items);

        return contextMock.Object;
    }
}
