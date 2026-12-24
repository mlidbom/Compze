using System.IO.Pipes;
using System.Runtime.Versioning;
using System.Security.Principal;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.Hosting;
using Xunit;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle.FatalFailures;

///<summary>An endpoint listening on a named pipe may open no more listening instances of its pipe: another program of the same<br/>
/// user has taken that right from the user, as the pipe's access control lets it. Then a client connects. The endpoint replaces<br/>
/// each listening instance that accepts a connection with a new one, which it now fails to open. An endpoint that can accept<br/>
/// no connection is broken, so that failure is a fatal failure (<see cref="IEndpoint.Stopped"/>): the endpoint stops at once,<br/>
/// and its host sees what stopped it.</summary>
///<remarks>Only on Windows, where a pipe has access control of its own.</remarks>
public class When_an_endpoint_may_open_no_more_listening_instances_of_its_pipe : UniversalTestBase
{
   static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(30);

   readonly IEndpointHost _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), MatrixBestEffortEnvironment.WithoutTopology());
   readonly BestEffortEndpoint _endpoint;
   NamedPipeClientStream? _client;

   public When_an_endpoint_may_open_no_more_listening_instances_of_its_pipe() => _endpoint = _host.RegisterEndpoint(new ListeningEndpoint());

   class ListeningEndpoint : BestEffortEndpointDeclaration<ListeningEndpoint>, IEndpointIdentity
   {
      public static string Name => "ListeningEndpoint";
      public static EndpointId Id { get; } = new(Guid.Parse("0DAA530A-5285-4373-A34C-6047F22DA461"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   [SupportedOSPlatformGuard("windows")]
   static bool HasPipeAccessControl => TestEnv.Transport == MatrixTransport.NamedPipes && OperatingSystem.IsWindows();

   static void RequirePipeAccessControl() => Assert.SkipUnless(HasPipeAccessControl, "Only a named pipe on Windows has access control of its own.");

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await _host.StartAsync();
      if(!HasPipeAccessControl) return;

      var pipeName = _endpoint.Address!.Uri.AbsolutePath.Trim('/');
      RestrictPipeToReadWrite(pipeName);
      _client = ConnectReadWriteClient(pipeName);
      await _host.Stopped.AwaitCompletionWithinAsync(StopTimeout);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_client != null) await _client.DisposeAsync();
      await _host.DisposeAsync();
      await base.DisposeAsyncInternal();
   }

   [PCT] public void the_endpoint_is_no_longer_running()
   {
      RequirePipeAccessControl();
      _endpoint.IsRunning.Must().BeFalse();
   }

   [PCT] public void its_Stopped_task_has_faulted()
   {
      RequirePipeAccessControl();
      _endpoint.Stopped.Status.Must().Be(TaskStatus.Faulted);
   }

   [PCT] public void the_fault_holds_the_failure_to_open_a_listening_instance()
   {
      RequirePipeAccessControl();
      GetStopFailures(_endpoint).Must().Satisfy(failures => failures.Any(failure => failure is UnauthorizedAccessException));
   }

   [PCT] public void the_hosts_Stopped_task_has_faulted()
   {
      RequirePipeAccessControl();
      _host.Stopped.Status.Must().Be(TaskStatus.Faulted);
   }

   ///<summary>Sets the access control of the pipe named <paramref name="pipeName"/> so that its user may read and write it, and<br/>
   /// nothing else, such as open a new instance of it. The access control is the pipe's, shared by all its instances, so the<br/>
   /// program sets it through an instance of its own, which a program of the same user may open.</summary>
   [SupportedOSPlatform("windows")]
   static void RestrictPipeToReadWrite(string pipeName)
   {
      using var additionalPipeInstance = NamedPipeServerStreamAcl.Create(pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous,
                                                                           inBufferSize: 0, outBufferSize: 0, pipeSecurity: null, HandleInheritability.None, PipeAccessRights.ChangePermissions);
      var readWriteAccess = new PipeSecurity();
      readWriteAccess.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User!, PipeAccessRights.ReadWrite | PipeAccessRights.Synchronize, System.Security.AccessControl.AccessControlType.Allow));
      additionalPipeInstance.SetAccessControl(readWriteAccess);
   }

   ///<summary>Connects a client to the pipe named <paramref name="pipeName"/> requesting only read and write access to it, which its access<br/>
   /// control still lets the user do. Only the endpoint's own instances are there to connect to.</summary>
   [SupportedOSPlatform("windows")]
   static NamedPipeClientStream ConnectReadWriteClient(string pipeName)
   {
      var client = new NamedPipeClientStream(".", pipeName, PipeAccessRights.ReadData | PipeAccessRights.WriteData, PipeOptions.None, TokenImpersonationLevel.None, HandleInheritability.None);
      client.Connect(StopTimeout);
      return client;
   }

   ///<summary>What <paramref name="endpoint"/>'s <see cref="IEndpoint.Stopped"/> faulted with, inner exceptions included: none unless it<br/>
   /// faulted.</summary>
   static IReadOnlyList<Exception> GetStopFailures(IEndpoint endpoint) =>
      [..endpoint.Stopped.Exception?.Flatten().InnerExceptions.SelectMany(GetExceptionChain) ?? []];

   static IEnumerable<Exception> GetExceptionChain(Exception exception)
   {
      for(var current = exception; current != null; current = current.InnerException) yield return current;
   }
}
