using Compze.Hosting.SameMachine;
using Compze.Tests.Infrastructure.FileSystem;

namespace Compze.Tests.Infrastructure.Endpoints;

///<summary>A real <see cref="InterprocessEndpointRegistry"/> isolated from every other test, in a <see cref="TemporaryDirectory"/> of its own.<br/>
/// Disposing it disposes the registry and deletes the directory, with the registry's files.</summary>
public sealed class TemporaryEndpointRegistry : IDisposable
{
   readonly TemporaryDirectory _temporaryDirectory = new();

   public TemporaryEndpointRegistry() => Registry = InterprocessEndpointRegistry.OpenOrCreate(_temporaryDirectory.Directory.Name, _temporaryDirectory.Directory);

   public InterprocessEndpointRegistry Registry { get; }

   public void Dispose()
   {
      Registry.Dispose();
      _temporaryDirectory.Dispose();
   }
}
