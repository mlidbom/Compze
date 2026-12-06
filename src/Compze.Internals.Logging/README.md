# Compze.Internals.Logging

Lightweight logging abstractions for [Compze](https://github.com/mlidbom/Compze).

## Usage

Code logs through an `ILogger`, made for the type that logs:

```csharp
static readonly ILogger Log = CompzeLogger.For<OrderProcessor>();
Log.Info($"Processed order {orderId}");
```

Where the lines go is the process's `CompzeLogger.Backend`: standard error unless the host assigns another, such as
`ILogBackend.StandardOutput`, or `SerilogLogBackend.Global` from [Compze.Internals.Logging.Serilog](https://www.nuget.org/packages/Compze.Internals.Logging.Serilog).
Standard error keeps them out of a program's result on standard output, such as the JSON a script reads.
Loggers look the backend up for each line they write, so a logger made before the host assigns it still writes to it.

## License

Apache-2.0
