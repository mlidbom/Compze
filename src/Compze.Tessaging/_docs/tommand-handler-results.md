# Tommand handler results

A `TommandHandlerResult` holds the tessages a successful nontransactional handler, or its terminal failure
callback, returns for the inbox to dispatch. Supply any number of bare exactly-once tevents and at-least-once
tommands, including exactly-once tommands, in the order to issue them. An empty result completes the original
tommand without sending anything.

The inbox publishes the tevents and sends the tommands through the ordinary scoped publisher and sender in one
short transaction. That transaction also marks the original tommand succeeded or terminally failed. A local
participation handler therefore takes part in the same commit, and every remote output takes its normal place
in its bound receiver's stream. If an output fails before commit, earlier outputs roll back as well.
[Delivery guarantees](delivery-guarantees.md)

A result exists in the worker's memory until it commits. If the worker dies in that interval, the outside step
can run again. A committed result survives a lost acknowledgement and restarts. Records the step committed
separately through `ITommandHandlingAttempt.RecordAtOnce` also survive.
[Tommand handling attempts](tommand-handling-attempts.md)
