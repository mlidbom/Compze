using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Compze.DbPool.ServiceClient;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Service.InternalSpecifications.Finding;

///<summary>A pool whose process looks for its DbPool service, for the first time, where none runs: it is told within a few seconds, with<br/>
/// <see cref="DbPoolServiceNotFoundException"/>, whatever a reservation would wait for a database, and the message says what it found.</summary>
public abstract class A_pool_whose_process_finds_no_DbPool_service : UniversalTestBase
{
   ///<summary>How long the first search for the service may take.</summary>
   static readonly TimeSpan PatienceWhileFindingTheService = TimeSpan.FromSeconds(5);

   readonly TheSqlInstance _instance = TheSqlInstance.OfTheEngineTheSpecificationRunsOn();
   IDependencyInjectionContainer? _container;

   protected DbPoolServiceNotFoundException NotFound { get; private set; } = null!;

   protected TimeSpan HowLongItTook { get; private set; }

   ///<summary>What the project's setting <c>CompzeDbPoolService</c> names: where the pool's process looks for the service.</summary>
   protected abstract string WhereThePoolLooks { get; }

   ///<summary>A loopback address the services of the other specifications don't listen on. The process keeps its connection to each address<br/>
   /// it looked for a service at, and a connection that found a service once waits for it as for one that restarts: at 127.0.0.1, a port<br/>
   /// an earlier specification's service had would find that connection.</summary>
   static readonly IPAddress AnAddressNoServiceOfTheSpecificationsListensOn = IPAddress.Parse("127.0.0.2");

   protected override async Task InitializeAsyncInternal()
   {
      TheProjectsDbPoolServiceSetting.PointThePoolsAt(WhereThePoolLooks);
      _container = TestEnv.DIContainer.CreateTestingContainerBuilder()
                          ._mutate(it => _instance.RegisterTheProvider(it.Registrar.DbPool(TimeSpan.FromMinutes(2))))
                          .Build();
      var pool = _container.Resolve<DbPool>();
      var stopwatch = Stopwatch.StartNew();
      NotFound = (await InvokingAsync(() => pool.ConnectionStringForAsync("reserved where no service runs")).Must().ThrowAsync<DbPoolServiceNotFoundException>()).Which;
      HowLongItTook = stopwatch.Elapsed;
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_container != null) await _container.DisposeAsync();
      TheProjectsDbPoolServiceSetting.PutBack();
   }

   [PCT] public void the_message_says_how_to_start_a_service() => NotFound.Message.Must().Contain("compze-dbpool-service run");

   static int APortWhereNothingListens()
   {
      using var listener = new TcpListener(AnAddressNoServiceOfTheSpecificationsListensOn, 0);
      listener.Start();
      return ((IPEndPoint)listener.LocalEndpoint).Port;
   }

   public class at_a_port_where_nothing_listens : A_pool_whose_process_finds_no_DbPool_service
   {
      readonly int _portWhereNothingListens = APortWhereNothingListens();

      protected override string WhereThePoolLooks => $"{AnAddressNoServiceOfTheSpecificationsListensOn}:{_portWhereNothingListens}";

      [PCT] public void it_is_told_that_nothing_listens_there() => NotFound.Message.Must().Contain($"nothing listens at {WhereThePoolLooks}");
      [PCT] public void it_is_told_before_the_search_would_end() => HowLongItTook.Must().BeLessThan(PatienceWhileFindingTheService);
   }

   public class at_a_machine_whose_name_doesnt_resolve : A_pool_whose_process_finds_no_DbPool_service
   {
      ///<summary>The top-level domain <c>.invalid</c> is reserved never to resolve (RFC 2606).</summary>
      protected override string WhereThePoolLooks => "no-dbpool-service-here.invalid:7531";

      [PCT] public void it_is_told_that_the_name_doesnt_resolve() => NotFound.Message.Must().Contain($"the machine at {WhereThePoolLooks}, which the project's setting CompzeDbPoolService names, doesn't resolve");
      [PCT] public void it_is_told_before_the_search_would_end() => HowLongItTook.Must().BeLessThan(PatienceWhileFindingTheService);
   }

   ///<summary>Such as an HTTP server, or a DbPool service older than this client, which speaks another protocol.</summary>
   public class at_a_listener_that_speaks_another_protocol : A_pool_whose_process_finds_no_DbPool_service
   {
      AListenerThatSpeaksAnotherProtocol? _listener;

      protected override string WhereThePoolLooks => $"{AnAddressNoServiceOfTheSpecificationsListensOn}:{_listener._assert().NotNull().Port}";

      protected override async Task InitializeAsyncInternal()
      {
         _listener = new AListenerThatSpeaksAnotherProtocol(AnAddressNoServiceOfTheSpecificationsListensOn);
         await base.InitializeAsyncInternal();
      }

      protected override async Task DisposeAsyncInternal()
      {
         await base.DisposeAsyncInternal();
         if(_listener != null) await _listener.DisposeAsync();
      }

      [PCT] public void it_is_told_that_what_answers_there_is_no_DbPool_service() =>
         NotFound.Message.Must().Contain($"what answers at {WhereThePoolLooks}, which the project's setting CompzeDbPoolService names, answered as no DbPool service of this version");
      [PCT] public void it_is_told_before_the_search_would_end() => HowLongItTook.Must().BeLessThan(PatienceWhileFindingTheService);
   }

   ///<summary>Answers each connection as an HTTP server does a request it can't read: with a 400, whose first bytes no DbPool message starts with.</summary>
   sealed class AListenerThatSpeaksAnotherProtocol : IAsyncDisposable
   {
      readonly TcpListener _listener;
      readonly CancellationTokenSource _stopping = new();
      readonly Task _answering;

      internal AListenerThatSpeaksAnotherProtocol(IPAddress listenOn)
      {
         _listener = new TcpListener(listenOn, 0);
         _listener.Start();
         _answering = Task.Run(AnswerUntilStoppedAsync);
      }

      internal int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

      async Task AnswerUntilStoppedAsync()
      {
         try
         {
            while(true)
            {
               using var connection = await _listener.AcceptSocketAsync(_stopping.Token);
               await connection.SendAsync("HTTP/1.1 400 Bad Request\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), _stopping.Token);
            }
         }
         catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
      }

      public async ValueTask DisposeAsync()
      {
         await _stopping.CancelAsync();
         await _answering;
         _listener.Dispose();
         _stopping.Dispose();
      }
   }
}
