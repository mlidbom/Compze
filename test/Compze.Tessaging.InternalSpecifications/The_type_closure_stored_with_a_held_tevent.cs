using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>What a held tevent's type could be matched by when it was published decides whether the tevent may be deleted, in builds whose types may<br/>
/// have changed since. The closure here is that of an <see cref="OrderedTevent"/>.</summary>
///<remarks>An internal specification of what the outbox stores. What it decides is specified through the public API, by<br/>
/// <c>RequiredPeers.Given_a_publisher_restarted_in_a_build_whose_tevent_type_has_lost_an_interface</c>.</remarks>
public class The_type_closure_stored_with_a_held_tevent : UniversalTestBase
{
   ///<summary>The id of a type that no build of this assembly has.</summary>
   const string GoneTypeId = "4be0a6d2-91f7-4c38-ae15-70d3c8b29f64, 0";

   readonly IDependencyInjectionContainer _container;
   readonly ITypeMap _typeMap;
   readonly TeventTypeClosure _closure;

   public The_type_closure_stored_with_a_held_tevent()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RequireTessagingInternalSpecificationTypeMappings()
             .RequireMappedTypesFromAssemblyContaining<IExactlyOnceTevent>()
             .Register(TeventTypeClosures.RegisterWith);
      _container = builder.Build();
      _typeMap = _container.RootResolver.Resolve<ITypeMap>();
      _closure = _container.RootResolver.Resolve<TeventTypeClosures>().GetTypeClosure(typeof(PublisherTevent<OrderedTevent>));
   }

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   string IdOf<T>() => _typeMap.GetId(typeof(T)).CanonicalString;

   ///<summary>The id of a subscription to the type with the id <paramref name="teventTypeId"/>.</summary>
   string SubscriptionTo(string teventTypeId) => IdOf<IPublisherTevent<OrderedTevent>>().Replace(IdOf<OrderedTevent>(), teventTypeId, StringComparison.Ordinal);

   bool CouldBeMatchedBy(params IReadOnlyList<string> advertisedTypeIds) => _closure.CouldBeMatchedByAnyOf(advertisedTypeIds, _typeMap);

   [PCT] public void could_be_matched_by_a_subscription_to_the_tevents_class() => CouldBeMatchedBy(IdOf<IPublisherTevent<OrderedTevent>>()).Must().BeTrue();
   [PCT] public void could_be_matched_by_a_subscription_to_an_interface_of_the_tevent() => CouldBeMatchedBy(IdOf<IPublisherTevent<IOrderedTevent>>()).Must().BeTrue();
   [PCT] public void could_be_matched_by_one_such_subscription_among_others() => CouldBeMatchedBy(IdOf<OrderedTommand>(), IdOf<IPublisherTevent<INumberTevent>>(), IdOf<IPublisherTevent<IOrderedTevent>>()).Must().BeTrue();
   [PCT] public void could_not_be_matched_by_a_subscription_to_another_tevent() => CouldBeMatchedBy(IdOf<IPublisherTevent<INumberTevent>>()).Must().BeFalse();
   [PCT] public void could_not_be_matched_by_a_tommand() => CouldBeMatchedBy(IdOf<OrderedTommand>()).Must().BeFalse();
   [PCT] public void could_not_be_matched_by_a_subscription_to_a_type_that_no_build_has_mapped() => CouldBeMatchedBy(SubscriptionTo(GoneTypeId)).Must().BeFalse();
   [PCT] public void could_be_matched_by_a_subscription_to_the_id_that_the_tevents_class_had_before_another_was_merged_into_it() => CouldBeMatchedBy(SubscriptionTo($"{AssemblyTypeMapper.RetiredOrderedTeventId}, 0")).Must().BeTrue();
   [PCT] public void has_the_same_id_when_it_is_read_back_in_another_order() => new TeventTypeClosure(_closure.TypeIds.Order(StringComparer.Ordinal).Reverse()).Id.Must().Be(_closure.Id);

   ///<summary>A build with another algorithm would store each closure again, and stop at those stored before.</summary>
   [PCT] public void has_an_id_that_no_build_may_change() => new TeventTypeClosure(["a, 0", $"b[[{GoneTypeId}]], 0"]).Id.Must().Be(Guid.Parse("2050930c-8b2b-f789-3563-6e9c286c48ef"));

   public class by_a_build_that_mapped_one_more_interface_of_the_tevent : The_type_closure_stored_with_a_held_tevent
   {
      readonly TeventTypeClosure _earlierClosure;
      public by_a_build_that_mapped_one_more_interface_of_the_tevent() => _earlierClosure = new TeventTypeClosure([.._closure.TypeIds, GoneTypeId]);

      [PCT] public void could_be_matched_by_a_subscription_to_that_interface() => _earlierClosure.CouldBeMatchedByAnyOf([SubscriptionTo(GoneTypeId)], _typeMap).Must().BeTrue();
      [PCT] public void has_another_id_than_the_closure_that_this_build_stores() => _earlierClosure.Id.Must().NotBe(_closure.Id);
   }

   public class by_a_build_from_before_the_tevents_class_was_merged_into_another : The_type_closure_stored_with_a_held_tevent
   {
      readonly TeventTypeClosure _earlierClosure;
      public by_a_build_from_before_the_tevents_class_was_merged_into_another() =>
         _earlierClosure = new TeventTypeClosure(_closure.TypeIds.Select(it => it == IdOf<OrderedTevent>() ? $"{AssemblyTypeMapper.RetiredOrderedTeventId}, 0" : it));

      [PCT] public void could_be_matched_by_a_subscription_to_the_class_it_was_merged_into() => _earlierClosure.CouldBeMatchedByAnyOf([IdOf<IPublisherTevent<OrderedTevent>>()], _typeMap).Must().BeTrue();
   }
}
