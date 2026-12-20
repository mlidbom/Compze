using Compze.Abstractions;

namespace Compze.Teventive.TaggregateStores._private;

///<summary>No taggregate store holds a taggregate of the requested class with the requested id: no store holds the id, or the store that<br/>
/// persists the class holds it as another class. For a typed lookup, the class and the id together are the key.</summary>
///<remarks>An <see cref="ArgumentOutOfRangeException"/>, since the requested id names no taggregate of the class: that is what a consumer<br/>
/// can catch, the exception itself being internal.</remarks>
///<remarks>For an id held as another class, the message names that class too: a caller that requests one class by the id of another has<br/>
/// most likely been passed the id of the wrong taggregate.</remarks>
class TaggregateNotFoundException(EntityId taggregateId, Type requestedClass, Type? actualClass = null)
   : ArgumentOutOfRangeException("id", FormatMessage(taggregateId, requestedClass, actualClass))
{
   static string FormatMessage(EntityId taggregateId, Type requestedClass, Type? actualClass) =>
      actualClass == null
         ? $"No taggregate store holds a {requestedClass.FullName} with id {taggregateId}."
         : $"No taggregate store holds a {requestedClass.FullName} with id {taggregateId}: taggregate {taggregateId} is a {actualClass.FullName}.";
}
