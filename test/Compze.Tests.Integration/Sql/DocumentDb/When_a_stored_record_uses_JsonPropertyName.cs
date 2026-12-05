using System.Text.Json.Serialization;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Tests.Integration.Sql.DocumentDb.DocumentRoundTrip;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_a_stored_record_uses_JsonPropertyName
{
   internal sealed record Account([property: JsonPropertyName("emailAddress")] string AccountLabel);

   [PCT] public void the_constructor_bound_member_reads_back() =>
      StoreAndRead(new Account("ada@example.org"), read => read.AccountLabel.Must().Be("ada@example.org"));
}
