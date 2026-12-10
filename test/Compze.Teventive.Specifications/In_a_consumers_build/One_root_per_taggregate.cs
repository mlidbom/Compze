using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class One_root_per_taggregate
{
   [XF] public async Task a_root_that_directly_extends_ITaggregateTevent_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser)).Must().BeEmpty();

   [XF] public async Task a_root_that_directly_extends_ITaggregateTeventWithIdentity_and_another_of_Compzes_interfaces_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IAccountTevent : ITaggregateTeventWithIdentity, IExactlyOnceTevent
                                                            {
                                                               interface Created : IAccountTevent, ITaggregateCreatedTevent;
                                                            }
                                                            """))
     .Must().BeEmpty();

   [XF] public async Task a_root_that_directly_extends_the_root_of_the_taggregate_its_taggregate_inherits_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt)).Must().BeEmpty();

   [XF] public async Task a_level_that_directly_extends_ITaggregateTevent_gets_CompzeTeventive0009_at_it() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface Renamed : IUserTevent, ITaggregateTevent;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0009 at ITaggregateTevent"]);

   [XF] public async Task a_root_that_extends_the_root_of_the_taggregate_its_taggregate_inherits_and_ITaggregateTevent_gets_CompzeTeventive0009_at_ITaggregateTevent() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt.Replace("public interface ICatTevent : IAnimalTevent",
                                                                                                           "public interface ICatTevent : IAnimalTevent, ITaggregateTevent",
                                                                                                           StringComparison.Ordinal)))
     .Must().SequenceEqual(["CompzeTeventive0009 at ITaggregateTevent"]);

   [XF] public async Task a_root_that_extends_the_roots_of_two_taggregates_gets_CompzeTeventive0009_at_the_second() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt + ConsumerCode.AUser + """
                                                                                                                             public interface ICatOwnerTevent : ICatTevent, IUserTevent
                                                                                                                             {
                                                                                                                                interface Adopted : ICatOwnerTevent;
                                                                                                                             }
                                                                                                                             """))
     .Must().SequenceEqual(["CompzeTeventive0009 at IUserTevent"]);

   [XF] public async Task a_root_that_extends_a_root_and_the_root_that_one_extends_gets_CompzeTeventive0009_at_the_one_extended() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt + """
                                                                                                      public interface IKittenTevent : ICatTevent, IAnimalTevent
                                                                                                      {
                                                                                                         interface Weaned : IKittenTevent;
                                                                                                      }
                                                                                                      """))
     .Must().SequenceEqual(["CompzeTeventive0009 at IAnimalTevent"]);

   [XF] public async Task a_root_that_extends_neither_ITaggregateTevent_nor_another_taggregates_root_gets_CompzeTeventive0009_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateCreatedTevent
                                                            {
                                                               interface Renamed : IUserTevent;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0009 at IUserTevent"]);
}
