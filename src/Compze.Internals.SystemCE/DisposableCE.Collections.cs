namespace Compze.Internals.SystemCE;

public static class DisposableCECollections
{
   ///<summary>Disposes each of <paramref name="disposables"/>, in order, each whatever the ones before it threw, then throws their failures,<br/>
   /// if any: a single failure as itself, and several as one <see cref="AggregateException"/> holding each, in the order they were thrown.</summary>
   public static void DisposeAll(this IEnumerable<IDisposable> disposables) =>
      FailureGatherer.RunEach("Disposing several of the items failed.", disposables.Select(disposable => (Action)disposable.Dispose));
}
