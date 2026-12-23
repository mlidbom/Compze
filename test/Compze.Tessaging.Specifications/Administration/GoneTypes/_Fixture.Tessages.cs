using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>Holds a generic tommand type, nested as tessage types often are.</summary>
public static class Library
{
   public class Book;

   ///<summary>A tommand whose type's name includes the names of its type arguments.</summary>
   // ReSharper disable once UnusedTypeParameter The name of the closed type is what is specified.
   public class ArchiveTommand<TContents> : Remotable.ExactlyOnce.Tommand;
}

///<summary>A tevent class of this assembly that implements a tevent interface of another, so that an endpoint can have either type without the other.</summary>
public class RegularArrived : IGuestTevent.Arrived
{
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
}
