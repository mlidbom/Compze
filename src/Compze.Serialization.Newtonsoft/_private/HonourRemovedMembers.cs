using System.Reflection;
using Compze.Abstractions.Serialization;
using Compze.Contracts;
using Newtonsoft.Json.Serialization;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Skips a stored member that the type names as removed with <see cref="RemovedMembersAttribute"/>, which Compze's settings would<br/>
/// otherwise refuse as a member the type doesn't have.</summary>
///<remarks>Each removed member gets an ignored property of its name, which Newtonsoft never writes, and whose value it skips when reading.</remarks>
class HonourRemovedMembers : IJsonContractModifier
{
   public void ModifyContract(JsonContract contract)
   {
      if(contract is not JsonObjectContract objectContract) return;
      var removedNames = RemovedMembersAttribute.NamesRemovedFrom(contract.UnderlyingType);
      if(removedNames.Count == 0) return;

      if(objectContract.CreatorParameters.OfType<RemovedConstructorArgument>().FirstOrDefault() is {} removedArgument)
         objectContract.OverrideCreator = removedArgument.CallConstructor;

      foreach(var name in removedNames)
      {
         State.Assert(objectContract.Properties.GetProperty(name, StringComparison.Ordinal) == null,
                      () => $"{contract.UnderlyingType.FullName} names {name} as a removed member, and still has a member of that name.");
         objectContract.Properties.AddProperty(new JsonProperty
                                               {
                                                  PropertyName = name,
                                                  UnderlyingName = name,
                                                  PropertyType = typeof(object),
                                                  DeclaringType = contract.UnderlyingType,
                                                  Ignored = true,
                                                  Readable = false,
                                                  Writable = false
                                               });
      }
   }

   ///<summary>Newtonsoft tries the constructor parameters before it checks whether the stored member was removed. Give a removed spelling
   /// an exact match there too when its value would otherwise be passed to a parameter through a case-insensitive match.</summary>
   internal static void SkipRemovedConstructorArguments(ConstructorInfo constructor, IList<JsonProperty> parameters)
   {
      foreach(var removed in RemovedMembersAttribute.NamesRemovedFrom(constructor.DeclaringType!))
      {
         var parameter = parameters.FirstOrDefault(it => string.Equals(it.PropertyName, removed, StringComparison.OrdinalIgnoreCase));
         if(parameter == null) continue;
         if(parameter.PropertyName == removed) parameter.Ignored = true;
         else parameters.Add(new RemovedConstructorArgument(removed, constructor));
      }
   }

   ///<summary>An ignored spelling in Newtonsoft's list of constructor parameters. Newtonsoft reserves an argument for every entry,
   /// so only the arguments the constructor declares are passed to it.</summary>
   sealed class RemovedConstructorArgument : JsonProperty
   {
      readonly ConstructorInfo _constructor;
      readonly int _parameterCount;

      internal RemovedConstructorArgument(string removed, ConstructorInfo constructor)
      {
         PropertyName = removed;
         PropertyType = typeof(object);
         Ignored = true;
         _constructor = constructor;
         _parameterCount = constructor.GetParameters().Length;
      }

      internal object CallConstructor(object?[] arguments) =>
         _constructor.Invoke(BindingFlags.DoNotWrapExceptions, binder: null, arguments[.._parameterCount], culture: null);
   }
}
