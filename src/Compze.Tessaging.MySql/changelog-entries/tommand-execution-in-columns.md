- **Breaking for stored data: the ownership of an endpoint's tommand runner is stored in typed columns.** The table
  `«endpoint»_TommandRunner`, which stored it as JSON in one column, is replaced by `«endpoint»_TommandRunnerOwnership`,
  which this version creates. Compze converts nothing: stop the endpoint cleanly, then drop `«endpoint»_TommandRunner`.
  The new table gets a fresh row. Only an endpoint with handlers for at-least-once tommands has a row in either table.
