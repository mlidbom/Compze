using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Serialization.Testing;

///<summary>A value to list as a sample, with what its store knows it by.</summary>
public sealed class SampleValue
{
   SampleValue(object value, Type storedType, Type storedClass, Type? identifyingType, string? storedName)
   {
      Argument.NotNull(value);
      Argument.NotNull(storedType);
      Argument.NotNull(storedClass);
      Value = value;
      StoredType = storedType;
      StoredClass = storedClass;
      IdentifyingType = identifyingType;
      StoredName = storedName;
   }

   ///<summary>A value its store knows by the type id of <paramref name="identifyingType"/>.</summary>
   ///<param name="value">The value, as the store is given it.</param>
   ///<param name="storedType">The type it is written as.</param>
   ///<param name="storedClass">The class it counts as a value of: a tevent's own, though the tevent is written in its wrapper.</param>
   ///<param name="identifyingType">The type whose type id the store knows it by.</param>
   public static SampleValue IdentifiedByType(object value, Type storedType, Type storedClass, Type identifyingType)
   {
      Argument.NotNull(identifyingType);
      return new SampleValue(value, storedType, storedClass, identifyingType, storedName: null);
   }

   ///<summary>A value its store knows by <paramref name="storedName"/>, a name that outlives renaming the class, such as a folder's.</summary>
   ///<param name="value">The value, as the store is given it.</param>
   ///<param name="storedType">The type it is written as.</param>
   ///<param name="storedClass">The class it counts as a value of.</param>
   ///<param name="storedName">The name the store knows it by.</param>
   public static SampleValue IdentifiedByName(object value, Type storedType, Type storedClass, string storedName)
   {
      Argument.NotNull(storedName);
      return new SampleValue(value, storedType, storedClass, identifyingType: null, storedName);
   }

   internal object Value { get; }
   internal Type StoredType { get; }
   internal Type StoredClass { get; }
   internal Type? IdentifyingType { get; }
   internal string? StoredName { get; }
}
