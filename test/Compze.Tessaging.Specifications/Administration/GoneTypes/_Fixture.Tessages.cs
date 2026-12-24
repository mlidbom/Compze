using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>Holds a generic tommand type, nested as tessage types often are.</summary>
public static class Library
{
   public class Book;

   ///<summary>A tommand whose type's name includes the names of its type arguments.</summary>
   public class ArchiveTommand<TContents> : Remotable.ExactlyOnce.Tommand
   {
      public required TContents Contents { get; set; }
   }
}

///<summary>A tevent class merged into <see cref="RegularArrived"/>: see <see cref="MergedTeventMappings"/>.</summary>
public class PatronArrived : IGuestTevent.Arrived
{
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
}

///<summary>A tevent class of this assembly that implements a tevent interface of another, so that an endpoint can have either type without the other.</summary>
public class RegularArrived : IGuestTevent.Arrived
{
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
}

///<summary>A tevent class merged into <see cref="RecordedVisit"/>: see <see cref="MergedTeventMappings"/>.</summary>
public class AnnouncedVisit : IGuestTevent.Arrived
{
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
}

///<summary>A tevent class that doesn't implement the interface that <see cref="AnnouncedVisit"/> does: to what was stored as one, the merge is the loss<br/>
/// of that interface.</summary>
public class RecordedVisit : IGuestTevent
{
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
}

///<summary>A tevent class whose type's name includes the names of its type arguments.</summary>
public class GuestArrivedWith<TLuggage> : IGuestTevent.Arrived
{
   public TessageId Id { get; set; } = TessageId.New();
   public string Name { get; set; } = "";
   public TLuggage? Luggage { get; set; }
}
