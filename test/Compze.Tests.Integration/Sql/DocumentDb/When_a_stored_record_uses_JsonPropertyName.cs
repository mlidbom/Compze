using System.Text.Json.Serialization;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tests.Integration.Sql.DocumentDb.DocumentStoredByEitherSerializer;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_a_stored_record_uses_JsonPropertyName
{
   internal sealed record Account([property: JsonPropertyName("emailAddress")] string AccountLabel);

   [PCTSerializer] public void the_constructor_bound_member_round_trips_through_the_document_db()
   {
      using var root = Root();
      using var documents = Documents(root, PCTSerializerAttribute.Serializer);
      var key = Guid.NewGuid();
      var account = new Account("ada@example.org");
      documents.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(key, account));
      documents.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<Account>(key)).Must().Be(account);
   }
}
