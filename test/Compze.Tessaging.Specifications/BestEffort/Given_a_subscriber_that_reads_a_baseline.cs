using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.BestEffort;

public class Given_a_subscriber_that_reads_a_baseline
{
   [PCT] public async Task every_registration_first_reads_after_the_publisher_installs_the_subscription()
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      (await topology.ReadPublisherAsync()).Must().Be(0);
      topology.Reads.TryRead(out _).Must().BeFalse();
      await topology.ConnectPublisherAsync();
      (await topology.NextReadAsync()).Must().Be(0);
      (await topology.OtherRegistration.Task.WaitAsync(BaselineTopology.WaitTimeout)).Must().Be(0);
      topology.UnrelatedRegistration.IsCompleted.Must().BeFalse();
      await topology.PublishAsync(1);
      (await topology.NextTeventAsync()).Must().Be(1);
   }

   [PCT] public Task a_publication_before_first_contact_that_commits_after_the_first_read_requests_a_second_read() =>
      CommitAcrossAttachmentAsync(initiallyKnown: false);

   [PCT] public Task a_detached_opt_out_peer_that_reattaches_before_commit_reads_the_last_change() =>
      CommitAcrossAttachmentAsync(initiallyKnown: true);

   [PCT] public async Task a_rolled_back_publication_straddling_attachment_leaves_the_baseline_current()
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      await Xunit.Assert.ThrowsAsync<PublicationRollbackException>(() => topology.Sending.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async work =>
      {
         await work.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new CountedPublication { Number = 1 });
         await topology.ConnectPublisherAsync();
         (await topology.NextReadAsync()).Must().Be(0);
         throw new PublicationRollbackException();
      }));
      (await topology.ReadPublisherAsync()).Must().Be(0);
      await topology.PublishAsync(2);
      (await topology.NextTeventAsync()).Must().Be(2);
      topology.Reads.TryRead(out _).Must().BeFalse();
   }

   sealed class PublicationRollbackException : Exception;

   static async Task CommitAcrossAttachmentAsync(bool initiallyKnown)
   {
      await using var topology = new BaselineTopology();
      await topology.StartAsync();
      if(initiallyKnown)
      {
         await topology.ConnectPublisherAsync();
         (await topology.NextReadAsync()).Must().Be(0);
         await topology.PublisherDiscovery.DiscoverAsync(topology.Sending);
      }

      await topology.Sending.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async work =>
      {
         var publication = new CountedPublication { Number = 1 };
         await work.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(publication);
         publication.PayloadReads.Must().Be(0);
         await topology.ConnectPublisherAsync();
         (await topology.NextReadAsync()).Must().Be(0);
         // The baseline tuery now sees the new state. Only the successful commit can request this second read.
         topology.State = 1;
      });
      (await topology.NextReadAsync()).Must().Be(1);
      topology.Tevents.TryRead(out _).Must().BeFalse();
   }
}
