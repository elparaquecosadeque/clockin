# 0013. Private helpers are instance methods

- **Status:** Accepted
- **Date:** 2026-11-02

## Context

The baseline enables the `latest-recommended` .NET analyzers. They include CA1822, which asks for `static` on any member that doesn't use the instance. Every private helper of a handler, repository or other service was therefore `private static`.

The owner reads `static` as "available beyond this class". A helper that only exists for one class, and is only called from it, should look like an ordinary private method.

## Decision

Private helpers of instance classes are private instance methods. CA1822 is turned off for all C# code in `.editorconfig`; before, it was off only for tests.

A method stays `static` where C# requires it or where it serves callers outside one instance:
- members of static classes (`*Helper`, `*Extensions`, `*Constants`, `*Module`, `*Mappings`);
- methods called from static members: the `Program` setup methods called from `Main`, and the helpers of static factories such as `Team.Create` and `Email.TryCreate`;
- source-generated methods (`[LoggerMessage]`, `[GeneratedRegex]`);
- methods called inside a database query expression, because linq2db cannot translate a call that captures the instance (`ReportingReads.DurationSeconds`);
- public static factories (`Order.Create`).

Test helpers keep their current form.

**Alternative considered:** keeping CA1822 and documenting that `private static` is still private. It was rejected because it keeps a modifier whose meaning the owner finds misleading.

## Consequences

- Private helpers read as part of their class.
- Nothing flags a helper that could be static any more. A private helper may now use the class's injected dependencies, so whether it does is a review concern.
- 37 existing helpers were changed in one commit, with behaviour unchanged. `ReportingReads.DurationSeconds` stays static: as an instance method it broke the reporting queries.
