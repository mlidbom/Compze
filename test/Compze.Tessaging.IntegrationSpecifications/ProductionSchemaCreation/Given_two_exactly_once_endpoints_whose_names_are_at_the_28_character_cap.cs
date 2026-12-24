using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Sql.Testing;
using Compze.Tessaging.Tests.Infrastructure.Matrix;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.ProductionSchemaCreation;

///<summary>Two exactly-once endpoints, each on a domain database of its own, whose names are 28 characters long, the most an<br/>
/// exactly-once endpoint's name may have. Each of an endpoint's tables in its database is named after it, as are their<br/>
/// constraints and indexes: the longest such identifiers, such as <c>IX_EndpointWhoseNameIsAtTheCap1_OutboxTessages_Unique_TessageId</c>,<br/>
/// are 63 characters long, PostgreSQL's limit, and one short of MySQL's.</summary>
public class Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create(TestDatabaseSchemas.CreatedByUsers);
   readonly IThreadGate _secondHandlerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "SecondHandler");
   readonly IThreadGate _firstReplyHandlerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "FirstReplyHandler");
   readonly ExactlyOnceEndpoint _first;
   readonly ExactlyOnceEndpoint _second;

   public Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap()
   {
      _first = _host.RegisterEndpoint(new FirstEndpointDeclaration(_firstReplyHandlerGate));
      _second = _host.RegisterEndpoint(new SecondEndpointDeclaration(_secondHandlerGate));
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public async Task a_tommand_the_first_sends_the_second_is_handled_there_and_the_reply_comes_back()
   {
      await _first.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new SecondEndpointTommand());
      await _secondHandlerGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));

      await _second.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FirstEndpointReplyTommand());
      await _firstReplyHandlerGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
   }

   ///<summary>Handles <see cref="FirstEndpointReplyTommand"/>.</summary>
   class FirstEndpointDeclaration : ExactlyOnceEndpointDeclaration<FirstEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "EndpointWhoseNameIsAtTheCap1";
      public static EndpointId Id { get; } = new(Guid.Parse("CDBA554C-DB0C-4C58-A250-A3B750C22E96"));

      readonly IThreadGate _replyHandlerGate;
      internal FirstEndpointDeclaration(IThreadGate replyHandlerGate) => _replyHandlerGate = replyHandlerGate;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((FirstEndpointReplyTommand _) => _replyHandlerGate.AwaitPassThroughAsync());
   }

   ///<summary>Handles <see cref="SecondEndpointTommand"/>.</summary>
   class SecondEndpointDeclaration : ExactlyOnceEndpointDeclaration<SecondEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "EndpointWhoseNameIsAtTheCap2";
      public static EndpointId Id { get; } = new(Guid.Parse("537755E7-78DE-41B8-B0AB-E33613D8C156"));

      readonly IThreadGate _handlerGate;
      internal SecondEndpointDeclaration(IThreadGate handlerGate) => _handlerGate = handlerGate;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((SecondEndpointTommand _) => _handlerGate.AwaitPassThroughAsync());
   }

   public class SecondEndpointTommand : Remotable.ExactlyOnce.Tommand;

   public class FirstEndpointReplyTommand : Remotable.ExactlyOnce.Tommand;
}
