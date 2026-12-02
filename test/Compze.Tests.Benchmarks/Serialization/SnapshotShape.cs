namespace Compze.Tests.Benchmarks.Serialization;

///<summary>Where the classes of the benchmarks' notes take their values from when read.</summary>
public enum SnapshotShape
{
   ///<summary>Their public constructors' parameters, matched by name to their properties: <see cref="NoteSnapshot"/>.</summary>
   ConstructorParameters,

   ///<summary>Their private setters and the fields behind their get-only auto-properties, after their non-public default constructors:<br/>
   /// <see cref="KeptInPrivateMembers"/>.</summary>
   PrivateMembers
}
