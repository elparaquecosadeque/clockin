# 0012. Change related aggregates in one transaction, without domain events

- **Status:** Accepted
- **Date:** 2026-11-02

## Context

`CODE_STYLE.md` required one aggregate per transaction. Effects on other aggregates went through domain events, which the unit of work dispatched to in-process subscribers before committing.

In practice, only `CorrectionRequest` raised events: `CorrectionRequested`, `CorrectionRequestAccepted` and `CorrectionRequestDeclined`. Each had exactly one subscriber, which updated the request's `Timesheet`. The two aggregates share one database and one transaction. Accepting a request *means* reopening its timesheet: it is one business action, not two systems reacting to each other.

The events therefore decoupled nothing. They cost about a dozen types: events, subscribers, a queue, a dispatch loop and registrations in both hosts. They also hid the second change from the command that caused it.

## Decision

A command may change related aggregates in one transaction; use an outbox when a reaction crosses a process or system boundary.

- The correction commands change both aggregates themselves:
  - `RequestCorrection` records the request on the timesheet;
  - `AcceptCorrection` reopens it;
  - `DeclineCorrection` records the decline.
  
  Each aggregate still protects its own rules through its own methods.
- The domain-event plumbing is removed: `IDomainEvent`, `IRaisesDomainEvents`, the three events, `IDomainEventSubscriber`, `DomainEventSubscriber<T>`, the subscribers, `PendingDomainEvents`, the dispatch loop in `UnitOfWork`, and the registrations in both hosts.
- [ADR 0010](0010-development-public-api-with-direct-handlers.md)'s mention of event dispatch inside the PublicApi transaction no longer applies; the rest of that ADR stands.
- A reaction that must reach another process or system (an email, another service, another database) would use Wolverine's transactional outbox, decided in its own ADR.

**Alternatives considered:**
- Keeping the events for future reactions was rejected. A future reaction across a boundary needs durable delivery, so it would replace the in-process dispatcher rather than reuse it.
- Calling one aggregate from inside another was rejected. Aggregates reference each other by id only.

## Consequences

- Each command shows every change it makes, in one place.
- A command that touches two aggregates must save both. Both saves run in the command's transaction (`ITransactional`), so a failure in either rolls back both.
- Optimistic concurrency still applies to each aggregate's own `Version`.
- If one fact later needs several in-process reactions, or several commands cause the same reaction, extract a shared application service ([ADR 0008](0008-shared-handler-logic-in-injected-services.md)) before considering events again.
