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

   namespace TwoRoots
   {
      #region CompzeTeventive0009
      interface IAccountTevent : ITaggregateTevent
      {
         interface IClosed : IAccountTevent, ITaggregateTevent;
      }

      interface ICatOwnerTevent : ICatTevent, IUserTevent
      {
         interface IAdopted : ICatOwnerTevent;
      }
      #endregion

      interface IAnimalTevent : ITaggregateTevent
      {
         interface IBorn : IAnimalTevent, ITaggregateCreatedTevent;
      }

      interface ICatTevent : IAnimalTevent
      {
         interface IMeowed : ICatTevent;
      }
   }

   namespace ExtendingALevelFromOutside
   {
      #region CompzeTeventive0001
      interface IRenamedByAnAdministrator : IUserTevent.IProfile.IRenamed;
      #endregion
   }

   namespace ANestedTeventInterfaceThatDoesNotImplementWhatItIsNestedIn
   {
      #region CompzeTeventive0002
      interface IAccountTevent : ITaggregateTevent
      {
         interface IPropertyUpdated : IAccountTevent
         {
            interface IEmail : IAccountTevent
            {
               string Email { get; }
            }
         }
      }
      #endregion
   }

   namespace ANestedTeventInterfaceThatImplementsWhatItIsNestedIn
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

   namespace AFlatHierarchy
   {
      #region CompzeTeventive0010
      interface IAccountTevent : ITaggregateTevent;
      interface IAccountClosed : IAccountTevent;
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

   namespace NotExactlyOneTeventInterface
   {
      #region CompzeTeventive0011
      class RenamedByAnAdministrator(string name) : UserTevent.Profile.Renamed(name);

      class RegisteredAndRenamed(EntityId userId, string name) : UserTevent.Registered(userId), IUserTevent.IRegistered, IUserTevent.IProfile.IRenamed
      {
         public string Name { get; } = name;
      }
      #endregion
   }

   namespace ATeventInterfaceThatDoesNotExtendTheBaseClasses
   {
      #region CompzeTeventive0012
      class Registered : UserTevent.Profile, IUserTevent.IRegistered;
      #endregion
   }

   namespace ATeventInterfaceWithNoClass
   {
      #region CompzeTeventive0015
      interface IOrderTevent : ITaggregateTevent
      {
         interface IPlaced : IOrderTevent, ITaggregateCreatedTevent;

         interface IShipped : IOrderTevent
         {
            string Carrier { get; }
         }
      }

      abstract class OrderTevent : TaggregateTevent, IOrderTevent
      {
         protected OrderTevent() {}
         protected OrderTevent(EntityId orderId) : base(orderId) {}

         internal class Placed(EntityId orderId) : OrderTevent(orderId), IOrderTevent.IPlaced;
      }
      #endregion
   }

   namespace ATeventInterfaceWithTheClassTheCodeFixAdds
   {
      interface IOrderTevent : ITaggregateTevent
      {
         interface IPlaced : IOrderTevent, ITaggregateCreatedTevent;

         interface IShipped : IOrderTevent
         {
            string Carrier { get; }
         }
      }

      #region CompzeTeventive0015-fixed
      abstract class OrderTevent : TaggregateTevent, IOrderTevent
      {
         protected OrderTevent() {}
         protected OrderTevent(EntityId orderId) : base(orderId) {}

         internal class Placed(EntityId orderId) : OrderTevent(orderId), IOrderTevent.IPlaced;

         internal class Shipped(string carrier) : OrderTevent, IOrderTevent.IShipped
         {
            public string Carrier { get; } = carrier;
         }
      }
      #endregion
   }

   namespace APropertyThatIsNotReadBack
   {
      #region CompzeTeventive0016
      class RenamedOnce(string newName) : UserTevent.Profile, IUserTevent.IProfile.IRenamed
      {
         readonly string _name = newName;
         public string Name => _name;
      }

      class Name(string newName) : UserTevent.Profile, IUserTevent.IProfile.IRenamed
      {
         public string StoredName { get; } = newName;
         string IUserTevent.IProfile.IRenamed.Name => StoredName;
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
