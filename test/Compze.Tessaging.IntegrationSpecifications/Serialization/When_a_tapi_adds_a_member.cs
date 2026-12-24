using System.Text.Json;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using static Compze.Tessaging.IntegrationSpecifications.Serialization.RunTapi;
using Compze.UnitOfWork;

namespace Compze.Tessaging.IntegrationSpecifications.Serialization;

public class When_a_tapi_adds_a_member : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly ExactlyOnceEndpoint _newer;
   readonly ExactlyOnceEndpoint _older;
   readonly Subscriber _subscriber = new();

   public When_a_tapi_adds_a_member()
   {
      _newer = BuildWithNewerTapi(() => _host.RegisterEndpoint(new Publisher()));
      _older = _host.RegisterEndpoint(_subscriber);
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public async Task the_older_client_reads_the_members_it_knows_in_each_result_and_the_extension_data_it_requested()
   {
      var runs = await _older.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new Older.Runs());
      runs.Select(it => it.Number).Must().SequenceEqual([17, 18]);
      runs[0].Details.Extra["Queue"].GetString().Must().Be("builds");
   }

   [PCT] public async Task the_older_subscriber_handles_the_exactly_once_tevent()
   {
      await _newer.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new Newer.Completed { Number = 17, Worker = "Ada" });
      (await _subscriber.Completed.Task.WaitAsync(TimeSpan.FromSeconds(15))).Must().Be(17);
   }

   [PCT] public async Task sending_the_result_back_omits_the_skipped_member_but_preserves_explicit_extension_data()
   {
      var client = _older.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
      var run = (await client.GetAsync(new Older.Runs()))[0];
      run.Details.Extra["Queue"] = JsonElement.Parse("\"urgent\"");
      var receipt = await client.PostAsync(new Older.Report(run));
      receipt.Number.Must().Be(17);
      receipt.Details.Extra["Queue"].GetString().Must().Be("urgent");
   }

   [PCT] public async Task the_older_subscriber_handles_the_best_effort_tevent()
   {
      await _newer.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new Newer.Progress { Percent = 75, Worker = "Ada" });
      (await _subscriber.Progress.Task.WaitAsync(TimeSpan.FromSeconds(15))).Must().Be(75);
   }

   [PCT] public async Task the_older_endpoint_reports_to_the_caller_which_tuery_member_it_rejected()
   {
      var caller = _newer.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
      var rejection = await InvokingAsync(() => caller.GetAsync(new Newer.Find { Worker = "Ada" })).Must().ThrowAsync<TessageNotExecutedException>();
      rejection.Which.Message.Must().Contain("Worker");
   }

   [PCT] public async Task the_older_endpoint_reports_to_the_caller_which_tommand_member_it_rejected()
   {
      var caller = _newer.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
      var rejection = await InvokingAsync(() => caller.PostAsync(new Newer.Cancel { Worker = "Ada" })).Must().ThrowAsync<TessageNotExecutedException>();
      rejection.Which.Message.Must().Contain("Worker");
   }

   [PCT] public async Task the_older_inbox_marks_the_durable_tommand_failed()
   {
      await _newer.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new Newer.Archive { Worker = "Ada" });
      var failure = await _host.AwaitHandlingFailureAsync<Older.Archive>();
      failure.Exception.Message.Must().Contain("Worker");
   }

   sealed class Publisher : ExactlyOnceEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => "RunPublisher";
      public static EndpointId Id { get; } = new(Guid.Parse("14fc7651-50e1-46a9-839c-c5c01c788886"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery((Newer.Runs _) => new Newer.Run[] { new(17, "Ada"), new(18, "Bea") });
      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) =>
         handle.ForTommand((Newer.Report report) =>
         {
            report.Run.Worker.Must().BeNull();
            return report.Run;
         });
   }

   sealed class Subscriber : ExactlyOnceEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      public static string Name => "RunSubscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("bb7ac3d7-a243-411f-b182-32b4faf92c4b"));
      internal TaskCompletionSource<int> Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource<int> Progress { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) =>
         handle.ForTevent((IRunCompleted it, IUnitOfWorkResolver _) => Completed.SetResult(it.Number));
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent((IRunProgress it) => Progress.SetResult(it.Percent));
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((Older.Find _) => "all");
      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle.ForTommand((Older.Cancel _) => {});
      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) =>
         handle.ForTommand((Older.Archive _, IUnitOfWorkResolver _) => Task.CompletedTask);
   }
}
