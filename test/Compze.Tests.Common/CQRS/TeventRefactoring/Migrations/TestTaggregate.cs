using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

// ReSharper disable ClassNeverInstantiated.Global
#pragma warning  disable CA1812 // Avoid uninstantiated internal classes # used via reflection

namespace Compze.Tests.Common.CQRS.TeventRefactoring.Migrations
{
   public interface ITestTaggregateTevent<out T> : ITaggregateTevent<T> where T : ITestTaggregateTevent;
   public interface ITestTaggregateTevent : ITaggregateTeventWithIdentity;

   public class TestTaggregateTevent<T>(T tevent) : TaggregateTevent<T>(tevent), ITestTaggregateTevent<T> where T : ITestTaggregateTevent;

   public abstract class TestTaggregateTevent : TaggregateTeventWithIdentity, ITestTaggregateTevent
   {
      protected TestTaggregateTevent() {}
      protected TestTaggregateTevent(EntityId taggregateId) : base(taggregateId) {}
   }

   namespace Tevents
   {
      ///<summary>A tevent that creates a <see cref="TestTaggregate"/>: the first in its history, carrying the id of the taggregate it creates.</summary>
      public abstract class EcAbstract : TestTaggregateTevent, ITaggregateCreatedTevent
      {
         protected EcAbstract() {}
         protected EcAbstract(EntityId taggregateId) : base(taggregateId) {}
      }

      public class Ec1 : EcAbstract
      {
         [UsedImplicitly] public Ec1() {}
         [UsedImplicitly] public Ec1(EntityId taggregateId) : base(taggregateId) {}
      }

      // ReSharper disable ClassNeverInstantiated.Global
      class Ec2 : EcAbstract;
      class Ec3 : EcAbstract;
      public class E1 : TestTaggregateTevent;
      public class E2 : TestTaggregateTevent;
      public class E3 : TestTaggregateTevent;
      public class E4 : TestTaggregateTevent;
      public class E5 : TestTaggregateTevent;
      public class E6 : TestTaggregateTevent;
      public class E7 : TestTaggregateTevent;
      public class E8 : TestTaggregateTevent;
      public class E9 : TestTaggregateTevent;

      public class Ef : TestTaggregateTevent;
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
