using System.Transactions;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.SameMachine;
using Compze.Internals.TransactionsBX;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Teventive.MemoryImageStateStore;
using Compze.UnitOfWork;

namespace Compze.SerializedDataMigrations.Specifications.TestInfrastructure;

///<summary>The application's clerk: an exactly-once endpoint whose memory image state store persists the build's receipt book in the domain<br/>
/// database, and which subscribes to the <see cref="IReceiptTevent"/>s it publishes itself. Its container's clock is the one it is given.</summary>
sealed class Clerk(int version, TimeProvider clock) : ExactlyOnceEndpointDeclaration<Clerk>, IEndpointIdentity
{
   readonly int _version = version;
   readonly TimeProvider _clock = clock;
   readonly TaskCompletionSource<Receipt> _filed = new(TaskCreationOptions.RunContinuationsAsynchronously);

   public static string Name => nameof(Clerk);
   public static EndpointId Id { get; } = new(Guid.Parse("3f0d6c2e-8a14-4b7e-9c51-0e2d7a6b4f13"));

   ///<summary>The receipt of the first <see cref="ReceiptFiled"/> the build of version 1 handles.</summary>
   internal Task<Receipt> GetFiledReceiptAsync() => _filed.Task.WaitAsync(TimeSpan.FromSeconds(30));

   protected override void RegisterComponents(IComponentRegistrar registrar) =>
      registrar.MemoryImageStateStore(store => (_version == 0 ? store.Taggregate(dependencies => new ReceiptBookAsOfVersion0(dependencies))
                                                                : store.Taggregate(dependencies => new ReceiptBook(dependencies)))
                                                  .StoreInDomainDatabase());

   protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));

   protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
      handle.ForTevent((IReceiptTevent it, IUnitOfWorkResolver _) => Transaction.Current!.OnCommittedSuccessfully(() => _filed.TrySetResult(((ReceiptFiled)it).Receipt)));
}

///<summary>The environment of the application's endpoint: the current test's transport, discovery through <paramref name="registry"/>, and<br/>
/// the domain database the application's containers share, with the SQL layers of the inbox, the outbox and the memory image state store.</summary>
sealed class ApplicationEnvironment(InterprocessEndpointRegistry registry) : IEndpointEnvironment
{
   readonly InterprocessEndpointRegistry _registry = registry;

   public void Configure(EndpointBuilder builder)
   {
      builder.ConfigureTransport(registrar => registrar.RegisterMatrixEndpointTransport());
      builder.ParticipateIn(_registry);
   }

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
      builder.ConfigurePersistence(registrar => ApplicationDomainDatabase.ConfigureDomainDatabase(registrar).ConfigureTessagingSqlLayer().ConfigureMemoryImageSqlLayer());
}
