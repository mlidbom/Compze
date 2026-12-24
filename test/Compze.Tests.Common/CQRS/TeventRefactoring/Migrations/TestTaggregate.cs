using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Internals.SystemBX.LinqBX;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

// ReSharper disable ClassNeverInstantiated.Global
#pragma warning  disable CA1812 // Avoid uninstantiated internal classes # used via reflection

namespace Compze.Tests.Common.CQRS.TeventRefactoring.Migrations
{
   public interface ITestTaggregateTevent<out T> : ITaggregateTevent<T> where T : ITestTaggregateTevent;
   public interface ITestTaggregateTevent : ITaggregateTeventWithIdentity
   {
      ///<summary>A tevent that creates a <see cref="TestTaggregate"/>: the first in its history.</summary>
      interface Created : ITestTaggregateTevent, ITaggregateCreatedTevent
      {
         interface Ec1 : Created;
         interface Ec2 : Created;
         interface Ec3 : Created;
      }

      interface E1 : ITestTaggregateTevent;
      interface E2 : ITestTaggregateTevent;
      interface E3 : ITestTaggregateTevent;
      interface E4 : ITestTaggregateTevent;
      interface E5 : ITestTaggregateTevent;
      interface E6 : ITestTaggregateTevent;
      interface E7 : ITestTaggregateTevent;
      interface E8 : ITestTaggregateTevent;
      interface E9 : ITestTaggregateTevent;
      interface Ef : ITestTaggregateTevent;
   }

   public class TestTaggregateTevent<T>(T tevent) : TaggregateTevent<T>(tevent), ITestTaggregateTevent<T> where T : ITestTaggregateTevent;

   public abstract class TestTaggregateTevent : TaggregateTeventWithIdentity, ITestTaggregateTevent
   {
      protected TestTaggregateTevent() {}
      protected TestTaggregateTevent(EntityId taggregateId) : base(taggregateId) {}
   }

   namespace Tevents
   {
      ///<summary>A tevent that creates a <see cref="TestTaggregate"/>: the first in its history, carrying the id of the taggregate it creates.</summary>
      public abstract class EcAbstract : TestTaggregateTevent, ITestTaggregateTevent.Created
      {
         protected EcAbstract() {}
         protected EcAbstract(EntityId taggregateId) : base(taggregateId) {}
      }

      public class Ec1 : EcAbstract, ITestTaggregateTevent.Created.Ec1
      {
         [UsedImplicitly] public Ec1() {}
         [UsedImplicitly] public Ec1(EntityId taggregateId) : base(taggregateId) {}
      }

      // ReSharper disable ClassNeverInstantiated.Global
      class Ec2 : EcAbstract, ITestTaggregateTevent.Created.Ec2;
      class Ec3 : EcAbstract, ITestTaggregateTevent.Created.Ec3;
      public class E1 : TestTaggregateTevent, ITestTaggregateTevent.E1;
      public class E2 : TestTaggregateTevent, ITestTaggregateTevent.E2;
      public class E3 : TestTaggregateTevent, ITestTaggregateTevent.E3;
      public class E4 : TestTaggregateTevent, ITestTaggregateTevent.E4;
      public class E5 : TestTaggregateTevent, ITestTaggregateTevent.E5;
      public class E6 : TestTaggregateTevent, ITestTaggregateTevent.E6;
      public class E7 : TestTaggregateTevent, ITestTaggregateTevent.E7;
      public class E8 : TestTaggregateTevent, ITestTaggregateTevent.E8;
      public class E9 : TestTaggregateTevent, ITestTaggregateTevent.E9;

      public class Ef : TestTaggregateTevent, ITestTaggregateTevent.Ef;
      // ReSharper restore ClassNeverInstantiated.Global
   }

   public sealed class TestTaggregate : Taggregate<TestTaggregate, ITestTaggregateTevent, TestTaggregateTevent, ITestTaggregateTevent<ITestTaggregateTevent>, TestTaggregateTevent<TestTaggregateTevent>>
   {
      static readonly TeventRouting<TestTaggregate, ITestTaggregateTevent> Appliers = DeclareAppliers(it => it
        .For<ITestTaggregateTevent>(static (taggregate, tevent) => taggregate._history.Add(tevent)));

      protected override TeventRouting TeventAppliers => Appliers;

      public void Publish(params TestTaggregateTevent[] tevents) => tevents.ForEach(base.Publish);

      public TestTaggregate(TaggregateDependencies dependencies) : base(dependencies) {}

      ///<summary>A new taggregate, in no store, built with <paramref name="dependencies"/>, that has published a tevent of each of the<br/>
      /// <paramref name="tevents"/> types: see <see cref="PublishTeventsOfTypes"/>.</summary>
      public static TestTaggregate FromTevents(TaggregateDependencies dependencies, EntityId? id, IEnumerable<Type> tevents) =>
         new TestTaggregate(dependencies).PublishTeventsOfTypes(id, tevents);

      ///<summary>A new taggregate, created in <paramref name="taggregates"/>, that has published a tevent of each of the <paramref name="tevents"/><br/>
      /// types: see <see cref="PublishTeventsOfTypes"/>.</summary>
      public static TestTaggregate FromTevents(ITaggregateStoreUpdater taggregates, EntityId? id, IEnumerable<Type> tevents) =>
         taggregates.Create<TestTaggregate>().PublishTeventsOfTypes(id, tevents);

      ///<summary>Publishes on this new, empty instance a tevent of each of the <paramref name="tevents"/> types, in order. The first type is<br/>
      /// the <see cref="ITaggregateCreatedTevent"/> that creates it with the id <paramref name="id"/>, or a new id when that is null.</summary>
      public TestTaggregate PublishTeventsOfTypes(EntityId? id, IEnumerable<Type> tevents)
      {
         var types = tevents.ToList();
         var created = (TestTaggregateTevent)Activator.CreateInstance(types.First(), id ?? EntityId.New())._assert().NotNull();
         if(created is not ITaggregateCreatedTevent) throw new Exception($"First tevent must be {nameof(ITaggregateCreatedTevent)}");
         Publish([created, ..types.Skip(1).ToTevents()]);
         return this;
      }

      readonly List<ITestTaggregateTevent> _history = [];
      public IReadOnlyList<ITaggregateTeventWithIdentity> History => _history;
   }

   public static class TeventSequenceGenerator
   {
      internal static TestTaggregateTevent[] ToTevents(this IEnumerable<Type> types) => types.Select(Constructor.CreateInstance).Cast<TestTaggregateTevent>().ToArray();

      ///<summary>Instantiates each tevent type and wraps it in <see cref="TestTaggregateTevent{T}"/> - the wrapped form a tevent migration hands to <c>ITeventModifier</c>.</summary>
      public static ITaggregateTevent<ITaggregateTeventWithIdentity>[] ToWrappedTevents(this IEnumerable<Type> types) =>
         types.ToTevents().Select(tevent => TaggregateIdentifyingTevent.WrapIn(typeof(TestTaggregateTevent<>), tevent)).ToArray();
   }
}
