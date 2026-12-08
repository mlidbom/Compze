# Scheduled tevents

A scheduled tevent lets an exactly-once endpoint publish a fact once an instant has passed. For example, an
order can record its payment deadline and schedule a tevent for that instant in the same unit of work.

```csharp
publisher.PublishAt(new PaymentDeadlineElapsed(order.Id), order.PaymentDeadline);
```

Here `publisher` is the scoped `IUnitOfWorkTeventPublisher`. Pass a bare `IExactlyOnceTevent` and the
`DateTimeOffset` it is due at. Use `PublishAtAsync` to await the scheduling write. Its cancellation token
applies to that write. The caller's transaction commits the order and the schedule together, or rolls both back.

The publishing endpoint keeps the schedule in its durable inbox. Waiting occupies no handling slot or database
connection. The specified time is the earliest publication time. If the endpoint is busy, publication can be
later. If it is down, restarting it with the same identity and database recovers the schedule.

The endpoint tells when a schedule is due by its clock: the `TimeProvider` registered in its container, or
`TimeProvider.System` when none is. A test registers Microsoft's `FakeTimeProvider`, from the package
Microsoft.Extensions.TimeProvider.Testing, and moves it. Moving it to the due time, or past it, makes the publication
due before the move returns, and the test's own code reads the same time:

```csharp
var clock = new FakeTimeProvider(new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero));
endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));
//...
clock.Advance(TimeSpan.FromHours(1));
```

When due, a new unit of work publishes the tevent with the ordinary publisher wrapper. Local participation, the
outbox writes for the subscribers the publisher remembers then, and completion of the schedule commit together.
A subscriber that joined after scheduling can receive the tevent. A remembered subscriber that is offline receives
it on returning. The publication transaction determines its place in each delivery stream. Ordinary tessages
sent while the deadline was pending can arrive first. [Delivery guarantees](delivery-guarantees.md)

A deadline still passes if the payment arrived yesterday. The handler checks whether the order is still awaiting
payment and changes the order only if it is. A taggregate records that change at its actual version by raising its
own tevent. Its versioned tevents require immediate publication.
