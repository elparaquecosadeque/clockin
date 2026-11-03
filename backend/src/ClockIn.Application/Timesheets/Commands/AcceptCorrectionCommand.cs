using ClockIn.Application.Common.Interfaces;
using ClockIn.Application.Timesheets.Interfaces;
using ClockIn.Domain.Timesheets;
using FluentValidation;

namespace ClockIn.Application.Timesheets.Commands;

/// <summary>Reopens the timesheet to Draft in the same transaction.</summary>
public sealed record AcceptCorrectionCommand(Guid RequestId, string? Comment) : ITransactional;

public sealed class AcceptCorrectionValidator : AbstractValidator<AcceptCorrectionCommand>
{
    public AcceptCorrectionValidator() =>
        RuleFor(c => c.Comment).Must(c => c is null || c.Trim().Length <= Timesheet.MaxCommentLength)
            .WithMessage($"Use at most {Timesheet.MaxCommentLength} characters.");
}

public sealed class AcceptCorrectionHandler(
    ICurrentUser currentUser,
    TimesheetAccess timesheetAccess,
    ITimesheetRepository timesheetsRepository,
    ICorrectionRequestRepository correctionsRepository,
    TimeProvider time)
{
    public async Task HandleAsync(AcceptCorrectionCommand command, CancellationToken ct)
    {
        CorrectionRequest request = await timesheetAccess.ForApproverAsync(correctionsRepository, command.RequestId, ct);
        Timesheet timesheet = await timesheetsRepository.GetAsync(request.TimesheetId.Value, ct);
        DateTimeOffset now = time.GetUtcNow();
        request.Accept(currentUser.Id, command.Comment, now);
        timesheet.ReopenForCorrection(currentUser.Id, request.DecisionComment, now);
        await correctionsRepository.SaveOrUpdateAsync(request, ct);
        await timesheetsRepository.SaveOrUpdateAsync(timesheet, ct);
    }
}
