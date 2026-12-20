- **Breaking for stored data: what Tessaging stores of at-least-once tommands is in typed columns, no longer JSON.**
  Compze converts nothing. Only an endpoint with handlers for at-least-once tommands has rows to convert, and the
  following has to be done before this version runs it:
  - **The ownership of its tommand runner:** the table `«endpoint»_TommandRunner`, which stored it as JSON in one
    column, is replaced by `«endpoint»_TommandRunnerOwnership`, which this version creates. Stop the endpoint cleanly,
    then drop `«endpoint»_TommandRunner`. The new table gets a fresh row.
  - **Each tommand's current attempt:** the table `«endpoint»_TommandAttempts` is gone. The attempt is stored in six
    new nullable columns of `«endpoint»_InboxTessages`: `AttemptNumber`, `AttemptGeneration`, `AttemptPhase`,
    `RetryDueUtc`, `LastFailureUtc` and `LastFailureWasTimeout`, beside the inbox's own columns for the count of
    failures, the failing time and the last exception. Add the six columns to the existing inbox table as this
    version's schema declares them, copy the values of each row of `«endpoint»_TommandAttempts` into its tommand's
    inbox row, and drop `«endpoint»_TommandAttempts`.
