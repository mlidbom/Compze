using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Sql.DocumentDb;
using Compze.TypeIdentifiers;
using static Compze.Must.MustActions;
using static Compze.Tests.Integration.Serialization.RunTapi;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Serialization;

public class When_a_stored_document_has_an_unknown_member
{
   [PCT] public void the_same_run_the_older_client_can_read_in_a_result_is_rejected_by_the_document_store()
   {
      var key = Guid.NewGuid();
      using var root = DocumentRoundTrip.CreateRootContainer();
      using(var writer = DocumentRoundTrip.CreateDocumentDbContainer(root))
      {
         BuildWithNewerTapi(writer.RootResolver.Resolve<ITypeMap>);
         writer.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(key, new Newer.Run(17, "Ada")));
      }

      using var reader = DocumentRoundTrip.CreateDocumentDbContainer(root);
      Invoking(() => reader.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<Older.Run>(key)))
        .Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Worker")]""");
   }
}
