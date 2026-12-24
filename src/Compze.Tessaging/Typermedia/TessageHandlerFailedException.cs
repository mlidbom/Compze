namespace Compze.Tessaging.Typermedia;

///<summary>The serving endpoint's handler failed or its result could not be prepared. <see cref="Exception.Message"/> is one long<br/>
/// text for diagnosis: the address, the kind of call, and the exception that failed the call, with its stack trace.<br/>
/// <see cref="OriginalExceptionMessage"/> and <see cref="OriginalExceptionType"/> give that exception's message and type alone.<br/>
/// A tommand's unit of work rolled back. Effects outside its transaction may remain.</summary>
///<remarks>The original exception is the one the handler threw, or, when the handler returned a result that could not be<br/>
/// serialized, the one that the serialization failed with. When the text of either cannot be encoded as UTF-8, such as when it<br/>
/// has half a surrogate pair, the caller gets the failure of the encoding instead: an <see cref="System.Text.EncoderFallbackException"/><br/>
/// and a message that says so.</remarks>
public sealed class TessageHandlerFailedException : Exception
{
   //review-naming: OriginalExceptionType and OriginalExceptionMessage, for the exception that failed the call, as the serving endpoint
   //   caught it. Not HandlerException…: it can be the serializer's. (handler-failure-type-and-message, 2026-12-24)

   internal TessageHandlerFailedException(string details, string originalExceptionType, string originalExceptionMessage) : base(details)
   {
      OriginalExceptionType = originalExceptionType;
      OriginalExceptionMessage = originalExceptionMessage;
   }

   ///<summary>The full .NET name of the type of the exception that failed the call. For showing and logging only.</summary>
   ///<remarks>Code that makes decisions by it breaks when the exception is renamed. A situation that the caller is to act on belongs<br/>
   /// in the result of the tuery or the tommand.</remarks>
   public string OriginalExceptionType { get; }

   ///<summary>The message of the exception that failed the call, and nothing else. Empty when that exception has none.</summary>
   public string OriginalExceptionMessage { get; }
}
