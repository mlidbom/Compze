# Scheduled tevents

A scheduled tevent lets an exactly-once endpoint publish a fact once a UTC instant has passed. For example, an
order can record its payment deadline and schedule a tevent for that instant in the same unit of work.

```csharp
publisher.PublishAt(new PaymentDeadlineElapsed(order.Id), order.PaymentDeadlineUtc);
```

Here `publisher` is the scoped `IUnitOfWorkTeventPublisher`. Pass a bare `IExactlyOnceTevent` and a
`DateTime` whose `Kind` is `Utc`. Use `PublishAtAsync` to await the scheduling write. Its cancellation token
applies to that write. The caller's transaction commits the order and the schedule together, or rolls both back.

The publishing endpoint keeps the schedule in its durable inbox. Waiting occupies no handling slot or database
connection. The specified time is the earliest publication time. If the endpoint is busy, publication can be
later. If it is down, restarting it with the same identity and database recovers the schedule.

When due, a new unit of work publishes the tevent with the ordinary publisher wrapper. Local participation, the
outbox writes for the subscribers the publisher remembers then, and completion of the schedule commit together.
A subscriber that joined after scheduling can receive the tevent. A remembered subscriber that is offline receives
it on returning. The publication transaction determines its place in each delivery stream. Ordinary tessages
sent while the deadline was pending can arrive first. [Delivery guarantees](delivery-guarantees.md)

A deadline still passes if the payment arrived yesterday. The handler checks whether the order is still awaiting
payment and changes the order only if it is. A taggregate records that change at its actual version by raising its
own tevent. Its versioned tevents require immediate publication.
