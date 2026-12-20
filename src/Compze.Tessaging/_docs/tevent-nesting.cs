using Compze.Tessaging.TessageTypes;

#pragma warning disable // Documentation example code: each region shows a valid or invalid nesting of tevent interfaces.
// ReSharper disable All

namespace Compze.Tessaging.Documentation.TeventNesting
{
   namespace TeventNestedInClass
   {
      #region CompzeTeventive0013
      public static class Accounts
      {
         public interface IAccountTevent : ITevent;
      }
      #endregion
   }

   namespace NestedNonTeventInterface
   {
      #region CompzeTeventive0014
      public interface IAccountTevent : ITevent
      {
         interface INamed
         {
            string Name { get; }
         }

         interface IRegistered : IAccountTevent, INamed;
         interface IRenamed : IAccountTevent, INamed;
      }
      #endregion
   }

   namespace NestedTeventInterface
   {
      #region CompzeTeventive0014-fixed
      public interface IAccountTevent : ITevent
      {
         interface INamed : IAccountTevent
         {
            string Name { get; }

            interface IRegistered : INamed;
            interface IRenamed : INamed;
         }
      }
      #endregion
   }
}
