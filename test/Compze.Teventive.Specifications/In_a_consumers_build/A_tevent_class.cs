using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_tevent_class
{
   [XF] public async Task that_declares_one_tevent_interface_extending_that_of_the_class_it_derives_from_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser)).Must().BeEmpty();

   [XF] public async Task that_declares_two_tevent_interfaces_gets_CompzeTeventive0011_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface PropertyUpdated : IUserTevent
                                                               {
                                                                  interface Email : PropertyUpdated;
                                                                  interface Password : PropertyUpdated;
                                                               }
                                                            }

                                                            public abstract class UserTevent : TaggregateTevent, IUserTevent
                                                            {
                                                               public class Registered : UserTevent, IUserTevent.PropertyUpdated.Email, IUserTevent.PropertyUpdated.Password;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0011 at Registered"]);

   [XF] public async Task that_declares_its_tevent_interface_and_one_of_Compzes_gets_CompzeTeventive0011_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface Registered : IUserTevent;
                                                            }

                                                            public abstract class UserTevent : TaggregateTevent, IUserTevent
                                                            {
                                                               public class Registered : UserTevent, IUserTevent.Registered, ITaggregateCreatedTevent;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0011 at Registered"]);

   [XF] public async Task that_declares_no_tevent_interface_gets_CompzeTeventive0011_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
                                                                                 public class RenamedByAnAdministrator(string name) : UserTevent.Profile.Renamed(name);
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0011 at RenamedByAnAdministrator"]);

   [XF] public async Task whose_tevent_interface_does_not_extend_that_of_the_class_it_derives_from_gets_CompzeTeventive0012_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
                                                                                 public class ChangedEmailInTheProfile(string email) : UserTevent.Profile, IUserTevent.IChangedEmail
                                                                                 {
                                                                                    public string NewEmail { get; } = email;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0012 at ChangedEmailInTheProfile"]);

   [XF] public async Task whose_tevent_interface_extends_that_of_the_class_it_derives_from_through_another_level_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IAccountTevent : ITaggregateTevent
                                                            {
                                                               interface Created : IAccountTevent, ITaggregateCreatedTevent;
                                                               interface UserRegistered : Created;
                                                            }

                                                            public abstract class AccountTevent : TaggregateTevent, IAccountTevent
                                                            {
                                                               public class UserRegistered : AccountTevent, IAccountTevent.UserRegistered;
                                                            }
                                                            """))
     .Must().BeEmpty();

   const string ARenamedTeventClassDeclaringNoTeventInterface = """
                                                                public interface IUserTevent : ITaggregateTevent
                                                                {
                                                                   interface Registered : IUserTevent;

                                                                   interface Renamed : IUserTevent
                                                                   {
                                                                      interface ByAnAdministrator : Renamed;
                                                                   }
                                                                }

                                                                public abstract class UserTevent : TaggregateTevent, IUserTevent
                                                                {
                                                                   public class Renamed : UserTevent, IUserTevent.Renamed;
                                                                }

                                                                public class RenamedWithAReason : UserTevent.Renamed;

                                                                """;

   [XF] public async Task deriving_from_a_class_that_declares_no_tevent_interface_whose_tevent_interface_extends_that_of_the_nearest_class_above_that_declares_one_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ARenamedTeventClassDeclaringNoTeventInterface + """
                                                                                                          public class RenamedByAnAdministrator : RenamedWithAReason, IUserTevent.Renamed.ByAnAdministrator;
                                                                                                          """))
     .Must().SequenceEqual(["CompzeTeventive0011 at RenamedWithAReason"]);

   [XF] public async Task deriving_from_a_class_that_declares_no_tevent_interface_whose_tevent_interface_does_not_extend_that_of_the_nearest_class_above_that_declares_one_gets_CompzeTeventive0012_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ARenamedTeventClassDeclaringNoTeventInterface + """
                                                                                                          public class RegisteredAgain : RenamedWithAReason, IUserTevent.Registered;
                                                                                                          """))
     .Must().SequenceEqual(["CompzeTeventive0011 at RenamedWithAReason", "CompzeTeventive0012 at RegisteredAgain"]);
}
