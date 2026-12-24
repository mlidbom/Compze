using System.Collections.Concurrent;
using System.Reflection;
using Compze.Internals.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._private.Routing;

///<summary>Asserts, for each tevent this endpoint publishes to other endpoints, that this endpoint maps the tevent's<br/>
/// type-closure: every type a subscription matching the tevent can be built from. Each wrapper type is walked once.</summary>
///<remarks>A subscriber's advertisement names its subscriptions by type id, and this endpoint leaves out what it can't<br/>
/// resolve (<see cref="ResolvedAdvertisement"/>). That is safe only because every subscription that matches a tevent this<br/>
/// endpoint publishes does resolve here, which this assertion guarantees. Without it, a tevent would silently miss a<br/>
/// subscriber whose subscription this endpoint couldn't resolve.</remarks>
///<remarks>A subscription is a wrapper type (<see cref="IPublisherTevent{TTevent}"/> of a <see cref="IRemotableTevent"/>)<br/>
/// that the published wrapper is assignable to: one of the published wrapper's own supertypes, or one of them with type<br/>
/// arguments changed through variance. A covariant type parameter lets an argument become any of the argument's supertypes,<br/>
/// so the walk goes on into each supertype of the argument that still makes the type around it a subscription. Invariant<br/>
/// parameters, and value-type arguments, which variance never converts, leave the argument as it is. A contravariant type<br/>
/// parameter lets an argument become any type derived from it, such as one in an assembly this endpoint has never heard<br/>
/// of, so no endpoint can know what such a tevent matches: publishing one throws.</remarks>
class TeventTypeClosures
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<TeventTypeClosures>().CreatedBy((ITypeMap typeMap) => new TeventTypeClosures(typeMap)));

   readonly ITypeMap _typeMap;
   readonly ConcurrentDictionary<Type, IReadOnlyList<string>> _mappedTypeIdsByWrapperType = new();
   readonly ConcurrentDictionary<Type, TeventTypeClosure> _closuresByWrapperType = new();

   TeventTypeClosures(ITypeMap typeMap) => _typeMap = typeMap;

   ///<summary>Throws unless this endpoint maps every type in the type-closure of tevents published in a wrapper of<br/>
   /// <paramref name="publishedWrapperType"/>, or if that type-closure has a contravariant type parameter.</summary>
   internal void AssertTypeClosureMapped(Type publishedWrapperType) => GetMappedTypeIds(publishedWrapperType);

   ///<summary>Returns the type-closure of tevents published in a wrapper of <paramref name="publishedWrapperType"/>, as it is stored with a<br/>
   /// tevent held for a required peer. Throws as <see cref="AssertTypeClosureMapped"/> does.</summary>
   internal TeventTypeClosure GetTypeClosure(Type publishedWrapperType) =>
      _closuresByWrapperType.GetOrAdd(publishedWrapperType, static (type, @this) => new TeventTypeClosure(@this.GetMappedTypeIds(type)), this);

   IReadOnlyList<string> GetMappedTypeIds(Type publishedWrapperType) =>
      _mappedTypeIdsByWrapperType.GetOrAdd(publishedWrapperType, static (type, typeMap) => new Walk(type, typeMap).GetMappedTypeIds(), _typeMap);

   class Walk
   {
      readonly Type _publishedWrapperType;
      readonly ITypeMap _typeMap;
      readonly HashSet<Type> _visited = [];
      readonly List<string> _typeIds = [];

      internal Walk(Type publishedWrapperType, ITypeMap typeMap)
      {
         _publishedWrapperType = publishedWrapperType;
         _typeMap = typeMap;
      }

      ///<summary>The ids of the types in the closure. Throws unless every one is mapped.</summary>
      internal IReadOnlyList<string> GetMappedTypeIds()
      {
         AssertMatchingSupertypesMapped(_publishedWrapperType, buildSubscription: candidate => candidate);
         return _typeIds;
      }

      ///<summary>Asserts mapped each supertype of <paramref name="type"/>, itself included, that can stand where<br/>
      /// <paramref name="type"/> stands in a subscription. <paramref name="buildSubscription"/> builds the type a candidate makes<br/>
      /// of the subscription around it, or null where the candidate can't stand there.</summary>
      ///<remarks>A type is walked once, at the first place it can stand. Where else it can stand, its arguments can become<br/>
      /// what they can there too, unless the type parameters around it are constrained differently there.</remarks>
      void AssertMatchingSupertypesMapped(Type type, Func<Type, Type?> buildSubscription)
      {
         foreach(var supertype in GetTypeAndSupertypes(type))
         {
            if(buildSubscription(supertype) is not {} subscription || !subscription.Is<IPublisherTevent<IRemotableTevent>>()) continue;
            if(!_visited.Add(supertype)) continue;

            State.Assert(_typeMap.TryGetId(supertype, out var typeId), () => FormatUnmappedTypeError(FindUnmappedType(supertype)));
            _typeIds.Add(typeId._assert().NotNull().CanonicalString);
            if(supertype.IsGenericType) AssertVariantArgumentsMapped(supertype, buildSubscription);
         }
      }

      void AssertVariantArgumentsMapped(Type genericType, Func<Type, Type?> buildSubscription)
      {
         var definition = genericType.GetGenericTypeDefinition();
         var parameters = definition.GetGenericArguments();
         var arguments = genericType.GetGenericArguments();
         foreach(var parameter in parameters)
         {
            var position = parameter.GenericParameterPosition;
            if(arguments[position].IsValueType) continue;

            switch(parameter.GenericParameterAttributes & GenericParameterAttributes.VarianceMask)
            {
               case GenericParameterAttributes.Covariant:
                  AssertMatchingSupertypesMapped(arguments[position], buildSubscription: candidate => SatisfiesTypeParameterConstraints(parameter, candidate)
                                                                                                                 ? buildSubscription(definition.MakeGenericType([..arguments[..position], candidate, ..arguments[(position + 1)..]]))
                                                                                                                 : null);
                  break;
               case GenericParameterAttributes.Contravariant:
                  throw new InvalidOperationException(FormatContravarianceError(genericType, parameter));
            }
         }
      }

      ///<summary>Checks the constraints on <paramref name="parameter"/> that are independent of other type parameters.</summary>
      static bool SatisfiesTypeParameterConstraints(Type parameter, Type candidate) =>
         parameter.GetGenericParameterConstraints()
                  .Where(constraint => !constraint.ContainsGenericParameters)
                  .All(constraint => constraint.IsAssignableFrom(candidate));

      static IEnumerable<Type> GetTypeAndSupertypes(Type type)
      {
         for(var baseType = type; baseType != null; baseType = baseType.BaseType)
            yield return baseType;
         foreach(var implementedInterface in type.GetInterfaces())
            yield return implementedInterface;
      }

      ///<summary>The part of <paramref name="type"/> this endpoint has no type mapping for: an argument, an argument of an<br/>
      /// argument and so on, or else the generic type definition, or the type itself.</summary>
      Type FindUnmappedType(Type type)
      {
         while(true)
         {
            if(type.IsArray)
            {
               type = type.GetElementType()!;
               continue;
            }

            if(!type.IsGenericType) return type;

            var unmappedArgument = type.GetGenericArguments().FirstOrDefault(argument => !_typeMap.TryGetId(argument, out _));
            if(unmappedArgument == null) return type.GetGenericTypeDefinition();

            type = unmappedArgument;
         }
      }

      string PublishedTeventTypeName => _publishedWrapperType.GetFullNameCompilable();

      string FormatUnmappedTypeError(Type unmappedType) =>
         $"Publishing {PublishedTeventTypeName} to other endpoints requires this endpoint to map every type in the tevent's type-closure, the types in its type hierarchy, its interfaces' type arguments included, that a subscription matching the tevent can be built from: "
       + $"this endpoint has no type mapping for {unmappedType.FullName}, from the assembly {unmappedType.Assembly.GetName().Name}. "
       + "Another endpoint may subscribe to the tevent through that type, and this endpoint, unable to resolve that subscription, would never deliver the tevent to it. "
       + $"Declare the type mappings of {unmappedType.Assembly.GetName().Name} on this endpoint (RequireMappedTypesFromAssemblyContaining), and make sure its type mapper maps {unmappedType.Name}.";

      string FormatContravarianceError(Type genericType, Type contravariantParameter) =>
         $"Publishing {PublishedTeventTypeName} to other endpoints is not supported: the type parameter {contravariantParameter.Name} of {genericType.GetGenericTypeDefinition().FullName}, in the tevent's type-closure, is contravariant. "
       + $"A subscription may then replace {genericType.GetGenericArguments()[contravariantParameter.GenericParameterPosition].FullName} with any type derived from it, in any assembly, so no endpoint can know which subscriptions the tevent matches. "
       + "Declare the type parameter covariant (out) or invariant.";
   }
}
