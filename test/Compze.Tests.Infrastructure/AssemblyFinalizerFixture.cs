namespace Compze.Tests.Infrastructure;

///<summary>An xUnit assembly fixture whose disposal, at the end of a test assembly's run, has the garbage collector collect everything the<br/>
/// tests dropped and run its finalizers. A test assembly declares it with<br/>
/// <c>[assembly: AssemblyFixture(typeof(AssemblyFinalizerFixture))]</c>.</summary>
///<remarks>A finalizer that reports what a test left undisposed, such as DbPool's for a pool never disposed, runs only once a collection finds<br/>
/// the object, and .NET runs no finalizers as a process exits: a run that ended before a collection found it would miss that failure.</remarks>
public sealed class AssemblyFinalizerFixture : IDisposable
{
   public void Dispose()
   {
      GC.Collect();
      GC.WaitForPendingFinalizers();
   }
}
