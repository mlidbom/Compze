using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Sql.DocumentDb;
using Compze.TypeIdentifiers;
using static Compze.Must.MustActions;
using static Compze.Tests.Integration.Serialization.RunDocument;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Serialization;

public class When_a_stored_document_has_an_unknown_member
{
   [PCT] public void the_older_deployment_cannot_read_a_run_the_newer_one_stored_with_a_member_it_lacks()
   {
      var key = Guid.NewGuid();
      using var root = DocumentRoundTrip.CreateRootContainer();
      using(var writer = DocumentRoundTrip.CreateDocumentDbContainer(root))
      {
         BuildWithNewerType(writer.RootResolver.Resolve<ITypeMap>);
         writer.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(key, new Newer.Run(17, "Ada")));
      }

      using var reader = DocumentRoundTrip.CreateDocumentDbContainer(root);
      Invoking(() => reader.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<Older.Run>(key)))
        .Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Worker")]""");
   }
}
