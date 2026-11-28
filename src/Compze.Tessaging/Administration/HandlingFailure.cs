namespace Compze.Tessaging.Administration;

///<summary>What a try of a tessage's handling failed with: the exception's type, message and stack trace, as text.</summary>
public sealed class HandlingFailure
{
   internal HandlingFailure(string exceptionType, string message, string stackTrace)
   {
      ExceptionType = exceptionType;
      Message = message;
      StackTrace = stackTrace;
   }

   ///<summary>The full name of the exception's type.</summary>
   public string ExceptionType { get; }

   public string Message { get; }
   public string StackTrace { get; }

   public override string ToString() => $"{ExceptionType}: {Message}{Environment.NewLine}{StackTrace}";
}
