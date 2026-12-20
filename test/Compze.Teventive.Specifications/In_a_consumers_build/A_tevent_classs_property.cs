using Compze.Must;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;
using Xunit;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_tevent_classs_property
{
   static ConsumerProject CreateUserWithRenamedClass(string renamedClass, string propertyType = "string", string baseMembers = "") =>
      ConsumerProject.With(("IUserTevent.cs", $$"""
                                                using Compze.Teventive.Taggregates.Tevents;

                                                namespace Consumer;

                                                public interface IUserTevent : ITaggregateTevent
                                                {
                                                   interface Renamed : IUserTevent
                                                   {
                                                      {{propertyType}} Name { get; }
                                                   }
                                                }
                                                """),
                           ("UserTevent.cs", $$"""
                                               using Compze.Teventive.Taggregates.Tevents;

                                               namespace Consumer;

                                               public abstract class UserTevent : TaggregateTevent, IUserTevent
                                               {
                                                  {{baseMembers}}
                                                  {{renamedClass}}
                                               }
                                               """));

   [XF] public async Task that_is_a_get_only_auto_property_set_by_the_constructor_gets_no_warning() =>
      (await CreateUserWithRenamedClass("public class Renamed(string name) : UserTevent, IUserTevent.Renamed { public string Name { get; } = name; }").GetWarningsAsync())
     .Must().BeEmpty();

   [XF] public async Task with_a_private_setter_gets_no_warning() =>
      (await CreateUserWithRenamedClass("public class Renamed : UserTevent, IUserTevent.Renamed { public string Name { get; private set; } = \"\"; }").GetWarningsAsync())
     .Must().BeEmpty();

   [XF] public async Task that_is_computed_from_a_field_that_no_constructor_parameter_of_its_name_sets_gets_CompzeTeventive0016_at_its_name() =>
      (await CreateUserWithRenamedClass("public class Renamed(string newName) : UserTevent, IUserTevent.Renamed { readonly string _name = newName; public string Name => _name; }").GetWarningsAsync())
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);

   [XF] public async Task that_is_computed_from_a_field_of_a_class_created_through_a_constructor_that_takes_nothing_gets_CompzeTeventive0016_at_its_name() =>
      (await CreateUserWithRenamedClass("public class Renamed : UserTevent, IUserTevent.Renamed { Renamed() {} public Renamed(string name) => _name = name; readonly string _name = \"\"; public string Name => _name; }").GetWarningsAsync())
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);

   [XF] public async Task that_is_computed_from_a_constructor_parameter_of_its_name_gets_no_warning() =>
      (await CreateUserWithRenamedClass("public class Renamed(string name) : UserTevent, IUserTevent.Renamed { readonly string _name = name; public string Name => _name; }").GetWarningsAsync())
     .Must().BeEmpty();

   [XF] public async Task that_is_implemented_explicitly_gets_CompzeTeventive0016_at_its_name() =>
      (await CreateUserWithRenamedClass("public class Renamed(string name) : UserTevent, IUserTevent.Renamed { string IUserTevent.Renamed.Name { get; } = name; }").GetWarningsAsync())
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);

   [Theory]
   [InlineData("bool", "true")]
   [InlineData("string", "\"known\"")]
   [InlineData("string?", "null")]
   [InlineData("System.DateTime", "default")]
   [InlineData("System.DayOfWeek", "System.DayOfWeek.Friday")]
   [InlineData("int", "One + 1")]
   [InlineData("string[]", "[]")]
   public async Task returning_a_constant_or_an_empty_collection_gets_no_warning_for_either_implementation(string propertyType, string expression)
   {
      foreach(var implementation in new[] { "public " + propertyType + " Name", propertyType + " IUserTevent.Renamed.Name" })
         (await CreateUserWithRenamedClass($"public class Renamed : UserTevent, IUserTevent.Renamed {{ const int One = 1; {implementation} => {expression}; }}", propertyType).GetWarningsAsync())
           .Must().BeEmpty();
   }

   [Theory]
   [InlineData("public string Stored { get; } = value;", "public string Name => this.Stored;")]
   [InlineData("public string Stored { get; private set; } = value;", "string IUserTevent.Renamed.Name { get => Stored; }")]
   [InlineData("public string Stored { get; init; } = value;", "public string Name { get { return Stored; } }")]
   [InlineData("public string Stored { get; } = value;", "public string Name => Stored == \"\" ? \"none\" : Stored;")]
   [InlineData("public string Stored { get; } = value;", "public string Name => Stored switch { \"\" => \"none\", _ => Stored };")]
   [InlineData("public string Stored { get; } = value;", "public string Name { get { var stored = Stored; return stored is not null ? stored : \"none\"; } }")]
   public async Task computed_from_a_read_back_property_and_constants_gets_no_warning(string storage, string implementation) =>
      (await CreateUserWithRenamedClass($"public class Renamed(string value) : UserTevent, IUserTevent.Renamed {{ {storage} {implementation} }}").GetWarningsAsync())
     .Must().BeEmpty();

   [XF] public async Task forwarding_an_inherited_property_bound_to_the_concrete_tevents_constructor_gets_no_warning() =>
      (await CreateUserWithRenamedClass("public class Renamed(string stored) : UserTevent(stored), IUserTevent.Renamed { public string Name => Stored; }",
                                      baseMembers: "protected UserTevent(string value) => _stored = value; readonly string _stored; public string Stored => _stored;").GetWarningsAsync())
     .Must().BeEmpty();

   [Theory]
   [InlineData("public string Name => Request.Details.Label!;")]
   [InlineData("string IUserTevent.Renamed.Name => Request?.Details.Label ?? \"unknown\";")]
   public async Task following_a_chain_of_read_back_properties_gets_no_warning(string getter) =>
      (await CreateUserWithRenamedClass($$"""
                                        public sealed record DetailsOfRename(string? Label);
                                        public sealed record RenameRequest(DetailsOfRename Details);
                                        public class Renamed(RenameRequest request) : UserTevent, IUserTevent.Renamed
                                        {
                                           public RenameRequest Request { get; } = request;
                                           {{getter}}
                                        }
                                        """).GetWarningsAsync())
     .Must().BeEmpty();

   [Theory]
   [InlineData("request.Stored")]
   [InlineData("Request.Computed")]
   [InlineData("Request.ComputedDetails.Stored")]
   [InlineData("Request.Stored.Trim()")]
   [InlineData("Request.Change().Stored")]
   public async Task following_a_chain_with_an_unstored_link_or_a_call_still_warns(string expression) =>
      (await CreateUserWithRenamedClass($$"""
                                        public class RenameRequest
                                        {
                                           public string Stored { get; init; } = "";
                                           public string Computed => Stored;
                                           public RenameRequest ComputedDetails => this;
                                           public RenameRequest Change() => this;
                                        }
                                        public class Renamed(RenameRequest request) : UserTevent, IUserTevent.Renamed
                                        {
                                           public RenameRequest Request { get; } = request;
                                           public string Name => {{expression}};
                                        }
                                        """).GetWarningsAsync())
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);

   [XF] public async Task following_a_stored_timestamp_to_its_computed_Date_still_warns() =>
      (await CreateUserWithRenamedClass("public class Renamed(System.DateTime at) : UserTevent, IUserTevent.Renamed { public System.DateTime At { get; } = at; public System.DateTime Name => At.Date; }",
                                      propertyType: "System.DateTime").GetWarningsAsync())
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);

   [Theory]
   [InlineData("public string Name => pending;")]
   [InlineData("string IUserTevent.Renamed.Name => pending;")]
   [InlineData("public string Name => Stored; private string Stored { get; } = pending;")]
   [InlineData("public string Name => Stored; public string Stored => pending;")]
   [InlineData("public string Name => Stored; public static string Stored { get; set; } = \"\";")]
   [InlineData("public string Name => Stored.Trim(); public string Stored { get; } = pending;")]
   [InlineData("public string Name => Stored ?? pending; public string? Stored { get; }")]
   public async Task depending_on_a_constructor_parameter_of_another_name_a_property_that_is_not_read_back_or_a_call_still_warns(string implementation) =>
      (await CreateUserWithRenamedClass($"public class Renamed(string pending) : UserTevent, IUserTevent.Renamed {{ {implementation} }}").GetWarningsAsync())
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);

   [XF] public async Task with_its_classs_name_suggests_storing_the_value_under_another_name_and_forwarding_the_explicit_getter_to_it()
   {
      var lossyImplementation = CreateUserWithRenamedClass("public class Name(string pending) : UserTevent, IUserTevent.Renamed { string IUserTevent.Renamed.Name => pending; }");
      (await lossyImplementation.GetWarningsAsync()).Must().SequenceEqual(["CompzeTeventive0016 at Name"]);
      (await lossyImplementation.GetWarningMessagesAsync()).Single().Must().Contain("Store the value in a public get-only auto-property with a different name from 'Name' and return it from the explicit getter.");

      (await CreateUserWithRenamedClass("public class Name(string pending) : UserTevent, IUserTevent.Renamed { public string StoredName { get; } = pending; string IUserTevent.Renamed.Name => StoredName; }").GetWarningsAsync())
     .Must().BeEmpty();
   }
}
