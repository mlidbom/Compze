using Compze.Abstractions;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>No taggregate store holds a taggregate of the class asked for with the id asked for: no store holds the id, or the store that<br/>
/// keeps the class holds it as another class. For a typed lookup, the class and the id together are the key.</summary>
///<remarks>An <see cref="ArgumentOutOfRangeException"/>, since the id asked for names no taggregate of the class: that is what a consumer<br/>
/// can catch, the exception itself being internal.</remarks>
///<remarks>For an id held as another class, the message names that class too: a caller that asks for one class by the id of another has<br/>
/// most likely been handed the id of the wrong taggregate.</remarks>
class TaggregateNotFoundException(EntityId taggregateId, Type requestedClass, Type? classTheIdIsHeldAs = null)
   : ArgumentOutOfRangeException("id", MessageFor(taggregateId, requestedClass, classTheIdIsHeldAs))
{
   static string MessageFor(EntityId taggregateId, Type requestedClass, Type? classTheIdIsHeldAs) =>
      classTheIdIsHeldAs == null
         ? $"No taggregate store holds a {requestedClass.FullName} with id {taggregateId}."
         : $"No taggregate store holds a {requestedClass.FullName} with id {taggregateId}: taggregate {taggregateId} is a {classTheIdIsHeldAs.FullName}.";
}
