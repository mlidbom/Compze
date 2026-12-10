using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TaggregateStores;
using JetBrains.Annotations;

namespace Compze.Tests.Integration.CQRS;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

class User : Taggregate<User, IUserTevent, UserTevent, IUserTevent<IUserTevent>, UserTevent<UserTevent>>
{
   public User(TaggregateDependencies dependencies) : base(dependencies) {}

   protected static readonly TeventRouting<User, IUserTevent> Appliers = DeclareAppliers(it => it
     .For<IUserTevent.Registered>(static (user, tevent) =>
      {
         user.Email = tevent.Email;
         user.Password = tevent.Password;
      })
     .For<IUserTevent.ChangedEmail>(static (user, tevent) => user.Email = tevent.Email)
     .For<IUserTevent.MigratedBeforeUserRegistered>(static (_, _) => {})
     .For<IUserTevent.MigratedAfterUserChangedEmail>(static (_, _) => {})
     .For<IUserTevent.MigratedReplaceUserChangedPassword>(static (_, _) => {})
     .For<IUserTevent.ChangedPassword>(static (user, tevent) => user.Password = tevent.Password)
     .For<IUserTevent.Deleted>(static (_, _) => {}));

   protected override TeventRouting TeventAppliers => Appliers;

   public string Email { get; private set; } = "";
   public string Password { get; private set; } = "";

   public void Register(string email, string password, EntityId id) => Publish(new UserRegistered(id, email, password));

   public static User Register(ITaggregateStoreUpdater taggregates, string email, string password, EntityId id)
   {
      var user = taggregates.Create<User>();
      user.Register(email, password, id);
      return user;
   }

   public void ChangePassword(string password) => Publish(new UserChangedPassword(password));

   public void ChangeEmail(string email) => Publish(new UserChangedEmail(email));

   public void Delete() => Publish(new UserDeleted());
}

interface IUserTevent<out T> : ITaggregateTevent<T> where T : IUserTevent;
interface IUserTevent : ITaggregateTeventWithIdentity
{
   interface ChangedEmail : IUserTevent
   {
      string Email { get; }
   }

   interface ChangedPassword : IUserTevent
   {
      string Password { get; }
   }

   interface Registered : IUserTevent, ITaggregateCreatedTevent
   {
      string Email { get; }
      string Password { get; }
   }

   interface Deleted : IUserTevent, ITaggregateDeletedTevent;

   interface MigratedBeforeUserRegistered : IUserTevent, ITaggregateCreatedTevent;
   interface MigratedAfterUserChangedEmail : IUserTevent, ITaggregateCreatedTevent;
   interface MigratedReplaceUserChangedPassword : IUserTevent, ITaggregateCreatedTevent;
}

class UserTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IUserTevent<T> where T : IUserTevent;
abstract class UserTevent : TaggregateTeventWithIdentity, IUserTevent
{
   protected UserTevent() {}
   protected UserTevent(EntityId taggregateId) : base(taggregateId) {}
}

class UserChangedEmail(string email) : UserTevent, IUserTevent.ChangedEmail
{
   public string Email { get; private set; } = email;
}

class UserChangedPassword(string password) : UserTevent, IUserTevent.ChangedPassword
{
   public string Password { get; private set; } = password;
}

class UserRegistered(EntityId userId, string email, string password) : UserTevent(userId), IUserTevent.Registered
{
   public string Email { get; private set; } = email;
   public string Password { get; private set; } = password;
}

class UserDeleted : UserTevent, IUserTevent.Deleted;

#pragma warning disable CA1812
[UsedImplicitly] class MigratedBeforeUserRegisteredTevent : UserTevent, IUserTevent.MigratedBeforeUserRegistered;
[UsedImplicitly] class MigratedAfterUserChangedEmailTevent : UserTevent, IUserTevent.MigratedAfterUserChangedEmail;
[UsedImplicitly] class MigratedReplaceUserChangedPasswordTevent : UserTevent, IUserTevent.MigratedReplaceUserChangedPassword;

#pragma warning restore CA1812
