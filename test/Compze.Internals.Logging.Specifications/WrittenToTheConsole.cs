namespace Compze.Internals.Logging.Specifications;

///<summary>What was written to standard output and to standard error while an action ran: each is redirected for its duration.</summary>
///<remarks>
/// The redirection is the whole process's, which is one reason this assembly runs its specifications one at a time
/// (see <c>SpecificationsShareTheProcessWideLogBackend.cs</c>).
///</remarks>
sealed class WrittenToTheConsole
{
   WrittenToTheConsole(string standardOutput, string standardError)
   {
      StandardOutput = standardOutput;
      StandardError = standardError;
   }

   public string StandardOutput { get; }
   public string StandardError { get; }

   public static WrittenToTheConsole While(Action action)
   {
      using var standardOutput = new StringWriter();
      using var standardError = new StringWriter();
      var originalStandardOutput = Console.Out;
      var originalStandardError = Console.Error;
      Console.SetOut(standardOutput);
      Console.SetError(standardError);
      try
      {
         action();
      }
      finally
      {
         Console.SetOut(originalStandardOutput);
         Console.SetError(originalStandardError);
      }
      return new WrittenToTheConsole(standardOutput.ToString(), standardError.ToString());
   }
}
