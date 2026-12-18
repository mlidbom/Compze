namespace Compze.DependencyInjection._private;

interface IScopeOfASynchronousRun
{
   void SealForSynchronousDisposal(string asynchronousRunner);
   void EndSynchronousRun();
}
