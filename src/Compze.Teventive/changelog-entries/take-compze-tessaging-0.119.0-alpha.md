- **Requires Compze.Tessaging.Abstractions 0.119.0-alpha (was 0.118.0-alpha).** Nothing else changed in this package.
- **Compze.Tessaging 0.119.0-alpha has a breaking change that the compiler doesn't point out:** a tuery or typermedia
  tommand whose endpoint is known but down throws the new `HandlerUnavailableException`, where it threw a
  `NoHandlerForTypermediaTypeException`. If your code catches `NoHandlerForTypermediaTypeException` because an endpoint
  can be down, catch `HandlerUnavailableException` too. You need both, since a caller that has never discovered the
  endpoint still gets the first. Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) has the details.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it
  uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions, Compze.Tessaging.MicrosoftSql,
  Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing, Compze.Hosting and
  Compze.Hosting.Testing.
