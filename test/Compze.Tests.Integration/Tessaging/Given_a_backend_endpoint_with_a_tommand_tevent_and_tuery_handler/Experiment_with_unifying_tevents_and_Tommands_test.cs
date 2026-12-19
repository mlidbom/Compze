using Compze.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Abstractions;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Wiring;

// ReSharper disable MemberCanBeInternal for testing
#pragma warning disable CA1724 // Type names should not match namespaces

using Compze.TypeIdentifiers.DependencyInjection;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class Experiment_with_unifying_tevents_and_tommands_test : UniversalTestBase
{
   readonly TestingEndpointHost _host;

   IScopeFactory _userDomainScopeFactory = null!;
   TypermediaClient _client = null!;
   readonly ExactlyOnceEndpoint _userManagementDomainEndpoint;

   public Experiment_with_unifying_tevents_and_tommands_test()
   {
      _host = CurrentTestsEndpointHost.Create();
      _userManagementDomainEndpoint = _host.RegisterEndpoint(new UserManagementDomainEndpointDeclaration());
   }

   class UserManagementDomainEndpointDeclaration : ExactlyOnceEndpointDeclaration<UserManagementDomainEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "UserManagementDomain";
      public static EndpointId Id => new(Guid.Parse("A4A2BA96-8D82-47AC-8A1B-38476C7B5D5D"));

      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireIntegrationTestTypeMappings();
         registrar.RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>();
      }

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IUserTevent.UserRegistered _) => {});

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((GetUserTuery tuery, ITeventStoreReader teventReader) => new UserResource(teventReader.GetHistory(tuery.UserId)));

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((UserRegistrarTommand.RegisterUserTypermediaTommand typermediaTommand, ITaggregateStoreUpdater store) =>
          {
             UserTaggregate.Register(store, typermediaTommand);
             return new RegisterUserResult(typermediaTommand.UserId);
          });

      //The tevent store's components without its typermedia surface: this experiment reads and saves through the store
      //abstractions directly, so only the store registration itself is declared - the general Declare override's job.
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) =>
         endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new UserTaggregate(dependencies)).Taggregate(dependencies => new UserRegistrarTaggregate(dependencies)));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();

      //The user's resource holds its tevents, of Compze.Teventive's types, so the client maps them, as the endpoint does.
      _client = await CurrentTestsTypermediaClient.ConnectToAsync(_userManagementDomainEndpoint.Address!,
                                                     registrar => registrar.RequireIntegrationTestTypeMappings()
                                                                           .RequireMappedTypesFromAssemblyContaining<ITaggregateTevent>());

      _userDomainScopeFactory = _userManagementDomainEndpoint.ServiceLocator.Resolve<IScopeFactory>();

      _userDomainScopeFactory.ExecuteUnitOfWork(unitOfWork => UserRegistrarTaggregate.Create(unitOfWork.TaggregateStoreUpdater()));
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _client.DisposeAsync();
      await _host.DisposeAsync();
   }

   [PCT] public void Can_register_user_and_fetch_user_resource()
   {
      var registrationResult = UserRegistrarTaggregate.RegisterUser(_client.Navigator);

      var user = _client.Navigator.Get(registrationResult.UserLink);

      user.Must().NotBeNull();
      user.History.Count().Must().Be(1);
   }

   public interface IUserTevent<out T> : ITaggregateTevent<T> where T : IUserTevent;
   public interface IUserTevent : ITaggregateTeventWithIdentity, IExactlyOnceTevent
   {
      public interface UserRegistered : IUserTevent, ITaggregateCreatedTevent;
   }

   public class UserTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IUserTevent<T> where T : IUserTevent;
   public class UserTevent : TaggregateTeventWithIdentity, IUserTevent
   {
      UserTevent(EntityId taggregateId) : base(taggregateId) {}

      public class UserRegisteredTevent(EntityId userId) : UserTevent(userId), IUserTevent.UserRegistered;
   }

   public static class UserRegistrarTommand
   {
      public class RegisterUserTypermediaTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<RegisterUserResult>
      {
         public EntityId UserId { get; private set; } = EntityId.New();

         RegisterUserTypermediaTommand() {}

         internal static RegisterUserTypermediaTommand Create() => new() { Id = TessageId.New() };
      }
   }

   public interface IUserRegistrarTevent<out T> : ITaggregateTevent<T> where T : IUserRegistrarTevent;
   public interface IUserRegistrarTevent : ITaggregateTeventWithIdentity
   {
      public interface Created : IUserRegistrarTevent, ITaggregateCreatedTevent;
   }

   public class UserRegistrarTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IUserRegistrarTevent<T> where T : IUserRegistrarTevent;

   public class UserRegistrarTevent : TaggregateTeventWithIdentity, IUserRegistrarTevent
   {
      UserRegistrarTevent(EntityId taggregateId) : base(taggregateId) {}

      public class Created() : UserRegistrarTevent(UserRegistrarTaggregate.SingletonId), IUserRegistrarTevent.Created;
   }

   public sealed class UserRegistrarTaggregate : Taggregate<UserRegistrarTaggregate, IUserRegistrarTevent, UserRegistrarTevent, IUserRegistrarTevent<IUserRegistrarTevent>, UserRegistrarTevent<UserRegistrarTevent>>
   {
      //This test taggregate maintains no state, so no tevent has an applier.
      static readonly TeventRouting<UserRegistrarTaggregate, IUserRegistrarTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IUserRegistrarTevent>());

      protected override TeventRouting TeventAppliers => Appliers;

      internal static readonly EntityId SingletonId = new(Guid.Parse("5C400DD9-50FB-40C7-8A13-265005588AED"));

      internal static UserRegistrarTaggregate Create(ITaggregateStoreUpdater taggregates)
      {
         var registrar = taggregates.Create<UserRegistrarTaggregate>();
         registrar.Publish(new UserRegistrarTevent.Created());
         return registrar;
      }

      internal UserRegistrarTaggregate(TaggregateDependencies dependencies) : base(dependencies) {}

      internal static RegisterUserResult RegisterUser(IRemotableTypermediaNavigator navigator) => UserRegistrarTommand.RegisterUserTypermediaTommand.Create().PostOn(navigator);
   }

   public sealed class UserTaggregate : Taggregate<UserTaggregate, IUserTevent, UserTevent, IUserTevent<IUserTevent>, UserTevent<UserTevent>>
   {
      //This test taggregate maintains no state, so no tevent has an applier.
      static readonly TeventRouting<UserTaggregate, IUserTevent> Appliers = DeclareAppliers(it => it.IgnoreUnhandled<IUserTevent>());

      protected override TeventRouting TeventAppliers => Appliers;

      internal UserTaggregate(TaggregateDependencies dependencies) : base(dependencies) {}

      internal static UserTaggregate Register(ITaggregateStoreUpdater taggregates, UserRegistrarTommand.RegisterUserTypermediaTommand typermediaTommand)
      {
         var registered = taggregates.Create<UserTaggregate>();
         registered.Publish(new UserTevent.UserRegisteredTevent(typermediaTommand.UserId));
         return registered;
      }
   }

   public class GetUserTuery(EntityId userId) : Remotable.NonTransactional.Tueries.Tuery<UserResource>
   {
      public EntityId UserId { get; private set; } = userId;
   }

   public class UserResource(IEnumerable<ITaggregateTevent<ITaggregateTevent>> history)
   {
      public IEnumerable<ITaggregateTevent<ITaggregateTevent>> History { get; } = history;
   }

   public class RegisterUserResult(EntityId userId)
   {
      public GetUserTuery UserLink { get; private set; } = new(userId);
   }
}
