using System.Threading.Channels;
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
/// database, and which sends the archive the receipts to file. Its container's clock is the one it is given.</summary>
sealed class Clerk(int version, TimeProvider clock) : ExactlyOnceEndpointDeclaration<Clerk>, IEndpointIdentity
{
   readonly int _version = version;
   readonly TimeProvider _clock = clock;

   public static string Name => nameof(Clerk);
   public static EndpointId Id { get; } = new(Guid.Parse("3f0d6c2e-8a14-4b7e-9c51-0e2d7a6b4f13"));

   protected override void RegisterComponents(IComponentRegistrar registrar) =>
      registrar.MemoryImageStateStore(store => (_version == 0 ? store.Taggregate(dependencies => new ReceiptBookAsOfVersion0(dependencies))
                                                                : store.Taggregate(dependencies => new ReceiptBook(dependencies)))
                                                  .StoreInDomainDatabase());

   protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
}

///<summary>The application's archive: an exactly-once endpoint that files the receipts of the <see cref="FileReceipt"/>s it is sent and of<br/>
/// the <see cref="IReceiptTevent"/>s published. Its build of version 0 fails every handling attempt and retries indefinitely, in no order, so that every<br/>
/// tessage it is sent waits in its inbox. Its build of version 1 files each receipt.</summary>
sealed class Archive(int version) : ExactlyOnceEndpointDeclaration<Archive>, IEndpointIdentity
{
   readonly int _version = version;
   readonly Channel<Receipt> _filed = Channel.CreateUnbounded<Receipt>();
   readonly Channel<Type> _failedHandlingAttempts = Channel.CreateUnbounded<Type>();

   public static string Name => nameof(Archive);
   public static EndpointId Id { get; } = new(Guid.Parse("b7a41e93-2c6d-4f08-a5e7-91d3c0b8f624"));

   protected override RetryPolicy RetryPolicy => RetryPolicy.RetryForever;

   ///<summary>The next receipt the build of version 1 files.</summary>
   internal Task<Receipt> ReadNextFiledReceiptAsync() => _filed.Reader.ReadAsync().AsTask().WaitAsync(MigrationTestApplication.HandlingTimeout);

   ///<summary>Waits until the build of version 0 has recorded a failed handling attempt for each type in <paramref name="tessageTypes"/>: once it has, each of<br/>
   /// them waits in the archive's inbox.</summary>
   internal async Task AwaitFailedHandlingAttemptsAsync(params Type[] tessageTypes)
   {
      var remainingTessageTypes = tessageTypes.ToHashSet();
      while(remainingTessageTypes.Count > 0) remainingTessageTypes.Remove(await _failedHandlingAttempts.Reader.ReadAsync().AsTask().WaitAsync(MigrationTestApplication.HandlingTimeout));
   }

   protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle)
   {
      if(_version == 0) handle.ForTommand((FileReceiptAsOfVersion0 it, IUnitOfWorkResolver _) => FailHandlingAttempt(it), HandlingOrder.Unordered);
      else handle.ForTommand((FileReceipt it, IUnitOfWorkResolver _) => File(it.Receipt));
   }

   protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle)
   {
      if(_version == 0) handle.ForTevent((IReceiptTevent it, IUnitOfWorkResolver _) => FailHandlingAttempt(it), HandlingOrder.Unordered);
      else handle.ForTevent((IReceiptTevent it, IUnitOfWorkResolver _) => File(((ReceiptFiled)it).Receipt));
   }

   void File(Receipt receipt) => Transaction.Current!.OnCommittedSuccessfully(() => _filed.Writer.TryWrite(receipt));

   void FailHandlingAttempt(object tessage)
   {
      _failedHandlingAttempts.Writer.TryWrite(tessage.GetType());
      throw new InvalidOperationException("The archive's build of version 0 fails every handling attempt.");
   }
}

///<summary>The environment of the application's endpoints: the current test's transport, discovery through <paramref name="registry"/>, and<br/>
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

static class MigrationTestApplication
{
   ///<summary>How long a specification waits for an endpoint to do what it is waiting for.</summary>
   internal static readonly TimeSpan HandlingTimeout = TimeSpan.FromSeconds(30);
}
