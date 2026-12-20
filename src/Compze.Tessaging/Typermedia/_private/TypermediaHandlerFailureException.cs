namespace Compze.Tessaging.Typermedia._private;

///<summary>A failure in the handler or in preparing its result. For a tommand it leaves the unit of work before commit.<br/>
/// A failure during rollback or commit supersedes it and leaves the outcome unknown.</summary>
sealed class TypermediaHandlerFailureException(Exception cause, bool isRetryable) : Exception(cause.Message, cause)
{
   internal bool IsRetryable { get; } = isRetryable;
}
