using Compze.Tessaging.TessageTypes;

#pragma warning disable // Documentation example code: each region shows code that breaks the nesting of a tevent hierarchy, or keeps to it.
// ReSharper disable All

namespace Compze.Tessaging.Documentation.TeventNesting
{
   namespace NestingInAClass
   {
      #region CompzeTeventive0013
      public static class Accounts
      {
         public interface IAccountTevent : ITevent;
      }
      #endregion
   }

   namespace NestingANonTevent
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

   namespace NestingANonTeventMadeALevel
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
