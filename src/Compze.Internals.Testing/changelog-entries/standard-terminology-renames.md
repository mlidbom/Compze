- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `TestEnv.PerformanceTestsAssertTheirTimings` → `TestEnv.PerformanceTimingAssertionsEnabled`
  - the parameter `maxTries` of `TimeAsserter.Execute`, `ExecuteThreaded`, `ExecuteThreadedLowOverhead` and
    `ExecuteAsync` → `maxAttempts`
