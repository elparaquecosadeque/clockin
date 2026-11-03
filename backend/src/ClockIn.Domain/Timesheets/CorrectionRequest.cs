using ClockIn.Domain.Accounts;
using ClockIn.Domain.Common;

namespace ClockIn.Domain.Timesheets;

/// <summary>An owner's ask to reopen a locked timesheet. At most one is pending per timesheet (database constraint).</summary>
public sealed class CorrectionRequest
{
    private CorrectionRequest(CorrectionRequestId id, TimesheetId timesheetId, UserId ownerId, string reason, DateTimeOffset requestedAt)
    {
        Id = id;
        TimesheetId = timesheetId;
        OwnerId = ownerId;
        Reason = reason;
        RequestedAt = requestedAt;
    }

    public CorrectionRequestId Id { get; }

    public TimesheetId TimesheetId { get; }

    public UserId OwnerId { get; }

    public string Reason { get; }

    public DateTimeOffset RequestedAt { get; }

    public CorrectionStatus Status { get; private set; }

    public UserId? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionComment { get; private set; }

    /// <summary>0 until first saved; the repository checks and bumps it on every save.</summary>
    public int Version { get; private init; }

    public static CorrectionRequest Create(TimesheetId timesheetId, UserId ownerId, string reason, DateTimeOffset now) =>
        new(CorrectionRequestId.New(), timesheetId, ownerId, reason.Trim(), now);

    /// <summary>Rebuilds a saved request. For repositories only; it checks no rules.</summary>
    public static CorrectionRequest Restore(
        CorrectionRequestId id, TimesheetId timesheetId, UserId ownerId, string reason, DateTimeOffset requestedAt,
        CorrectionStatus status, UserId? decidedBy, DateTimeOffset? decidedAt, string? decisionComment, int version) =>
        new(id, timesheetId, ownerId, reason, requestedAt)
        {
            Status = status,
            DecidedBy = decidedBy,
            DecidedAt = decidedAt,
            DecisionComment = decisionComment,
            Version = version,
        };

    public void Accept(UserId approver, string? comment, DateTimeOffset now) =>
        Decide(CorrectionStatus.Accepted, approver, string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(), now);

    public void Decline(UserId approver, string comment, DateTimeOffset now) =>
        Decide(CorrectionStatus.Declined, approver, comment.Trim(), now);

    private void Decide(CorrectionStatus status, UserId approver, string? comment, DateTimeOffset now)
    {
        if (Status != CorrectionStatus.Pending)
        {
            throw new DomainException("CorrectionRequestNotPending", "The request was already decided.");
        }

        Status = status;
        DecidedBy = approver;
        DecidedAt = now;
        DecisionComment = comment;
    }
}
