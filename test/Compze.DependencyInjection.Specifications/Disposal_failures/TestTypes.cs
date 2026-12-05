namespace Compze.DependencyInjection.Specifications.Disposal_failures;

interface ISingletonComponent;

interface IScopedComponent;

interface ITransientComponent;

///<summary>A component that writes its name to a disposal log when it is disposed, and then, if it is one that fails to dispose,<br/>
/// throws a <see cref="ComponentFailedToDisposeException"/>.</summary>
sealed class Component : ISingletonComponent, IScopedComponent, ITransientComponent, IDisposable
{
   readonly string _name;
   readonly List<string> _disposalLog;
   readonly bool _failsToDispose;

   Component(string name, List<string> disposalLog, bool failsToDispose)
   {
      _name = name;
      _disposalLog = disposalLog;
      _failsToDispose = failsToDispose;
   }

   internal static Component ThatDisposes(string name, List<string> disposalLog) => new(name, disposalLog, failsToDispose: false);

   internal static Component ThatFailsToDispose(string name, List<string> disposalLog) => new(name, disposalLog, failsToDispose: true);

   public void Dispose()
   {
      _disposalLog.Add(_name);
      if(_failsToDispose) throw new ComponentFailedToDisposeException(_name);
   }
}

sealed class ComponentFailedToDisposeException(string componentName) : Exception($"The {componentName} failed to dispose");
