using Compze.Abstractions;
using Compze.Must;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Tests.Infrastructure;
using Compze.xUnitBDD;
using Microsoft.Extensions.Time.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles
#pragma warning disable CA1812 //The tevent classes are instantiated by the specifications through the taggregate.

namespace Compze.Tests.Unit.CQRS.Taggregates.Clock;

///<summary>A taggregate built with the <see cref="TaggregateDependencies"/> of a container that registers a <see cref="FakeTimeProvider"/>,<br/>
/// which sets the end of a lease's term by the time it reads now, a term after it.</summary>
public class A_taggregate_whose_containers_clock_is_a_FakeTimeProvider : UniversalTestBase
{
   static readonly DateTimeOffset StartOfSecond = new(2031, 1, 1, 0, 0, 0, TimeSpan.Zero);

   ///<summary>Seven ticks, 700 nanoseconds, past <see cref="StartOfSecond"/>: less than a microsecond, which the time a taggregate reads<br/>
   /// leaves out.</summary>
   static readonly DateTimeOffset Start = StartOfSecond.AddTicks(7);

   static readonly TimeSpan Term = TimeSpan.FromDays(30);
   static readonly TimeSpan OneDay = TimeSpan.FromDays(1);
   readonly FakeTimeProvider _clock = new(Start);
   readonly Lease _lease;

   public A_taggregate_whose_containers_clock_is_a_FakeTimeProvider() => _lease = new Lease(ContainerTaggregateDependencies.FromClock(_clock));

   public class that_grants_a_lease : A_taggregate_whose_containers_clock_is_a_FakeTimeProvider
   {
      public that_grants_a_lease() => _lease.Grant(EntityId.New(), Term);

      [XF] public void the_lease_expires_a_term_after_the_clocks_time_cut_to_whole_microseconds() => _lease.ExpiresAt.Must().Be(StartOfSecond + Term);

      [XF] public void the_lease_expires_a_term_after_the_time_stamp_of_the_tevent_that_started_its_term() => _lease.ExpiresAt.Must().Be(_lease.TermStartedAt + Term);

      public class and_renews_it_after_the_clock_moves_a_day : that_grants_a_lease
      {
         public and_renews_it_after_the_clock_moves_a_day()
         {
            _clock.Advance(OneDay);
            _lease.Renew(Term);
         }

         [XF] public void the_lease_expires_a_term_after_the_moved_time_cut_to_whole_microseconds() => _lease.ExpiresAt.Must().Be(StartOfSecond + OneDay + Term);

         [XF] public void the_lease_expires_a_term_after_the_time_stamp_of_the_tevent_that_started_its_new_term() => _lease.ExpiresAt.Must().Be(_lease.TermStartedAt + Term);
      }
   }

   class Lease(TaggregateDependencies dependencies) : Taggregate<Lease, ILeaseTevent, LeaseTevent, ILeaseTevent<ILeaseTevent>, LeaseTevent<LeaseTevent>>(dependencies)
   {
      static readonly TeventRouting<Lease, ILeaseTevent> Appliers = DeclareAppliers(it => it
        .For<ILeaseTevent.ITermStarted>(static (lease, started) =>
         {
            lease.ExpiresAt = started.ExpiresAt;
            lease.TermStartedAt = started.UtcTimeStamp;
         }));

      protected override TeventRouting TeventAppliers => Appliers;

      ///<summary>When the lease's current term ends.</summary>
      internal DateTimeOffset ExpiresAt { get; private set; }

      ///<summary>When the lease's current term started: the time stamp of the tevent that started it.</summary>
      internal DateTimeOffset TermStartedAt { get; private set; }

      internal void Grant(EntityId id, TimeSpan term) => Publish(new LeaseTevent.Granted(id, UtcNow + term));

      internal void Renew(TimeSpan term) => Publish(new LeaseTevent.Renewed(Id, UtcNow + term));
   }

   interface ILeaseTevent : ITaggregateTevent
   {
      ///<summary>A term of the lease started, which ends at <see cref="ExpiresAt"/>.</summary>
      interface ITermStarted : ILeaseTevent
      {
         DateTimeOffset ExpiresAt { get; }
      }

      interface IGranted : ITermStarted, ITaggregateCreatedTevent;
      interface IRenewed : ITermStarted;
   }

   interface ILeaseTevent<out TTevent> : ITaggregateTevent<TTevent> where TTevent : ILeaseTevent;

   abstract class LeaseTevent : TaggregateTevent, ILeaseTevent
   {
      LeaseTevent(EntityId leaseId) : base(leaseId) {}

      internal sealed class Granted(EntityId leaseId, DateTimeOffset expiresAt) : LeaseTevent(leaseId), ILeaseTevent.IGranted
      {
         public DateTimeOffset ExpiresAt { get; } = expiresAt;
      }

      internal sealed class Renewed(EntityId leaseId, DateTimeOffset expiresAt) : LeaseTevent(leaseId), ILeaseTevent.IRenewed
      {
         public DateTimeOffset ExpiresAt { get; } = expiresAt;
      }
   }

   // ReSharper disable once ClassNeverInstantiated.Local The taggregate wraps each tevent it publishes in it, by reflection.
   class LeaseTevent<TTevent>(TTevent tevent) : TaggregateTevent<TTevent>(tevent), ILeaseTevent<TTevent> where TTevent : ILeaseTevent;
}
