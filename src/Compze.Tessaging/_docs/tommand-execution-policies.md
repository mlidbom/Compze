# Tommand execution policies

A `TommandExecutionPolicy<TTommand>` governs all handling attempts of one registered nontransactional tommand handler.

| Property | Behavior |
|---|---|
| `MaximumConcurrentHandlingAttempts` | Bounds concurrent handling attempts of this registration. Another registration can run while all these places are occupied. |
| `CancelHandlingAttemptAfter` | Requests cancellation after this much execution time. A handler that ignores cancellation occupies its place until it returns. A late success is discarded. |
| `RetryPolicy` | Decides whether to retry after a recorded failure, and after what delay. The decision and due time survive restart. |
| `OnGivingUp` | Builds the terminal result from the tommand and an `IGivingUpContext`: the `Failure` of the last attempt, and the endpoint's clock, its `TimeProvider`, for a time the result records. Its tessages commit together with the failed mark. Omitting it produces an empty result. |

`RetryPolicy.GiveUpAfter(duration)` supplies the inbox's growing delays and failing-time limit. Implement
`IRetryPolicy<TTommand>.AfterFailure` when the decision depends on the tommand, its count of failed handling attempts, the elapsed
failing time or whether it timed out. Return `ITommandRetryDecision.RetryAfter(delay)` or
`ITommandRetryDecision.GiveUp`. During a delay the original tommand remains in its receiver's inbox and holds
no registration place.

A tommand the endpoint can't deserialize is marked failed at its first attempt, with an empty result: no attempt can mend
that, and neither the policy nor `OnGivingUp` can be called, as both take the tommand. Under `RetryPolicy.RetryForever`
it is attempted again after the growing delays, for a deployment of the endpoint that can read it.

Both the policy and `OnGivingUp` run outside a transaction. Make them repeatable and side-effect free. A crash
can require evaluating an uncommitted decision again. An attempt cut short by an endpoint stop leaves the count of failed
attempts and the retry budget intact. The successor starts its own full execution interval.

A terminally failed at-least-once tommand remains visible in endpoint administration with `Retry` absent. To
resume an operation, record the decision in the domain and send a fresh tommand with its own identity.
[Administering endpoints](administration.md)
