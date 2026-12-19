namespace Compze.Tessaging.Engine._private;

///<summary>Whether the container has created its <see cref="LocalTessagingEngine"/>, which must stop before the container is disposed:<br/>
/// for the cleanup of an endpoint whose build failed, which can't resolve the engine to stop it without creating it, and whose<br/>
/// failure may be the engine's composition itself.</summary>
sealed class TheEngineOfTheContainer
{
   LocalTessagingEngine? _created;

   ///<summary>The engine, once the container has created it; null until then.</summary>
   internal LocalTessagingEngine? IfCreated => Volatile.Read(ref _created);

   internal void Created(LocalTessagingEngine engine) => Volatile.Write(ref _created, engine);
}
