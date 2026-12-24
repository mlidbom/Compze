using Compze.DbPool;
using Compze.DocumentDb;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using JetBrains.Annotations;
using Compze.UnitOfWork;

namespace Compze.Tests.Common.Sql.DocumentDb;

public abstract class DocumentDbTestsBase : UniversalTestBase
{
   protected DocumentDbTestsBase() : this(CommitDurability.Fastest) {}

   ///<param name="durability">Whether a commit to the document db's database returns before or after the server has it on disk: a performance<br/>
   /// test asks for <see cref="PerformanceTestDatabases.CommitDurability"/>.</param>
   protected DocumentDbTestsBase(CommitDurability durability) =>
      Container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireCommonTestTypeMappings(),
                                                            selectDbPool: registrar => registrar.RegisterMatrixDbPoolIfNeeded(durability: durability));

   protected IDependencyInjectionContainer Container { get; }

   protected override async Task DisposeAsyncInternal() => await Container.StopEngineAndDisposeAsync();


   protected void UseInTransactionalScope([InstantHandle] Action<IDocumentDbReader, IDocumentDbUpdater> useSession) =>
      Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => useSession(unitOfWork.DocumentDbReader(), unitOfWork.DocumentDbUpdater()));

   protected void UseInScope([InstantHandle] Action<IDocumentDbReader> useSession) => Container.ScopeFactory.ExecuteInIsolatedScope(scope => useSession(scope.DocumentDbReader()));
}
