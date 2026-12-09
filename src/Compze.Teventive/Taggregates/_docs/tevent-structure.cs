using Compze.Abstractions;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;

#pragma warning disable // Documentation example code: each region shows code that breaks the structure of a taggregate's tevents, or keeps to it.
// ReSharper disable UnusedType.Global
// ReSharper disable UnusedMember.Global

// ReSharper disable once CheckNamespace
namespace Website.Teventive.Taggregates.TeventStructure
{
   #region hierarchy
   interface IUserTevent : ITaggregateTevent
   {
      interface IRegistered : IUserTevent, ITaggregateCreatedTevent;

      interface IProfile : IUserTevent
      {
         interface IRenamed : IProfile
         {
            string Name { get; }
         }
      }
   }

   abstract class UserTevent : TaggregateTevent, IUserTevent
   {
      protected UserTevent() {}
      UserTevent(EntityId userId) : base(userId) {}

      internal class Registered(EntityId userId) : UserTevent(userId), IUserTevent.IRegistered;

      internal abstract class Profile : UserTevent, IUserTevent.IProfile
      {
         internal class Renamed(string name) : Profile, IUserTevent.IProfile.IRenamed
         {
            public string Name { get; } = name;
         }
      }
   }
   #endregion

   namespace ExtendingALevelFromOutside
   {
      #region CompzeTeventive0001
      interface IRenamedByAnAdministrator : IUserTevent.IProfile.IRenamed;
      #endregion
   }

   namespace ATypeInALevelThatIsNoLevel
   {
      #region CompzeTeventive0002
      interface IAccountTevent : ITaggregateTevent
      {
         static class PropertyUpdated
         {
            interface IEmail : IAccountTevent
            {
               string Email { get; }
            }
         }
      }
      #endregion
   }

   namespace ATypeInALevelThatIsNoLevelMadeALevel
   {
      #region CompzeTeventive0002-fixed
      interface IAccountTevent : ITaggregateTevent
      {
         interface IPropertyUpdated : IAccountTevent
         {
            interface IEmail : IPropertyUpdated
            {
               string Email { get; }
            }
         }
      }
      #endregion
   }

   namespace ExtendingAnotherTaggregatesHierarchy
   {
      #region CompzeTeventive0003
      interface IAccountTevent : ITaggregateTevent
      {
         interface IClosed : IAccountTevent, IUserTevent.IProfile;
      }
      #endregion
   }

   namespace ATeventOfNoTeventClass
   {
      #region CompzeTeventive0004
      class RenamedForATest(string name) : TaggregateTevent, IUserTevent.IProfile.IRenamed
      {
         public string Name { get; } = name;
      }
      #endregion
   }

   namespace TheTeventsOfTwoTaggregates
   {
      interface IAccountTevent : ITaggregateTevent
      {
         interface IClosed : IAccountTevent;
      }

      #region CompzeTeventive0006
      class RenamedAndClosed(string name) : UserTevent, IUserTevent.IProfile.IRenamed, IAccountTevent.IClosed
      {
         public string Name { get; } = name;
      }
      #endregion
   }

   namespace PublishingFromOutside
   {
      class Renaming
      {
         void Rename(IUnitOfWorkTeventPublisher publisher)
         {
            #region CompzeTeventive0007
            publisher.Publish(new UserTevent.Profile.Renamed("Ada"));
            #endregion
         }
      }
   }

   namespace ExtendingTheRootFromOutside
   {
      #region CompzeTeventive0008
      interface IUserImportedTevent : IUserTevent;
      #endregion
   }

   namespace ATeventOfItsOwn
   {
      #region a-tevent-of-its-own
      interface IAdministrationTevent : ITevent
      {
         interface IRenamedAUser : IAdministrationTevent
         {
            EntityId UserId { get; }
            string Name { get; }
         }
      }
      #endregion
   }
}
