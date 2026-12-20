using Compze.Internals.SystemBX.ReflectionBX;

namespace Compze.Tessaging.Administration;

///<summary>What an attempt to handle a tessage failed with: the exception's type, message and stack trace, as text.</summary>
public sealed class HandlingFailure
{
   ///<summary>What <paramref name="exception"/> is as text, as the inbox records a failed handling attempt.</summary>
   internal static HandlingFailure FromException(Exception exception) => new(exception.GetType().GetFullNameCompilable(), exception.Message, exception.StackTrace ?? string.Empty);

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
