using System.Globalization;
using Compze.Internals.Logging;
using Compze.Internals.Logging.Serilog;
using Compze.Internals.SystemCE;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Exceptions;

namespace Compze.Tests.Infrastructure;

/// <summary>
/// Common test fixture setup/teardown logic
/// </summary>
public static class TestFixtureHelper
{
   internal static void SetupSerilog(ILogEventEnricher? testEnricher, ILogEventSink? testOutputSink = null)
   {
      var config = new LoggerConfiguration()
                  .Enrich.WithMachineName()
                  .Enrich.WithExceptionDetails();

      if(testEnricher != null)
         config = config.Enrich.With(testEnricher);

      config.Enrich.With(new ShortSourceContextEnricher());

      var loggerConfig = config.MinimumLevel.Debug();

      if(!CompzeEnvironment.IsGithubAction)
      {
         //Every line to standard error: dotnet test keeps nothing of a test process's standard output, and its standard error
         //in the TRX file, which C-Test shows when the test process crashes.
         loggerConfig = loggerConfig.WriteTo.Seq("http://192.168.0.11:5341", formatProvider: CultureInfo.InvariantCulture)
                                    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture, standardErrorFromLevel: LogEventLevel.Verbose);
      }

      if(testOutputSink != null)
         loggerConfig = loggerConfig.WriteTo.Sink(testOutputSink);

      Log.Logger = loggerConfig.CreateLogger();

      CompzeLogger.LogLevel = CompzeEnvironment.IsGithubAction ? LogLevel.Debug : LogLevel.Warning;
      CompzeLogger.Backend = SerilogLogBackend.Global;
   }

   class ShortSourceContextEnricher : ILogEventEnricher
   {
      public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
      {
         if (logEvent.Properties.TryGetValue("SourceContext", out var sourceContext))
         {
            var fullName = sourceContext.ToString().Trim('"');
            var shortName = fullName.Substring(fullName.LastIndexOf('.', StringComparison.Ordinal) + 1);

            var callerMember = "";
            if (logEvent.Properties.TryGetValue("CallerMember", out var callerProp))
               callerMember = callerProp.ToString().Trim('"');

            var logSource = LogSourceFormatter.Format(shortName, callerMember);
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("LogSource", logSource));
         }
      }
   }
}
