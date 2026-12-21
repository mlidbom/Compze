using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;

///<summary>Two running editors serve the same tueries and tommands, each an <see cref="IEndpointAddressedTypermediaTessage"/>, and a<br/>
/// third endpoint knows both editors. Whoever navigates takes the tueries and tommands from the resources, and each goes to the<br/>
/// editor whose resource it was taken from.</summary>
public abstract class Given_two_endpoints_serving_the_same_endpoint_addressed_API : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly EditorEndpointDeclaration<FirstEditor> _firstEditor = new();
   readonly EditorEndpointDeclaration<SecondEditor> _secondEditor = new();
   readonly BestEffortEndpoint _firstEditorEndpoint;
   readonly BestEffortEndpoint _secondEditorEndpoint;
   readonly BestEffortEndpoint _directoryEndpoint;

   protected Given_two_endpoints_serving_the_same_endpoint_addressed_API()
   {
      _firstEditorEndpoint = _host.RegisterEndpoint(_firstEditor);
      _secondEditorEndpoint = _host.RegisterEndpoint(_secondEditor);
      _directoryEndpoint = _host.RegisterEndpoint(new EditorDirectoryEndpointDeclaration());
   }

   static EditorResource First => EditorEndpointDeclaration<FirstEditor>.Resource;
   static EditorResource Second => EditorEndpointDeclaration<SecondEditor>.Resource;

   protected IRemotableTypermediaNavigator Navigator { get; private set; } = null!;

   protected abstract Task<IRemotableTypermediaNavigator> CreateNavigatorAsync();

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      Navigator = await CreateNavigatorAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   async Task AssertTueriesAndTommandsReachTheEditorTheyWereTakenFromAsync()
   {
      (await Navigator.GetAsync(First.Document("a.md"))).Editor.Must().Be(FirstEditor.Name);
      var opened = await Navigator.PostAsync(Second.OpenDocument("b.md"));
      opened.Editor.Must().Be(SecondEditor.Name);
      await Navigator.PostAsync(opened.Show());
      (await Navigator.PostAsync(opened.Print())).Editor.Must().Be(SecondEditor.Name);
      await Navigator.PostAsync(opened.Close());
      AssertHandled();
   }

   void AssertTueriesAndTommandsReachTheEditorTheyWereTakenFrom()
   {
      Navigator.Get(First.Document("a.md")).Editor.Must().Be(FirstEditor.Name);
      var opened = Navigator.Post(Second.OpenDocument("b.md"));
      opened.Editor.Must().Be(SecondEditor.Name);
      Navigator.Post(opened.Show());
      Navigator.Post(opened.Print()).Editor.Must().Be(SecondEditor.Name);
      Navigator.Post(opened.Close());
      AssertHandled();
   }

   void AssertHandled()
   {
      _firstEditor.Handled.Must().SequenceEqual(["get a.md"]);
      _secondEditor.Handled.Must().SequenceEqual(["open b.md", "show b.md", "print b.md", "close b.md"]);
   }

   async Task AssertANavigationFromTheDirectoryReachesTheEditorItChoosesAsync()
   {
      var openInSecondEditor = NavigationSpecification.Get(new RunningEditorsTuery())
                                                      .Post(running => running.Editor(SecondEditor.Name).OpenDocument("c.md"))
                                                      .Post(document => document.Print());
      var printed = await Navigator.NavigateAsync(openInSecondEditor);
      printed.Editor.Must().Be(SecondEditor.Name);
      printed.Path.Must().Be("c.md");
      _firstEditor.Handled.Must().BeEmpty();
   }

   public class navigated_by_an_endpoint_that_serves_none_of_its_types : Given_two_endpoints_serving_the_same_endpoint_addressed_API
   {
      protected override Task<IRemotableTypermediaNavigator> CreateNavigatorAsync() => Task.FromResult(_directoryEndpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>());

      [PCT] public async Task each_tuery_and_tommand_is_handled_only_by_the_editor_it_was_taken_from() => await AssertTueriesAndTommandsReachTheEditorTheyWereTakenFromAsync();
      [PCT] public void so_is_each_sent_synchronously() => AssertTueriesAndTommandsReachTheEditorTheyWereTakenFrom();
      [PCT] public async Task a_navigation_from_the_directory_reaches_the_editor_it_chooses_without_naming_an_endpoint() => await AssertANavigationFromTheDirectoryReachesTheEditorItChoosesAsync();

      [PCT] public async Task readiness_for_its_types_does_not_wait_for_all_but_one_of_the_endpoints_to_stop() =>
         await _directoryEndpoint.AwaitReadinessAsync(ReadinessTypes.From(typeof(DocumentTuery), typeof(OpenDocumentTommand)));
   }

   ///<summary>The navigating endpoint handles the types itself: a type it handles that isn't addressed never leaves it.</summary>
   public class navigated_by_one_of_them : Given_two_endpoints_serving_the_same_endpoint_addressed_API
   {
      protected override Task<IRemotableTypermediaNavigator> CreateNavigatorAsync() => Task.FromResult(_firstEditorEndpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>());

      [PCT] public async Task each_tuery_and_tommand_is_handled_only_by_the_editor_it_was_taken_from() => await AssertTueriesAndTommandsReachTheEditorTheyWereTakenFromAsync();
      [PCT] public void so_is_each_sent_synchronously() => AssertTueriesAndTommandsReachTheEditorTheyWereTakenFrom();
      [PCT] public async Task a_navigation_from_the_directory_reaches_the_editor_it_chooses_without_naming_an_endpoint() => await AssertANavigationFromTheDirectoryReachesTheEditorItChoosesAsync();
   }

   public class navigated_by_a_pure_client_connected_to_all_the_endpoints : Given_two_endpoints_serving_the_same_endpoint_addressed_API
   {
      TypermediaClient _client = null!;

      protected override async Task<IRemotableTypermediaNavigator> CreateNavigatorAsync()
      {
         _client = MatrixTypermediaClient.Build(registrar => registrar.RequireTessagingSpecificationTypeMappings());
         foreach(var address in (EndpointAddress[])[_firstEditorEndpoint.Address!, _secondEditorEndpoint.Address!, _directoryEndpoint.Address!])
            await _client.ConnectAsync(address);
         return _client.Navigator;
      }

      protected override async Task DisposeAsyncInternal()
      {
         await _client.DisposeAsync();
         await base.DisposeAsyncInternal();
      }

      [PCT] public async Task each_tuery_and_tommand_is_handled_only_by_the_editor_it_was_taken_from() => await AssertTueriesAndTommandsReachTheEditorTheyWereTakenFromAsync();
      [PCT] public void so_is_each_sent_synchronously() => AssertTueriesAndTommandsReachTheEditorTheyWereTakenFrom();
      [PCT] public async Task a_navigation_from_the_directory_reaches_the_editor_it_chooses_without_naming_an_endpoint() => await AssertANavigationFromTheDirectoryReachesTheEditorItChoosesAsync();

      [PCT] public async Task a_tommand_taken_from_an_editor_before_it_restarts_reaches_it_at_its_new_address()
      {
         var opened = await Navigator.PostAsync(Second.OpenDocument("b.md"));
         await _secondEditorEndpoint.StopAsync();

         await using var restartedHost = MatrixEndpointHost.Create();
         var restartedEditor = new EditorEndpointDeclaration<SecondEditor>();
         var restartedEndpoint = restartedHost.RegisterEndpoint(restartedEditor);
         await restartedHost.StartAsync();
         await _client.ConnectAsync(restartedEndpoint.Address!);

         await Navigator.PostAsync(opened.Close());
         restartedEditor.Handled.Must().SequenceEqual(["close b.md"]);
      }

      [PCT] public async Task a_tommand_addressed_to_an_endpoint_it_is_not_connected_to_fails_at_once_naming_that_endpoint()
      {
         var unknownEndpoint = EndpointId.New();
         (await InvokingAsync(() => Navigator.PostAsync(new CloseDocumentTommand(unknownEndpoint, "a.md"))).Must().ThrowAsync<NoHandlerForTypermediaTypeException>())
           .Which.Message.Must().Contain(unknownEndpoint.ToString());
      }
   }
}
