- Disposing a running engine while a prepared write commits could leave its SQL connection open. For a transaction
  begun by a Compze unit of work, the engine now lets cleanup finish before reporting the committed tevent that
  observers can no longer receive. Applications must still call `ILocalTessagingEngine.StopAsync` before disposal.
