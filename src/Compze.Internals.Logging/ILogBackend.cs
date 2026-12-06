using Compze.Internals.Logging._private;

namespace Compze.Internals.Logging;

///<summary>
/// Where Compze's loggers send the lines they log: standard error, standard output, Serilog, or a backend of your own.<br/>
/// A process has one backend at a time, chosen by assigning <see cref="CompzeLogger.Backend"/>.
///</summary>
///<remarks>
/// A logger looks up <see cref="CompzeLogger.Backend"/> each time it writes a line, so it makes no difference when the logger
/// was made: one made before the host chose its backend writes to that backend once it is chosen.<br/>
/// Only lines at a level the logger has enabled, and logged outside <see cref="CompzeLogger.SuppressLoggingWhileRunningAsync"/>,
/// reach a backend.
///</remarks>
public interface ILogBackend
{
   ///<summary>
   /// Writes <paramref name="line"/>.<br/>
   /// Called on whichever thread logged the line, so an implementation must be safe to call from several threads at once.
   ///</summary>
   void Write(LogLine line);

   ///<summary>
   /// Writes each line to standard error, <see cref="System.Console.Error"/>, as one line of text: time, level, the type and
   /// member that logged it, and the message with its <see cref="LogLine.TemplateValues"/> filled in.<br/>
   /// The <see cref="CompzeLogger.Backend"/> until the host assigns another.
   ///</summary>
   ///<remarks>
   /// Log lines are a program's diagnostics, and standard error is where those go: a program's standard output is its result,
   /// such as the JSON a script reads from it, which log lines written there would corrupt.
   ///</remarks>
   static ILogBackend StandardError => ConsoleLogBackend.StandardError;

   ///<summary>
   /// Writes each line to standard output, <see cref="System.Console.Out"/>, as <see cref="StandardError"/> writes it to
   /// standard error.<br/>
   /// For a program whose standard output is a log itself, such as a report of what happened, line by line, that Compze's
   /// lines belong in.
   ///</summary>
   static ILogBackend StandardOutput => ConsoleLogBackend.StandardOutput;
}
