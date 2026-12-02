using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;
using static System.Console;

#pragma warning disable // Documentation example code: deliberately illustrative fragments (empty marker interfaces, never-instantiated examples), not production code.

// ReSharper disable UnusedParameter.Local
// ReSharper disable ArrangeTypeMemberModifiers

// ReSharper disable ClassNeverInstantiated.Global

// ReSharper disable UnusedMember.Global
// ReSharper disable UnusedType.Global
// ReSharper disable UnusedType.Local
// ReSharper disable PartialTypeWithSinglePart

namespace Website.Teventive.Taggregates
{
   namespace NoCollision3
   {
      class Unhelpful
      {
         interface IName : ITevent;

         public void IllustrateTeventListening()
         {
            IBestEffortTeventHandlerRegistrar registrar = null!;

            #region Unhelpful
            registrar.ForTevent<IName>(updated => WriteLine($"The name of something is now {updated}"));
            #endregion

            #region helpful
            registrar
              .ForTevent<UserTevent.Profile.PropertyUpdated.IName>(clarity => WriteLine($"Ahh: {clarity.Name}"));
            #endregion

            #region helpful2
            registrar
              .ForTevent<IUserTevent.IProfile.IPropertyUpdated.IName>(updated => WriteLine($"The profile's name is now {updated.Name}"));
            #endregion
         }
      }

      #region nested-tevents
      partial class UserTevent
      {
         internal interface IUserTevent : ITaggregateTevent;

         internal static partial class Profile
         {
            internal interface IProfileTevent : IUserTevent;

            internal partial class PropertyUpdated
            {
               internal interface IName : IProfileTevent
               {
                  string Name { get; }
               }
            }
         }
      }
      #endregion

      #region nested-tevents2
      interface IUserTevent : ITaggregateTevent
      {
         internal interface IProfile : IUserTevent
         {
            internal interface IPropertyUpdated : IProfile
            {
               internal interface IName : IPropertyUpdated
               {
                  string Name { get; }
               }
            }
         }
      }
      #endregion
   }
}