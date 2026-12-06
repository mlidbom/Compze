using System.Diagnostics;

namespace Compze.Internals.Logging._private;

///<summary>The backend <see cref="ILogBackend.Console"/> returns: writes each <see cref="LogLine"/> to <see cref="Console.Out"/> as rendered text.</summary>
sealed class ConsoleLogBackend : ILogBackend
{
   internal static readonly ConsoleLogBackend Instance = new();
   ConsoleLogBackend() {}

   public void Write(LogLine line) => Console.WriteLine(Rendered(line));

   ///<remarks>An error with an exception gets the multi-line layout of <see cref="ExceptionMessageBuilder"/>; every other line is one line of text, with any exception appended.</remarks>
   static string Rendered(LogLine line) =>
      line is { Level: LogLevel.Error, Exception: {} exception }
         ? ExceptionMessageBuilder.BuildExceptionLogMessage(exception, line.SourceType, line.CallerMember, line.RenderedMessage()) + ActivitySuffix()
         : $"{DateTime.Now:HH:mm:ss.fff} {LevelCode(line.Level)} {LogSourceFormatter.Format(line.SourceType.Name, line.CallerMember)} ### {line.RenderedMessage()}{ActivitySuffix()}{ExceptionSuffix(line.Exception)}";

   static string LevelCode(LogLevel level) => level switch
   {
      LogLevel.Trace    => "TRC",
      LogLevel.Debug    => "DBG",
      LogLevel.Info     => "INF",
      LogLevel.Warning  => "WRN",
      LogLevel.Error    => "ERR",
      LogLevel.Critical => "CRT",
      _                 => throw new ArgumentOutOfRangeException(nameof(level), level, "Not a LogLevel member.")
   };

   ///<summary>Renders the ambient <see cref="Activity.Current"/> as a " {Activity=Name}" suffix so the activity is visible in console output (Serilog renders it through the output template instead).</summary>
   static string ActivitySuffix() => Activity.Current is {} activity ? $" {{Activity={activity.OperationName}}}" : "";

   static string ExceptionSuffix(Exception? exception) => exception is null ? "" : $", \n: Exception: {exception}";
}
