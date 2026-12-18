namespace Compze.DependencyInjection._private;

///<summary>A scope the synchronous runner can check before attempting disposal. The caller never sees this scope,<br/>
/// so the remedy is to choose the asynchronous runner from the start.</summary>
interface IScopeOfASynchronousRun
{
   Type? ComponentRequiringAsyncDisposal { get; }
}
