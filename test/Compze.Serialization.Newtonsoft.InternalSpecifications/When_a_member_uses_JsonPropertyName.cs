using System.Text.Json.Serialization;
using Compze.Abstractions.Serialization;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Serialization.Newtonsoft.InternalSpecifications;

public class When_a_member_uses_JsonPropertyName : SerializerTest
{
   sealed record Account([property: JsonPropertyName("emailAddress")] string AccountLabel);

   sealed record MixedLabels(string Label)
   {
      [JsonPropertyName("label")] public string Other { get; init; } = "";
   }

   [PCTSerializer] public void JSON_properties_differing_only_in_case_are_refused_if_only_one_supplies_a_constructor_argument() =>
      Invoking(() => DocumentSerializer.Serialize(new MixedLabels("first") { Other = "second" })).Must().Throw<InvalidOperationException>().Which.Message
         .Must().Contain(typeof(MixedLabels).FullName!).Contain("CLR members 'Label' and 'Other'").Contain("JSON properties 'Label' and 'label'");

   [PCTSerializer] public void only_the_declared_JSON_property_is_written() =>
      DocumentSerializer.Serialize(new Account("ada@example.org")).Must().Be("""
          {
            "emailAddress": "ada@example.org"
          }
          """);

   [PCTSerializer] public void the_CLR_spelling_is_refused_as_an_unknown_stored_member() =>
      Invoking(() => DocumentSerializer.Deserialize<Account>("""{ "AccountLabel": "old" }""")).Must().Throw<Exception>()
         .Which.Message.Must().Contain("""[RemovedMembers("AccountLabel")]""");

   [RemovedMembers("AccountLabel")]
   sealed record MigratedAccount([property: JsonPropertyName("emailAddress")] string AccountLabel);

   [PCTSerializer] public void a_removed_stored_spelling_is_skipped_when_it_is_also_the_CLR_spelling() =>
      DocumentSerializer.Deserialize<MigratedAccount>("""{ "emailAddress": "new", "AccountLabel": "old" }""").Must().Be(new MigratedAccount("new"));

   [RemovedMembers("emailAddress")]
   sealed record StillStoredAccount([property: JsonPropertyName("emailAddress")] string AccountLabel);

   [RemovedMembers("ACCOUNTLABEL")]
   sealed record AccountWithRetiredSpelling([property: JsonPropertyName("accountLabel")] string AccountLabel);

   [PCTSerializer] public void a_removed_spelling_that_differs_only_by_case_cannot_overwrite_a_constructor_argument() =>
      DocumentSerializer.Deserialize<AccountWithRetiredSpelling>("""{ "accountLabel": "current", "ACCOUNTLABEL": [1,2] }""")
                        .Must().Be(new AccountWithRetiredSpelling("current"));

   [PCTSerializer] public void declaring_the_current_JSON_spelling_removed_fails_when_building_the_contract() =>
      Invoking(() => DocumentSerializer.Serialize(new StillStoredAccount("new"))).Must().Throw<Exception>()
         .Which.ToString().Must().Contain("emailAddress").Contain("still has a member of that name");

   sealed class Route(string origin, string destination)
   {
      [JsonPropertyName("Destination")] public string Origin { get; } = origin;
      [JsonPropertyName("Origin")] public string Destination { get; } = destination;
      [JsonIgnore] public string Journey { get; } = $"{origin} to {destination}";
   }

   sealed class Labels(string label, string other)
   {
      public string Label { get; } = label;
      [JsonPropertyName("label")] public string Other { get; } = other;
   }

   [PCTSerializer] public void JSON_properties_differing_only_in_case_bind_to_their_respective_CLR_members()
   {
      var labels = new Labels("first", "second");
      var restored = DocumentSerializer.Deserialize<Labels>(DocumentSerializer.Serialize(labels));
      restored.Label.Must().Be("first");
      restored.Other.Must().Be("second");
   }

   [RemovedMembers("ACCOUNTLABEL")]
   sealed class AccountWithPrivateDefaultConstructor
   {
      AccountWithPrivateDefaultConstructor() {}
      public AccountWithPrivateDefaultConstructor(string accountLabel) => AccountLabel = "public constructor: " + accountLabel;
      [JsonPropertyName("accountLabel")] public string AccountLabel { get; private set; } = "";
   }

   [PCTSerializer] public void a_removed_spelling_leaves_the_private_default_constructor_in_use()
   {
      var account = new AccountWithPrivateDefaultConstructor("original");
      var restored = DocumentSerializer.Deserialize<AccountWithPrivateDefaultConstructor>(DocumentSerializer.Serialize(account));
      restored.AccountLabel.Must().Be(account.AccountLabel);
   }

   sealed class Contact(string accountLabel, string? emailAddress)
   {
      [JsonPropertyName("emailAddress")] public string AccountLabel { get; } = accountLabel;
      public bool ReceivedAnAddress { get; } = emailAddress != null;
   }

   [PCTSerializer] public void an_unmatched_constructor_parameter_colliding_with_another_members_JSON_spelling_is_refused() =>
      Invoking(() => DocumentSerializer.Serialize(new Contact("current", null))).Must().Throw<InvalidOperationException>().Which.Message
         .Must().Contain(typeof(Contact).FullName!).Contain("constructor parameter 'emailAddress'").Contain("JSON property 'emailAddress'").Contain("CLR member 'AccountLabel'");

   [PCTSerializer] public void a_JSON_spelling_matching_another_constructor_parameter_still_binds_to_its_own_CLR_member()
   {
      var route = new Route("Paris", "London");
      DocumentSerializer.Deserialize<Route>(DocumentSerializer.Serialize(route)).Journey.Must().Be(route.Journey);
   }
}
