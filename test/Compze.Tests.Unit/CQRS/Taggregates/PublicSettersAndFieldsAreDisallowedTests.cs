using Compze.Abstractions;
using Compze.Tests.Infrastructure;
using Compze.Must;

using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.xUnitBDD;
using JetBrains.Annotations;
using static Compze.Must.MustActions;
// ReSharper disable ClassNeverInstantiated.Local
// ReSharper disable PossibleInterfaceMemberAmbiguity
// ReSharper disable RedundantNameQualifier
// ReSharper disable UnusedMember.Global
#pragma warning disable IDE0051

#pragma warning disable CA1715 //Interfaces without I prefix
// ReSharper disable MemberHidesStaticFromOuterClass
// ReSharper disable UnusedMember.Local
// ReSharper disable ObjectCreationAsStatement
// ReSharper disable MemberCanBeInternal
#pragma warning disable CS0108 //Hides inherited member.
#pragma warning disable CA1806 // Do not ignore method results
#pragma warning disable CA1812 // These types are instantiated via reflection in taggregate infrastructure

namespace Compze.Tests.Unit.CQRS.Taggregates;

public class PublicSettersAndFieldsAreDisallowedTests : UniversalTestBase
{
   interface IRootTevent<out T> : ITaggregateTevent<T> where T : IRootTevent;
   public interface IRootTevent : ITaggregateTevent
   {
      string Public1 { get; set; }

      public interface Component : IRootTevent
      {
         string Public2 { get; set; }

         public interface NestedComponent : Component
         {
            string Public3 { get; set; }
         }
      }

      public interface Entity : IRootTevent
      {
         string Public4 { get; set; }

         public interface Component : Entity
         {
            string Public2 { get; set; }
         }
      }
   }

   class RootTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IRootTevent<T> where T : IRootTevent;

   abstract class RootTevent : TaggregateTevent, IRootTevent
   {
      public string Public1 { get; set; } = string.Empty;

      public class Component : RootTevent, IRootTevent.Component
      {
         public string Public2 { get; set; } = string.Empty;

         public class NestedComponent : Component, IRootTevent.Component.NestedComponent
         {
            public string Public3 { get; set; } = string.Empty;
         }
      }

      public class Entity : RootTevent, IRootTevent.Entity
      {
         public string Public4 { get; set; } = string.Empty;

            [UsedImplicitly]
            public class GetterSetter : IGetSetTaggregateEntityTeventEntityId<RootTevent, IRootTevent>
            {
                public EntityId GetId(IRootTevent tevent) => throw new Exception();
                public void SetEntityId(RootTevent tevent, EntityId id) => throw new Exception();
            }

            public class Component : Entity, IRootTevent.Entity.Component
         {
            public string Public2 { get; set; } = string.Empty;
         }
      }
   }

   class Root : Taggregate<Root, IRootTevent, RootTevent, IRootTevent<IRootTevent>, RootTevent<RootTevent>>
   {
      public Root(TaggregateDependencies dependencies) : base(dependencies) {}

      ///<summary>Never read: the type validator refuses the class before any instance of it is constructed.</summary>
      protected override TeventRouting TeventAppliers => null!;

      public class AggComponent(Root parent) : Root.Component<AggComponent, IRootTevent.Component, RootTevent.Component>(parent)
      {
         ///<summary>Never read: the type validator refuses the class before any instance of it is constructed.</summary>
         protected override TeventRouting TeventAppliers => null!;

         public string Public { get; set; } = string.Empty;

         public class NestedAggComponent(AggComponent parent) : AggComponent.Component<NestedAggComponent, RootTevent.Component.NestedComponent, IRootTevent.Component.NestedComponent>(parent)
         {
            ///<summary>Never read: the type validator refuses the class before any instance of it is constructed.</summary>
            protected override TeventRouting TeventAppliers => null!;

            public string Public { get; set; } = string.Empty;
         }
      }

      public class AggEntity(Root taggregate) : Root.Entity<AggEntity, IRootTevent.Entity, RootTevent.Entity, IRootTevent.Entity, RootTevent.Entity.GetterSetter>(taggregate)
      {
         ///<summary>Never read: the type validator refuses the class before any instance of it is constructed.</summary>
         protected override TeventRouting TeventAppliers => null!;

         public string Public { get; set; } = string.Empty;

         public class EntNestedComp(AggEntity parent) : AggEntity.Component<EntNestedComp, RootTevent.Entity.Component, IRootTevent.Entity.Component>(parent)
         {
            ///<summary>Never read: the type validator refuses the class before any instance of it is constructed.</summary>
            protected override TeventRouting TeventAppliers => null!;

            public string Public2 { get; set; } = string.Empty;
         }
      }
   }

   [XF] public void Trying_to_create_instance_of_taggregate_throws_and_lists_all_broken_types_in_exception()
   {
      Invoking(() => new Root(ContainerTaggregateDependencies.WithTheSystemClock))
        .Must().Throw<Exception>()
        .Which.InnerException!
        .Message.Must()
        .Contain(typeof(Root).FullName!)
        .Contain(typeof(IRootTevent).FullName!);
   }

   [XF] public void Trying_to_create_instance_of_component_throws_and_lists_all_broken_types_in_exception()
   {
      Invoking(() => new Root.AggComponent(null!))
        .Must().Throw<Exception>()
        .Which.InnerException!
        .Message.Must()
        .Contain(typeof(Root.AggComponent).FullName!)
        .Contain(typeof(IRootTevent.Component).FullName!)
        .Contain(typeof(RootTevent.Component).FullName!);
   }

   [XF] public void Trying_to_create_instance_of_nested_nested_component_throws_and_lists_all_broken_types_in_exception()
   {
      Invoking(() => new Root.AggComponent.NestedAggComponent(null!))
        .Must().Throw<Exception>()
        .Which.InnerException!
        .Message.Must()
        .Contain(typeof(Root.AggComponent.NestedAggComponent).FullName!)
        .Contain(typeof(IRootTevent.Component.NestedComponent).FullName!)
        .Contain(typeof(RootTevent.Component.NestedComponent).FullName!);
   }

   [XF] public void Trying_to_create_instance_of_entity_throws_and_lists_all_broken_types_in_exception()
   {
      Invoking(() => new Root.AggEntity(null!))
        .Must().Throw<Exception>()
        .Which.InnerException!
        .Message.Must()
        .Contain(typeof(Root.AggEntity).FullName!)
        .Contain(typeof(IRootTevent.Entity).FullName!)
        .Contain(typeof(RootTevent.Entity).FullName!);
   }

   [XF] public void Trying_to_create_instance_of_entity_nested_component_throws_and_lists_all_broken_types_in_exception()
   {
      Invoking(() => new Root.AggEntity.EntNestedComp(null!))
        .Must().Throw<Exception>()
        .Which.InnerException!
        .Message.Must()
        .Contain(typeof(Root.AggEntity.EntNestedComp).FullName!)
        .Contain(typeof(IRootTevent.Entity.Component).FullName!)
        .Contain(typeof(RootTevent.Entity.Component).FullName!);
   }
}
