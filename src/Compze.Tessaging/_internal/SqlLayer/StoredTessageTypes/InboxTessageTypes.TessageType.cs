using Compze.Internals.Contracts;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;

partial class InboxTessageTypes
{
   ///<summary>The type of a tessage the inbox stores. It can be gone from this deployment, and then its last known name is what is left of it.</summary>
   internal sealed class TessageType
   {
      readonly TypeId? _storedType;
      readonly GoneType? _goneType;

      internal static TessageType Create(TypeId storedType, TypeId? wrappedType) => new(storedType, wrappedType?.Type ?? DeclaredApplicationType(storedType.Type), goneType: null);
      internal static TessageType CreateGone(GoneType storedType) => new(storedType: null, applicationType: null, storedType);
      internal static TessageType CreateWithGoneWrappedType(TypeId storedType, GoneType wrappedType) => new(storedType, applicationType: null, wrappedType);

      TessageType(TypeId? storedType, Type? applicationType, GoneType? goneType)
      {
         _storedType = storedType;
         ApplicationType = applicationType;
         _goneType = goneType;
      }

      ///<summary>The type the tessage is stored under: for a tevent, that of its publisher wrapper. Throws if <see cref="IsStoredTypeGone"/>.</summary>
      internal TypeId StoredType => _storedType._assert().NotNull();

      internal bool IsStoredTypeGone => _storedType == null;

      ///<summary>The tessage's own type: for a tevent, that of the tevent in the publisher wrapper. Null when it <see cref="IsGone"/>.</summary>
      internal Type? ApplicationType { get; }

      ///<summary>Whether this deployment lacks the type the tessage is stored under, or that of the tevent in it, if its mark recorded<br/>
      /// that. Nothing can deserialize the tessage then, so nothing can handle it.</summary>
      internal bool IsGone => _goneType != null;

      ///<summary>The type that is gone: the one the tessage is stored under, or that of the tevent in it. Only for a type that <see cref="IsGone"/>.</summary>
      internal GoneType GoneType => _goneType._assert().NotNull();

      ///<summary>The full name of the type the tessage is stored under, in one form whether or not the type is gone.</summary>
      internal string Name => _storedType?.Type.GetFullNameCompilable() ?? GoneType.Name;

      ///<summary>Whether it is the type of a nontransactional tommand. Throws if <see cref="IsStoredTypeGone"/>.</summary>
      internal bool IsNonTransactionalTommand => typeof(IAtLeastOnceTommand).IsAssignableFrom(StoredType.Type) && !typeof(IExactlyOnceTommand).IsAssignableFrom(StoredType.Type);

      static Type DeclaredApplicationType(Type storedType) =>
         storedType.GetInterfaces().FirstOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(IPublisherTevent<>))?.GenericTypeArguments[0] ?? storedType;
   }
}
