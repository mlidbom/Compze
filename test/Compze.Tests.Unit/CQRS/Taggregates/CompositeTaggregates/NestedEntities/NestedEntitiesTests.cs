using Compze.Tests.Infrastructure;
using Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.NestedEntities.Domain;
using Compze.Must;

using Compze.xUnitBDD;

// ReSharper disable ImplicitlyCapturedClosure

// ReSharper disable MemberHidesStaticFromOuterClass

#pragma warning disable CA1724 // Type names should not match namespaces

namespace Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.NestedEntities;

public class NestedEntitiesTests : UniversalTestBase
{
   [XF]
   public void ConstructorWorks() => new Root(ContainerTaggregateDependencies.SystemClockDependencies, "root").Name.Must().Be("root");

   [XF]
   public void Createing_nested_entities_works_and_tevents_dispatch_correctly()
   {
      var root = new Root(ContainerTaggregateDependencies.SystemClockDependencies, "root");

      var entity1 = root.AddEntity("entity1");
      entity1.Name.Must().Be("entity1");
      root.Entities.InCreationOrder.Count.Must().Be(1);
      root.Entities.Contains(entity1.Id).Must().Be(true);
      root.Entities.Get(entity1.Id).Must().Be(entity1);
      root.Entities[entity1.Id].Must().Be(entity1);

      var entity2 = root.AddEntity("entity2");
      entity2.Name.Must().Be("entity2");
      root.Entities.InCreationOrder.Count.Must().Be(2);
      root.Entities.Contains(entity2.Id).Must().Be(true);
      root.Entities[entity2.Id].Must().Be(entity2);

      entity1.Rename("newName");
      entity1.Name.Must().Be("newName");
      entity2.Name.Must().Be("entity2");

      entity2.Rename("newName2");
      entity2.Name.Must().Be("newName2");
      entity1.Name.Must().Be("newName");

      root.Entities.InCreationOrder.Count.Must().Be(2);

      entity2.Remove();
      root.Entities.Contains(entity2.Id).Must().Be(false);
      root.Entities.InCreationOrder.Count.Must().Be(1);
      root.Invoking(it => it.Entities.Get(entity2.Id)).Must().Throw<Exception>();
      root.Invoking(it => { _ = it.Entities[entity2.Id]; }).Must().Throw<Exception>();

      entity1.Remove();
      root.Entities.Contains(entity1.Id).Must().Be(false);
      root.Entities.InCreationOrder.Count.Must().Be(0);
      root.Invoking(it => it.Entities.Get(entity1.Id)).Must().Throw<Exception>();
      root.Invoking(it => { _ = it.Entities[entity1.Id]; }).Must().Throw<Exception>();
   }

   [XF]
   public void ComponentPropertiesAreSetCorrectly() {
      var root = new Root(ContainerTaggregateDependencies.SystemClockDependencies, "root");

      var component = root.Component;
      component.Name.Must().BeNullOrEmpty();

      component.Rename("newName");
      component.Name.Must().NotBeNull().Be("newName");
   }

   [XF]
   public void EntityNestedInComponentWorks()
   {
      var root = new Root(ContainerTaggregateDependencies.SystemClockDependencies, "root").Component;

      var entity1 = root.AddEntity("entity1");
      entity1.Name.Must().Be("entity1");
      root.Entities.InCreationOrder.Count.Must().Be(1);
      root.Entities.Contains(entity1.Id).Must().Be(true);
      root.Entities.Get(entity1.Id).Must().Be(entity1);
      root.Entities[entity1.Id].Must().Be(entity1);

      var entity2 = root.AddEntity("entity2");
      entity2.Name.Must().Be("entity2");
      root.Entities.InCreationOrder.Count.Must().Be(2);
      root.Entities.Contains(entity2.Id).Must().Be(true);
      root.Entities[entity2.Id].Must().Be(entity2);

      entity1.Rename("newName");
      entity1.Name.Must().Be("newName");
      entity2.Name.Must().Be("entity2");

      entity2.Rename("newName2");
      entity2.Name.Must().Be("newName2");
      entity1.Name.Must().Be("newName");

      root.Entities.InCreationOrder.Count.Must().Be(2);

      entity2.Remove();
      root.Entities.Contains(entity2.Id).Must().Be(false);
      root.Entities.InCreationOrder.Count.Must().Be(1);
      root.Invoking(it => it.Entities.Get(entity2.Id)).Must().Throw<Exception>();
      root.Invoking(it => { _ = it.Entities[entity2.Id]; }).Must().Throw<Exception>();

      entity1.Remove();
      root.Entities.Contains(entity1.Id).Must().Be(false);
      root.Entities.InCreationOrder.Count.Must().Be(0);
      root.Invoking(it => it.Entities.Get(entity1.Id)).Must().Throw<Exception>();
      root.Invoking(it => { _ = it.Entities[entity1.Id]; }).Must().Throw<Exception>();
   }


   [XF]
   public void EntityNestedInEntityWorks()
   {
      var root = new Root(ContainerTaggregateDependencies.SystemClockDependencies, "root").AddEntity("RootEntityName");

      var entity1 = root.AddEntity("entity1");
      entity1.Name.Must().Be("entity1");
      root.Entities.InCreationOrder.Count.Must().Be(1);
      root.Entities.Contains(entity1.Id).Must().Be(true);
      root.Entities.Get(entity1.Id).Must().Be(entity1);
      root.Entities[entity1.Id].Must().Be(entity1);

      var entity2 = root.AddEntity("entity2");
      entity2.Name.Must().Be("entity2");
      root.Entities.InCreationOrder.Count.Must().Be(2);
      root.Entities.Contains(entity2.Id).Must().Be(true);
      root.Entities[entity2.Id].Must().Be(entity2);

      entity1.Rename("newName");
      entity1.Name.Must().Be("newName");
      entity2.Name.Must().Be("entity2");

      entity2.Rename("newName2");
      entity2.Name.Must().Be("newName2");
      entity1.Name.Must().Be("newName");

      root.Entities.InCreationOrder.Count.Must().Be(2);

      entity2.Remove();
      root.Entities.Contains(entity2.Id).Must().Be(false);
      root.Entities.InCreationOrder.Count.Must().Be(1);
      root.Invoking(it => it.Entities.Get(entity2.Id)).Must().Throw<Exception>();
      root.Invoking(it => { _ = it.Entities[entity2.Id]; }).Must().Throw<Exception>();

      entity1.Remove();
      root.Entities.Contains(entity1.Id).Must().Be(false);
      root.Entities.InCreationOrder.Count.Must().Be(0);
      root.Invoking(it => it.Entities.Get(entity1.Id)).Must().Throw<Exception>();
      root.Invoking(it => { _ = it.Entities[entity1.Id]; }).Must().Throw<Exception>();
   }

}


