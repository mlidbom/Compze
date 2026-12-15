using Compze.Internals.SystemBX.LinqBX;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.Teventive.TeventStore.Refactoring.Migrations;

namespace Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;

public class After<TTevent> : TeventMigration<ITestTaggregateTevent>
{
   readonly IEnumerable<Type> _insert;

#pragma warning disable CA1000 //rationale:violation-approved:Magnus-2026-12-09: The test DSL reads as a sentence: After<E1>.Insert<E3>() is "after E1, insert E3".
   public static After<TTevent> Insert<T1>() => new(EnumerableBX.OfTypes<T1>());
   // ReSharper disable once UnusedMember.Global todo:Write test that uses this. We should have a test replacing with a collection.
   public static After<TTevent> Insert<T1, T2>() => new(EnumerableBX.OfTypes<T1, T2>());
#pragma warning restore CA1000

   After(IEnumerable<Type> insert) : base(Guid.Parse("544C6694-7B29-4CC0-8DAA-6C50A5F28B70"), "After", "Long description of After") => _insert = insert;

   public override ISingleTaggregateInstanceHandlingTeventMigrator CreateSingleTaggregateInstanceHandlingMigrator() => new Inspector(_insert);

   class Inspector(IEnumerable<Type> insert) : ISingleTaggregateInstanceHandlingTeventMigrator
   {
      readonly IEnumerable<Type> _insert = insert;
      Type? _lastSeenTeventType;

      public void MigrateTevent(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent, ITeventModifier modifier)
      {
         if (_lastSeenTeventType == typeof(TTevent) && wrappedTevent.Tevent.GetType() != _insert.First())
         {
            modifier.InsertBefore(_insert.ToWrappedTevents());
         }

         _lastSeenTeventType = wrappedTevent.Tevent.GetType();
      }

   }
}
