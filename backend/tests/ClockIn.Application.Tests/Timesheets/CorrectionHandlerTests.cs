using AwesomeAssertions;
using ClockIn.Application.Common.Exceptions;
using ClockIn.Application.Timesheets.Commands;
using ClockIn.Domain.Accounts;
using ClockIn.Domain.Common;
using ClockIn.Domain.Timesheets;
using NSubstitute;

namespace ClockIn.Application.Tests.Timesheets;

/// <summary>request, accept and decline correction features: the request and its timesheet change in one transaction.</summary>
public sealed class CorrectionHandlerTests
{
    private static readonly Week LastWeek = TimesheetWorld.WeekOf(2026, 10, 19);

    private readonly TimesheetWorld _world = new();

    [Fact]
    public async Task Requests_a_correction_on_a_locked_timesheet()
    {
        Timesheet week = _world.Week(_world.Eve, LastWeek, TimesheetStatus.Approved);

        await Request(week);

        await _world.CorrectionsRepository.Received(1).SaveOrUpdateAsync(
            Arg.Is<CorrectionRequest>(r => r.TimesheetId == week.Id && r.Status == CorrectionStatus.Pending), Arg.Any<CancellationToken>());
        week.History[^1].Kind.Should().Be(TimesheetEventKind.CorrectionRequested);
        await _world.TimesheetsRepository.Received(1).SaveOrUpdateAsync(week, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rejects_a_request_on_a_draft_before_saving_anything()
    {
        Timesheet week = _world.Week(_world.Eve, LastWeek);

        var act = () => Request(week);

        (await act.Should().ThrowAsync<DomainException>()).Which.Code.Should().Be("TimesheetIsEditable");
        await _world.CorrectionsRepository.DidNotReceive().SaveOrUpdateAsync(Arg.Any<CorrectionRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Rejects_a_second_pending_request()
    {
        Timesheet week = _world.Week(_world.Eve, LastWeek, TimesheetStatus.Approved);
        _world.PendingRequest(week);

        var act = () => Request(week);

        (await act.Should().ThrowAsync<ConflictException>()).Which.Code.Should().Be("CorrectionRequestAlreadyPending");
    }

    [Fact]
    public async Task Forbids_requesting_on_someone_elses_timesheet()
    {
        Timesheet week = _world.Week(_world.Ed, LastWeek, TimesheetStatus.Approved);

        var act = () => Request(week);

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Accepts_as_the_current_approver()
    {
        Timesheet week = _world.Week(_world.Eve, LastWeek, TimesheetStatus.Approved);
        CorrectionRequest request = _world.PendingRequest(week);
        _world.SignIn(_world.Sam);

        await Accept(request, "go ahead");

        request.Status.Should().Be(CorrectionStatus.Accepted);
        week.Status.Should().Be(TimesheetStatus.Draft);
        week.History[^1].Kind.Should().Be(TimesheetEventKind.Reopened);
        await _world.TimesheetsRepository.Received(1).SaveOrUpdateAsync(week, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Declines_and_records_it_in_the_timesheet_history()
    {
        Timesheet week = _world.Week(_world.Eve, LastWeek, TimesheetStatus.Approved);
        CorrectionRequest request = _world.PendingRequest(week);
        _world.SignIn(_world.Sam);

        await Decline(request, "already paid");

        request.Status.Should().Be(CorrectionStatus.Declined);
        week.Status.Should().Be(TimesheetStatus.Approved);
        week.History[^1].Kind.Should().Be(TimesheetEventKind.CorrectionDeclined);
        await _world.TimesheetsRepository.Received(1).SaveOrUpdateAsync(week, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("Eve", "Eve")]
    [InlineData("Eve", "Ed")]
    [InlineData("Eve", "Sue")]
    [InlineData("Sam", "Sam")]
    [InlineData("Sam", "Sue")]
    public async Task Forbids_anyone_but_the_current_approver(string owner, string actor)
    {
        CorrectionRequest request = _world.PendingRequest(_world.Week(Person(owner), LastWeek, TimesheetStatus.Approved));
        _world.SignIn(Person(actor));

        var accept = () => Accept(request, null);
        var decline = () => Decline(request, "no");

        await accept.Should().ThrowAsync<ForbiddenException>();
        await decline.Should().ThrowAsync<ForbiddenException>();
    }

    private User Person(string name) => name switch
    {
        "Eve" => _world.Eve,
        "Ed" => _world.Ed,
        "Sam" => _world.Sam,
        _ => _world.Sue,
    };

    private Task<Guid> Request(Timesheet week) =>
        new RequestCorrectionHandler(_world.TimesheetAccess, _world.TimesheetsRepository, _world.CorrectionsRepository, _world.Clock)
            .HandleAsync(new RequestCorrectionCommand(week.Id.Value, "Wednesday shift is missing"), CancellationToken.None);

    private Task Accept(CorrectionRequest request, string? comment) =>
        new AcceptCorrectionHandler(_world.CurrentUser, _world.TimesheetAccess, _world.TimesheetsRepository, _world.CorrectionsRepository, _world.Clock)
            .HandleAsync(new AcceptCorrectionCommand(request.Id.Value, comment), CancellationToken.None);

    private Task Decline(CorrectionRequest request, string comment) =>
        new DeclineCorrectionHandler(_world.CurrentUser, _world.TimesheetAccess, _world.TimesheetsRepository, _world.CorrectionsRepository, _world.Clock)
            .HandleAsync(new DeclineCorrectionCommand(request.Id.Value, comment), CancellationToken.None);
}
