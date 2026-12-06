using System.IO.Pipes;
using Compze.Hosting.SameMachine;
using Compze.Internals.SystemCE;
using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

///<summary>Coordinates the exactly-once child process's publication in the shared <see cref="InterprocessEndpointRegistry"/>.<br/>
/// Connecting the pipe tells the specification that the child has started its endpoint and can publish its listening address.</summary>
public static class EndpointHostProcessAnnouncement
{
   ///<summary>The specification accepts the child's connection here and writes one byte when it may announce its address.</summary>
   public static NamedPipeServerStream OpenPermissionPipe(DirectoryInfo workDirectory) =>
      new(PipeName(workDirectory), PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

   static string PipeName(DirectoryInfo workDirectory) => $"{workDirectory.Name}-announce";

   ///<summary>The child publishes <paramref name="address"/> when the specification has started its send. Disposing the result retracts it.</summary>
   internal static async Task<IDisposable> PublishWhenRequestedAsync(InterprocessEndpointRegistry registry, DirectoryInfo workDirectory, EndpointAddress address)
   {
      await using var permission = new NamedPipeClientStream(".", PipeName(workDirectory), PipeDirection.In, PipeOptions.Asynchronous);
      await permission.ConnectAsync((int)TimeSpan.FromMinutes(1).TotalMilliseconds);
      await permission.ReadExactlyAsync(new byte[1]);

      var endpointId = EndpointHostProcessEndpointIdentity.Id;
      registry.AnnounceEndpointAddress(endpointId, address);
      return new Disposable(() => registry.RetractEndpointAddress(endpointId, address));
   }
}
