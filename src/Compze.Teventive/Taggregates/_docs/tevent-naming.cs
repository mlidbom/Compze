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

namespace Compze.Documentation.Teventive.Taggregates
{
   namespace TeventNaming
   {
      interface IName : ITevent;

      class TeventSubscriptionExamples
      {
         public void RegisterNameUpdateHandlers()
         {
            IBestEffortTeventHandlerRegistrar registrar = null!;

            #region FlatTeventSubscription
            registrar.ForTevent<IName>(updated => WriteLine($"The name of something is now {updated}"));
            #endregion

            #region NestedTeventSubscription
            registrar
              .ForTevent<IUserTevent.IProfile.IPropertyUpdated.IName>(updated => WriteLine($"The profile's name is now {updated.Name}"));
            #endregion
         }
      }

      #region NestedTeventInterfaces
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