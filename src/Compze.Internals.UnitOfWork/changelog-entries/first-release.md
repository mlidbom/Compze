- **The first release: what Compze's frameworks need of Compze.UnitOfWork to take part in units of work that they didn't
  begin,** which Compze.Tessaging and Compze.Teventive used to reach through Compze.UnitOfWork's internals:
  `IUnitOfWorkResolver.ThatBegan`, `IUnitOfWorkResolver.InTheAmbientTransaction`, `UnitOfWorkId.OfTheAmbientTransaction`
  and `UnitOfWorkId.TryReportAfterCommit`, in the namespace `Compze.Internals.UnitOfWork`.
