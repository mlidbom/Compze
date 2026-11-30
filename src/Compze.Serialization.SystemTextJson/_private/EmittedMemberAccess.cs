using System.Reflection;
using System.Reflection.Emit;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Delegates, emitted as IL, that create an instance through a constructor and set a property or a field of any accessibility,<br/>
/// read-only fields included, as a direct call would: how <see cref="DomainTypesAsTheyAre"/> reads a domain type's non-public members.</summary>
///<remarks>Reflection, <c>MethodBase.Invoke</c> and <see cref="FieldInfo.SetValue(object, object)"/>, allocates and checks on every call, and<br/>
/// the serializer sets members on its hottest path. An expression tree can't assign a read-only field, and calls a struct's setter on a<br/>
/// copy, so these are emitted directly, as Newtonsoft does.</remarks>
///<remarks>A member of a struct is set through the address of the boxed struct System.Text.Json passes, so that the box itself changes.<br/>
/// Emitting IL needs dynamic code: where there is none, such as under Native AOT, building the contract throws.</remarks>
static class EmittedMemberAccess
{
   ///<summary>A delegate that creates an instance of a class through <paramref name="constructor"/>, which takes no parameters.</summary>
   internal static Func<object> Creating(ConstructorInfo constructor)
   {
      var method = new DynamicMethod($"Create{constructor.DeclaringType!.Name}", typeof(object), Type.EmptyTypes, constructor.DeclaringType, skipVisibility: true);
      var il = method.GetILGenerator();
      il.Emit(OpCodes.Newobj, constructor);
      il.Emit(OpCodes.Ret);
      return method.CreateDelegate<Func<object>>();
   }

   internal static Action<object, object?> Calling(MethodInfo setter) =>
      Setting(setter.DeclaringType!, setter.GetParameters()[0].ParameterType, setter.Name, il => il.Emit(setter.IsVirtual && !setter.DeclaringType!.IsValueType ? OpCodes.Callvirt : OpCodes.Call, setter));

   internal static Action<object, object?> Storing(FieldInfo field) =>
      Setting(field.DeclaringType!, field.FieldType, field.Name, il => il.Emit(OpCodes.Stfld, field));

   ///<summary>A delegate that casts its target to <paramref name="declaringType"/>, or takes a boxed struct's address, unboxes or casts its value to<br/>
   /// <paramref name="valueType"/>, and then emits <paramref name="setTheValue"/>.</summary>
   static Action<object, object?> Setting(Type declaringType, Type valueType, string memberName, Action<ILGenerator> setTheValue)
   {
      var method = new DynamicMethod($"Set{declaringType.Name}{memberName}", returnType: null, [typeof(object), typeof(object)], declaringType, skipVisibility: true);
      var il = method.GetILGenerator();
      il.Emit(OpCodes.Ldarg_0);
      il.Emit(declaringType.IsValueType ? OpCodes.Unbox : OpCodes.Castclass, declaringType);
      il.Emit(OpCodes.Ldarg_1);
      il.Emit(OpCodes.Unbox_Any, valueType);
      setTheValue(il);
      il.Emit(OpCodes.Ret);
      return method.CreateDelegate<Action<object, object?>>();
   }
}
