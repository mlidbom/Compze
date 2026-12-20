namespace Compze.Tessaging.Engine._private;

///<summary>Whether the container has created its <see cref="LocalTessagingEngine"/>, which must stop before the container is disposed:<br/>
/// for the cleanup of an endpoint whose build failed, which can't resolve the engine to stop it without creating it, and whose<br/>
/// failure may be the engine's composition itself.</summary>
sealed class ContainerEngineAccessor
{
   LocalTessagingEngine? _created;

   ///<summary>The engine, once the container has created it; null until then.</summary>
   internal LocalTessagingEngine? EngineOrNull => Volatile.Read(ref _created);

   internal void SetEngine(LocalTessagingEngine engine) => Volatile.Write(ref _created, engine);
}
