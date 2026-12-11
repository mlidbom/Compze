using Compze.Must;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_tevent_classs_property
{
   const string TheInterfaces = """
                                using Compze.Teventive.Taggregates.Tevents;

                                namespace Consumer;

                                public interface IUserTevent : ITaggregateTevent
                                {
                                   interface Renamed : IUserTevent
                                   {
                                      string Name { get; }
                                   }
                                }
                                """;

   static Task<IReadOnlyList<string>> TheWarningsOfAUserWhoseRenamedClassIs(string renamedClass) =>
      ConsumerProject.With(("IUserTevent.cs", TheInterfaces),
                           ("UserTevent.cs", $$"""
                                               using Compze.Teventive.Taggregates.Tevents;

                                               namespace Consumer;

                                               public abstract class UserTevent : TaggregateTevent, IUserTevent
                                               {
                                                  {{renamedClass}}
                                               }
                                               """))
                     .Warnings();

   [XF] public async Task that_is_a_get_only_auto_property_set_by_the_constructor_gets_no_warning() =>
      (await TheWarningsOfAUserWhoseRenamedClassIs("public class Renamed(string name) : UserTevent, IUserTevent.Renamed { public string Name { get; } = name; }"))
     .Must().BeEmpty();

   [XF] public async Task with_a_private_setter_gets_no_warning() =>
      (await TheWarningsOfAUserWhoseRenamedClassIs("public class Renamed : UserTevent, IUserTevent.Renamed { public string Name { get; private set; } = \"\"; }"))
     .Must().BeEmpty();

   [XF] public async Task that_is_computed_from_a_field_that_no_constructor_parameter_of_its_name_sets_gets_CompzeTeventive0016_at_its_name() =>
      (await TheWarningsOfAUserWhoseRenamedClassIs("public class Renamed(string newName) : UserTevent, IUserTevent.Renamed { readonly string _name = newName; public string Name => _name; }"))
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);

   [XF] public async Task that_is_computed_from_a_field_of_a_class_created_through_a_constructor_that_takes_nothing_gets_CompzeTeventive0016_at_its_name() =>
      (await TheWarningsOfAUserWhoseRenamedClassIs("public class Renamed : UserTevent, IUserTevent.Renamed { Renamed() {} public Renamed(string name) => _name = name; readonly string _name = \"\"; public string Name => _name; }"))
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);

   [XF] public async Task that_is_computed_from_a_constructor_parameter_of_its_name_gets_no_warning() =>
      (await TheWarningsOfAUserWhoseRenamedClassIs("public class Renamed(string name) : UserTevent, IUserTevent.Renamed { readonly string _name = name; public string Name => _name; }"))
     .Must().BeEmpty();

   [XF] public async Task that_is_implemented_explicitly_gets_CompzeTeventive0016_at_its_name() =>
      (await TheWarningsOfAUserWhoseRenamedClassIs("public class Renamed(string name) : UserTevent, IUserTevent.Renamed { string IUserTevent.Renamed.Name { get; } = name; }"))
     .Must().SequenceEqual(["CompzeTeventive0016 at Name"]);
}
