- **Fixed: what an endpoint waited for on a `FakeTimeProvider` could come late or never, if a test advanced the clock just as
  the endpoint set its timer.** The endpoint read the clock, the test advanced it, and the timer then counted from the
  advanced time. Since a fake clock doesn't go on by itself, a test that had advanced it far enough waited in vain, now and
  then. Each of these now comes when the clock reaches its time, to the tick:
  - a tevent scheduled with `PublishAtAsync` or `PublishAt`
  - the retry of a tessage whose handling failed. Its delay now counts from the failure, so a test can advance the clock as
    soon as it observes `ITessageHandlingAttemptFailed`.
  - the `HandlingAttemptTimeout` of a non-transactional tommand handler
  - the deadline of a remote typermedia call
- **Fixed: an endpoint could lose a scheduled tevent until its next start, if a `FakeTimeProvider` ran the endpoint's timer on
  the thread that was setting it.** That happened when the clock was advanced in the moment after the timer was set.
