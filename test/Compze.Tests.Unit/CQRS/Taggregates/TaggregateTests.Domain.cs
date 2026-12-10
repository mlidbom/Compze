using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;
// ReSharper disable UnusedAutoPropertyAccessor.Global

namespace Compze.Tests.Unit.CQRS.Taggregates;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

class User : Taggregate<User,IUserTevent, UserTevent, IUserTevent<IUserTevent>, UserTevent<UserTevent>>
{
   public User(TaggregateDependencies dependencies) : base(dependencies) {}

   static readonly TeventRouting<User, IUserTevent> Appliers = DeclareAppliers(it => it
     .For<IUserTevent.IRegistered>(static (user, tevent) =>
      {
         user.Email = tevent.Email;
         user.Password = tevent.Password;
      })
     .For<IUserTevent.IChangedEmail>(static (user, tevent) => user.Email = tevent.Email)
     .For<IUserTevent.IMigratedBeforeRegistered>(static (_, _) => {})
     .For<IUserTevent.IMigratedAfterChangedEmail>(static (_, _) => {})
     .For<IUserTevent.IMigratedReplaceChangedPassword>(static (_, _) => {})
     .For<IUserTevent.IChangedPassword>(static (user, tevent) => user.Password = tevent.Password));

   protected override TeventRouting TeventAppliers => Appliers;

   public string Email { get; private set; } = "";
   public string Password { get; private set; } = "";

   public void Register(string email, string password, EntityId id) => Publish(new UserRegistered(id, email, password));

   public void ChangePassword(string password) => Publish(new UserChangedPassword(password));

   public void ChangeEmail(string email) => Publish(new UserChangedEmail(email));
}

interface IUserTevent<out T> : ITaggregateTevent<T> where T : IUserTevent;
interface IUserTevent : ITaggregateTevent
{
   interface IChangedEmail : IUserTevent
   {
      string Email { get; }
   }

   interface IChangedPassword : IUserTevent
   {
      string Password { get; }
   }

   interface IRegistered : IUserTevent, ITaggregateCreatedTevent
   {
      string Email { get; }
      string Password { get; }
   }

   interface IMigratedBeforeRegistered : IUserTevent, ITaggregateCreatedTevent;

   interface IMigratedAfterChangedEmail : IUserTevent, ITaggregateCreatedTevent;

   interface IMigratedReplaceChangedPassword : IUserTevent, ITaggregateCreatedTevent;
}

// ReSharper disable once ClassNeverInstantiated.Global
class UserTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IUserTevent<T> where T : IUserTevent;
abstract class UserTevent : TaggregateTevent, IUserTevent
{
   protected UserTevent() {}
   protected UserTevent(EntityId taggregateId) : base(taggregateId) {}
}

class UserChangedEmail(string email) : UserTevent, IUserTevent.IChangedEmail
{
   public string Email { get; private set; } = email;
}

class UserChangedPassword(string password) : UserTevent, IUserTevent.IChangedPassword
{
   public string Password { get; private set; } = password;
}

class UserRegistered(EntityId userId, string email, string password) : UserTevent(userId), IUserTevent.IRegistered
{
   public string Email { get; private set; } = email;
   public string Password { get; private set; } = password;
}

[UsedImplicitly]
#pragma warning disable CA1812 // Class is instantiated via reflection during tevent deserialization
class MigratedBeforeUserRegisteredTevent : UserTevent, IUserTevent.IMigratedBeforeRegistered;
#pragma warning restore CA1812

[UsedImplicitly]
#pragma warning disable CA1812 // Class is instantiated via reflection during tevent deserialization
class MigratedAfterUserChangedEmailTevent : UserTevent, IUserTevent.IMigratedAfterChangedEmail;
#pragma warning restore CA1812

[UsedImplicitly]
#pragma warning disable CA1812 // Class is instantiated via reflection during tevent deserialization
class MigratedReplaceUserChangedPasswordTevent : UserTevent, IUserTevent.IMigratedReplaceChangedPassword;
#pragma warning restore CA1812
