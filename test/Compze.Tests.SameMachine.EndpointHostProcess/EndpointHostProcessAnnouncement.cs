using System.IO.Pipes;
using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

///<summary>Holds the child endpoint's address out of the real <see cref="InterprocessEndpointRegistry"/> until the specification<br/>
/// starts its exactly-once send. Connecting the pipe tells the specification that the child has finished starting its listener and database.</summary>
public sealed class EndpointHostProcessAnnouncement : IEndpointAddressAnnouncer
{
   readonly InterprocessEndpointRegistry _registry;
   readonly DirectoryInfo _workDirectory;

   internal EndpointHostProcessAnnouncement(InterprocessEndpointRegistry registry, DirectoryInfo workDirectory)
   {
      _registry = registry;
      _workDirectory = workDirectory;
   }

   ///<summary>The specification accepts the child's connection here and writes one byte when it may announce its address.</summary>
   public static NamedPipeServerStream OpenPermissionPipe(DirectoryInfo workDirectory) =>
      new(PipeName(workDirectory), PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

   static string PipeName(DirectoryInfo workDirectory) => $"{workDirectory.Name}-announce";

   public void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address)
   {
      using var permission = new NamedPipeClientStream(".", PipeName(_workDirectory), PipeDirection.In);
      permission.Connect((int)TimeSpan.FromMinutes(1).TotalMilliseconds);
      if(permission.ReadByte() == -1) throw new EndOfStreamException("The specification closed the announcement pipe before starting its send.");
      _registry.AnnounceEndpointAddress(endpointId, address);
   }

   public void RetractEndpointAddress(EndpointId endpointId) => _registry.RetractEndpointAddress(endpointId);
}
