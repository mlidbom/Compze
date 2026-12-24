using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Teventive;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using JetBrains.Annotations;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>A user whose email change is a tevent of each shape a consumer may give a tevent class, read back once the tevent store's cache<br/>
/// of histories is cleared: so the tevent is read back from what the database holds, as after a restart.</summary>
public class When_a_users_email_change_is_read_back_from_the_tevent_stores_database : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly EntityId _userId = EntityId.New();

   protected When_a_users_email_change_is_read_back_from_the_tevent_stores_database()
   {
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             declareTeventStoreTaggregates: store => store.Taggregate(dependencies => new UserChangingItsEmailWithAnyTevent(dependencies)));
      _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().Create<UserChangingItsEmailWithAnyTevent>().Register("registered@example.com", "password", _userId));
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   ///<summary>The user's email as read back from the database, after a unit of work changes it with <paramref name="emailChange"/>.</summary>
   string ReadEmailAfterChange(UserTevent emailChange)
   {
      _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().GetForUpdate<UserChangingItsEmailWithAnyTevent>(_userId).ChangeEmailWith(emailChange));
      _container.RootResolver.Resolve<ITeventCache>().Clear();
      return _container.RootResolver.Resolve<ITaggregateStoreReader>().Get<UserChangingItsEmailWithAnyTevent>(_userId).Email;
   }

   public class stored_in_a_property_with_a_private_setter : When_a_users_email_change_is_read_back_from_the_tevent_stores_database
   {
      readonly string _emailReadBack;
      public stored_in_a_property_with_a_private_setter() => _emailReadBack = ReadEmailAfterChange(new UserChangedEmail("changed@example.com"));

      [PCT] public void the_user_has_the_changed_email() => _emailReadBack.Must().Be("changed@example.com");
   }

   public class stored_in_a_get_only_property_set_by_a_constructor_parameter_of_its_name : When_a_users_email_change_is_read_back_from_the_tevent_stores_database
   {
      readonly string _emailReadBack;
      public stored_in_a_get_only_property_set_by_a_constructor_parameter_of_its_name() => _emailReadBack = ReadEmailAfterChange(new EmailChangeSetByAConstructorParameterOfItsName("changed@example.com"));

      [PCT] public void the_user_has_the_changed_email() => _emailReadBack.Must().Be("changed@example.com");
   }

   public class stored_in_a_get_only_property_set_by_a_constructor_parameter_of_another_name : When_a_users_email_change_is_read_back_from_the_tevent_stores_database
   {
      readonly string _emailReadBack;
      public stored_in_a_get_only_property_set_by_a_constructor_parameter_of_another_name() => _emailReadBack = ReadEmailAfterChange(new EmailChangeSetByAConstructorParameterOfAnotherName("changed@example.com"));

      [PCT] public void the_user_has_the_changed_email() => _emailReadBack.Must().Be("changed@example.com");
   }

   public class stored_in_a_get_only_property_of_a_class_with_a_private_parameterless_constructor : When_a_users_email_change_is_read_back_from_the_tevent_stores_database
   {
      readonly string _emailReadBack;
      public stored_in_a_get_only_property_of_a_class_with_a_private_parameterless_constructor() => _emailReadBack = ReadEmailAfterChange(new EmailChangeWithAPrivateParameterlessConstructor("changed@example.com"));

      [PCT] public void the_user_has_the_changed_email() => _emailReadBack.Must().Be("changed@example.com");
   }

   ///<summary>A <see cref="User"/> that changes its email with whichever tevent it is given.</summary>
   internal class UserChangingItsEmailWithAnyTevent : User
   {
      public UserChangingItsEmailWithAnyTevent(TaggregateDependencies dependencies) : base(dependencies) {}

      static readonly TeventRouting<UserChangingItsEmailWithAnyTevent, IUserTevent> UserChangingItsEmailWithAnyTeventAppliers = Appliers.Extend<UserChangingItsEmailWithAnyTevent>(_ => {});
      protected override TeventRouting TeventAppliers => UserChangingItsEmailWithAnyTeventAppliers;

      public void ChangeEmailWith(UserTevent emailChange) => Publish(emailChange);
   }

   internal class EmailChangeSetByAConstructorParameterOfItsName(string email) : UserTevent, IUserTevent.ChangedEmail
   {
      public string Email { get; } = email;
   }

   internal class EmailChangeSetByAConstructorParameterOfAnotherName(string newEmail) : UserTevent, IUserTevent.ChangedEmail
   {
      public string Email { get; } = newEmail;
   }

   internal class EmailChangeWithAPrivateParameterlessConstructor : UserTevent, IUserTevent.ChangedEmail
   {
      [UsedImplicitly] EmailChangeWithAPrivateParameterlessConstructor() => Email = ""; //The constructor the serializer uses.
      public EmailChangeWithAPrivateParameterlessConstructor(string newEmail) => Email = newEmail;

      public string Email { get; }
   }
}
