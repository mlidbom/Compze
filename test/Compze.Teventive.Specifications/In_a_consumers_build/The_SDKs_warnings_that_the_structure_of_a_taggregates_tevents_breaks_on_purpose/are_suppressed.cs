using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build.The_SDKs_warnings_that_the_structure_of_a_taggregates_tevents_breaks_on_purpose;

public class are_suppressed
{
   [XF] public async Task on_the_levels_of_a_tevent_hierarchy_and_on_the_tevent_classes_nested_in_the_tevent_classes_they_derive_from() =>
      (await ConsumerBuild.GetSdkWarningsAsync(ConsumerCode.UserSource))
     .Must().SequenceEqual([
         "CA1034 at PropertyUpdated is suppressed",
         "CA1715 at PropertyUpdated is suppressed",
         "CA1034 at Email is suppressed",
         "CA1715 at Email is suppressed",
         "CA1034 at Registered is suppressed",
         "CA1715 at Registered is suppressed",
         "CA1034 at IChangedEmail is suppressed",
         "CA1034 at Profile is suppressed",
         "CA1715 at Profile is suppressed",
         "CA1034 at Renamed is suppressed",
         "CA1715 at Renamed is suppressed",
         "CA1034 at Registered is suppressed",
         "CA1034 at ChangedEmail is suppressed",
         "CA1034 at Profile is suppressed",
         "CA1034 at Renamed is suppressed"
      ]);

   [XF] public async Task on_the_levels_and_nested_tevent_classes_of_a_shared_tomponents_tevent_hierarchy_which_is_no_taggregates() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                                    public interface IPriceTevent : ITevent
                                                    {
                                                       interface Changed : IPriceTevent
                                                       {
                                                          decimal Amount { get; }
                                                       }
                                                    }

                                                    public abstract class PriceTevent : IPriceTevent
                                                    {
                                                       public class Changed(decimal amount) : PriceTevent, IPriceTevent.Changed
                                                       {
                                                          public decimal Amount { get; } = amount;
                                                       }
                                                    }
                                                    """))
     .Must().SequenceEqual(["CA1034 at Changed is suppressed", "CA1715 at Changed is suppressed", "CA1034 at Changed is suppressed"]);

   [XF] public async Task on_the_levels_and_nested_tevent_classes_of_a_plain_tevent_hierarchy_in_a_project_that_doesnt_reference_Compze_Teventive() =>
      (await ConsumerBuild.GetSdkWarningsWithoutTeventiveAsync("""
                                                                         public interface IDisplayTevent : ITevent
                                                                         {
                                                                            interface Connected : IDisplayTevent
                                                                            {
                                                                               string Name { get; }
                                                                            }
                                                                         }

                                                                         public abstract class DisplayTevent : IDisplayTevent
                                                                         {
                                                                            public class Connected(string name) : DisplayTevent, IDisplayTevent.Connected
                                                                            {
                                                                               public string Name { get; } = name;
                                                                            }
                                                                         }
                                                                         """))
     .Must().SequenceEqual(["CA1034 at Connected is suppressed", "CA1715 at Connected is suppressed", "CA1034 at Connected is suppressed"]);

   [XF] public async Task as_CA1040_on_a_tevent_interface_without_members_in_a_project_that_doesnt_reference_Compze_Teventive() =>
      (await ConsumerBuild.GetSdkWarningsWithoutTeventiveAsync("public interface IConfigurationChanged : ITevent;"))
     .Must().SequenceEqual(["CA1040 at IConfigurationChanged is suppressed"]);

   [XF] public async Task as_CA1812_on_an_internal_wrapper_tevent_class_and_an_internal_adopting_wrapper_tevent_class() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                                    interface IPriceTevent : ITevent;

                                                    interface IProductTevent : ITaggregateTevent
                                                    {
                                                       interface IRepriced : IProductTevent
                                                       {
                                                          interface IListPrice<out T> : IRepriced, IPublisherTevent<T> where T : IPriceTevent;
                                                       }
                                                    }

                                                    interface IProductTevent<out T> : ITaggregateTevent<T> where T : IProductTevent;

                                                    abstract class ProductTevent : TaggregateTevent, IProductTevent;

                                                    class ProductTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IProductTevent<T> where T : IProductTevent;

                                                    class ProductListPriceTevent<T>(T tevent) : ProductTevent, IProductTevent.IRepriced.IListPrice<T> where T : IPriceTevent
                                                    {
                                                       public T Tevent { get; } = tevent;
                                                    }
                                                    """))
     .Must().SequenceEqual(["CA1812 at ProductTevent is suppressed", "CA1812 at ProductListPriceTevent is suppressed"]);

   [XF] public async Task as_CA1034_on_the_getter_and_setter_of_a_tentitys_id_nested_in_the_tentitys_tevent_class() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                                    public interface IUserTevent : ITaggregateTevent
                                                    {
                                                       interface Address : IUserTevent
                                                       {
                                                          EntityId AddressId { get; }

                                                          interface Added : Address;
                                                       }
                                                    }

                                                    public abstract class UserTevent : TaggregateTevent, IUserTevent
                                                    {
                                                       public abstract class Address : UserTevent, IUserTevent.Address
                                                       {
                                                          public EntityId AddressId { get; private set; } = null!;

                                                          public class IdGetterSetter : ITeventEntityIdGetterSetter<Address, IUserTevent.Address>
                                                          {
                                                             public void SetEntityId(Address tevent, EntityId id) => tevent.AddressId = id;
                                                             public EntityId GetEntityId(IUserTevent.Address tevent) => tevent.AddressId;
                                                          }
                                                       }
                                                    }
                                                    """))
     .Must().Satisfy(it => it.Contains("CA1034 at IdGetterSetter is suppressed") && !it.Any(warning => warning.EndsWith("warns", StringComparison.Ordinal)));
}
