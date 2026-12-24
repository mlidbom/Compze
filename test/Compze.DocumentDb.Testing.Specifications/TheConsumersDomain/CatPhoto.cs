using Compze.Abstractions;
using Compze.SerializedData;
using JetBrains.Annotations;

namespace Compze.DocumentDb.Testing.Specifications.TheConsumersDomain;

///<summary>A document the document db stores. It had a <c>Width</c> before version 2 of the assembly's serialized data.</summary>
[RemovedMember("Width", version: 2), UsedImplicitly(ImplicitUseTargetFlags.WithMembers)] //Its members are read and written by Compze's serializer.
sealed class CatPhoto(string caption, Option<string> album)
{
   public string Caption { get; private set; } = caption;
   public Option<string> Album { get; private set; } = album;
}
