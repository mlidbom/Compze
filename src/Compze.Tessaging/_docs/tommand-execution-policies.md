# Tommand execution policies

A `TommandExecutionPolicy<TTommand>` governs all tries of one registered nontransactional tommand handler.

| Property | Behavior |
|---|---|
| `MaximumConcurrentTries` | Bounds concurrent tries of this registration. Another registration can run while all these places are occupied. |
| `CancelTryAfter` | Requests cancellation after this much execution time. A handler that ignores cancellation keeps its place until it returns. A late success is discarded. |
| `RetryPolicy` | Decides whether a recorded failure should be tried again and after what delay. The decision and due time survive restart. |
| `OnGivingUp` | Builds the terminal result from the tommand and an `IGivingUpContext`: the `Failure` of the last try, and the endpoint's clock, its `TimeProvider`, for a time the result records. Its tessages commit together with the failed mark. Omitting it produces an empty result. |

`RetryPolicy.GiveUpAfter(duration)` supplies the inbox's growing delays and failing-time limit. Implement
`IRetryPolicy<TTommand>.AfterFailure` when the decision depends on the tommand, its failed-try count, the elapsed
failing time or whether it timed out. Return `ITommandRetryDecision.RetryAfter(delay)` or
`ITommandRetryDecision.GiveUp`. During a delay the original tommand remains in its receiver's inbox and holds
no registration place.

A tommand the endpoint can't deserialize is marked failed at its first try, with an empty result: no try can mend
that, and neither the policy nor `OnGivingUp` can be asked, as both take the tommand. Under `RetryPolicy.RetryForever`
it is tried again after the growing delays, for a deployment of the endpoint that can read it.

Both the policy and `OnGivingUp` run outside a transaction. Keep them repeatable and side-effect free. A crash
can require evaluating an uncommitted decision again. A try cut short by an endpoint stop leaves the failed-try
count and retry budget intact. The successor starts its own full execution interval.

A terminally failed at-least-once tommand remains visible in endpoint administration with `Retry` absent. To
resume an operation, record the decision in the domain and send a fresh tommand with its own identity.
[Administering endpoints](administration.md)
