using Compze.Tests.Infrastructure;
using Compze.Internals.SystemCE.ReactiveCE;
using Compze.xUnitBDD;
using Compze.Abstractions;
using Compze.Must;

using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Unit.CQRS.Taggregates;

public class TaggregateTests : UniversalTestBase
{
   ///<summary>Only a taggregate class constructs its base class: code outside one can't write <c>new Taggregate&lt;...&gt;()</c>.</summary>
   [XF]
   public void The_taggregate_base_class_has_no_public_constructor() =>
      typeof(Taggregate<User, IUserTevent, UserTevent, IUserTevent<IUserTevent>, UserTevent<UserTevent>>).GetConstructors().Must().BeEmpty();

   [XF]
   public void VersionIncreasesWithEachAppliedTevent()
   {
      var user = new User(ContainerTaggregateDependencies.WithTheSystemClock);
      user.Version.Must().Be(0);

      user.Register("email", "password", EntityId.New());
      user.Version.Must().Be(1);

      user.ChangeEmail("NewEmail");
      user.Version.Must().Be(2);

      user.ChangePassword("NewPassword");
      user.Version.Must().Be(3);
   }

   [XF]
   public void When_Raising_tevent_that_triggers_another_tevent_both_tevents_are_outputted_on_the_observable_only_after_the_triggered_tevent_and_in_the_raised_order()
   {
      var taggregate = new CascadingTeventsTaggregate(ContainerTaggregateDependencies.WithTheSystemClock);
      var receivedTevents = new List<ITaggregateTevent>();
      using(((ITaggregate)taggregate).TeventStream.Subscribe(wrappedTevent =>
            {
               receivedTevents.Add(wrappedTevent.Tevent);
               taggregate.TriggeringTeventApplied.Must()
                         .BeTrue();
               taggregate.TriggeredTeventApplied.Must()
                         .BeTrue();
            }))
      {
         taggregate.RaiseTriggeringTevent();
      }

      receivedTevents.Count.Must().Be(2);
      receivedTevents[0].GetType().Must().Be(typeof(CascadingTevent.Triggering));
      receivedTevents[1].GetType().Must().Be(typeof(CascadingTevent.Triggered));
   }

   class CascadingTeventsTaggregate : Taggregate<CascadingTeventsTaggregate, ICascadingTevent, CascadingTevent, ICascadingTevent<ICascadingTevent>, CascadingTevent<CascadingTevent>>
   {
      public CascadingTeventsTaggregate(TaggregateDependencies dependencies) : base(dependencies) {}

      static readonly TeventRouting<CascadingTeventsTaggregate, ICascadingTevent> Appliers = DeclareAppliers(it => it
        .For<ICascadingTevent.Triggering>(static (taggregate, _) => taggregate.TriggeringTeventApplied = true)
        .For<ICascadingTevent.Triggered>(static (taggregate, _) => taggregate.TriggeredTeventApplied = true));

      static readonly TeventRouting<CascadingTeventsTaggregate, ICascadingTevent> Handlers = DeclareHandlers(it => it
        .For<ICascadingTevent.Triggering>(static (taggregate, _) => taggregate.Publish(new CascadingTevent.Triggered())));

      protected override TeventRouting TeventAppliers => Appliers;
      protected override TeventRouting TeventHandlers => Handlers;

      public bool TriggeredTeventApplied { get; private set; }
      public bool TriggeringTeventApplied { get; private set; }
      public void RaiseTriggeringTevent() => Publish(new CascadingTevent.Triggering());
   }

   interface ICascadingTevent : ITaggregateTevent
   {
      interface Triggering : ICascadingTevent, ITaggregateCreatedTevent;
      interface Triggered : ICascadingTevent;
   }

   interface ICascadingTevent<out T> : ITaggregateTevent<T> where T : ICascadingTevent;

   abstract class CascadingTevent : TaggregateTevent, ICascadingTevent
   {
      protected CascadingTevent() {}
      CascadingTevent(EntityId taggregateId) : base(taggregateId) {}

      internal class Triggering() : CascadingTevent(EntityId.New()), ICascadingTevent.Triggering;
      internal class Triggered : CascadingTevent, ICascadingTevent.Triggered;
   }

   class CascadingTevent<T>(T tevent) : TaggregateTevent<T>(tevent), ICascadingTevent<T> where T : ICascadingTevent;
}
