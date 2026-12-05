using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Compze.Internals.SystemCE;

namespace Compze.Tests.CodePolicies.Infrastructure;

///<summary>What a method's compiled body calls, read from its IL, and where in the source that body was written: for the policies that<br/>
/// judge what code calls. Only the compiled code shows that reliably: a call written in a comment or a string is no call, and the<br/>
/// compiler moves the body of a lambda, a local function or an async method into members it generates.</summary>
static class MethodBaseCE
{
   extension(MethodBase @this)
   {
      ///<summary>Every method and constructor this method's body calls, creates an object with, or takes a delegate to: the operands of<br/>
      /// its <c>call</c>, <c>callvirt</c>, <c>newobj</c>, <c>ldftn</c>, <c>ldvirtftn</c> and <c>jmp</c> instructions. None for a method<br/>
      /// without a body, such as an abstract one.</summary>
      public IEnumerable<MethodBase> MethodsItsBodyCalls()
      {
         var il = @this.GetMethodBody()?.GetILAsByteArray() ?? [];
         var position = 0;
         while(position < il.Length)
         {
            var opCode = IL.OpCodeAt(il, position);
            position += opCode.Size;
            if(opCode.OperandType == OperandType.InlineMethod)
               yield return @this.Module.ResolveMethod(BitConverter.ToInt32(il, position), @this.GenericArgumentsOfItsType(), @this.GenericArgumentsOfItself())!;
            position += IL.OperandSizeOf(opCode, il, position);
         }
      }

      ///<summary>The type and member whose source this method's body was written in, as <c>Namespace.Type.Member</c>: for a lambda, a<br/>
      /// local function or, compiled without runtime async, an async method, the member that holds it in the source.</summary>
      ///<remarks>The compiler names each member and type it generates for such code after the member written in the source, in angle<br/>
      /// brackets, such as <c>&lt;Dispose&gt;b__3_0</c>, a lambda in <c>Dispose</c>, which it puts in a nested type such as <c>&lt;&gt;c</c>,<br/>
      /// and <c>&lt;DisposeAsync&gt;d__4</c>, the state machine of <c>DisposeAsync</c>. Such a name begins with an angle bracket, which no<br/>
      /// name written in C# can: that, not <see cref="CompilerGeneratedAttribute"/>, tells them, since the state machine of an async<br/>
      /// lambda doesn't carry the attribute.</remarks>
      public string TypeAndMemberItWasWrittenIn()
      {
         var compilerGeneratedNames = new List<string>();
         if(IsCompilerGenerated(@this.Name)) compilerGeneratedNames.Add(@this.Name);

         var typeItWasWrittenIn = @this.DeclaringType!;
         while(IsCompilerGenerated(typeItWasWrittenIn.Name) && typeItWasWrittenIn.DeclaringType is {} declaringType)
         {
            compilerGeneratedNames.Add(typeItWasWrittenIn.Name);
            typeItWasWrittenIn = declaringType;
         }

         var memberItWasWrittenIn = compilerGeneratedNames.Select(NameOfTheMemberWrittenInTheSource).FirstOrDefault(name => name.Length > 0) ?? @this.Name;
         return $"{typeItWasWrittenIn.FullName}.{memberItWasWrittenIn}";
      }

      ///<summary>The method as a reader writes it: its type, its name and its parameters' types, such as<br/>
      /// <c>Task&lt;Int32&gt;.ConfigureAwait(Boolean)</c>.</summary>
      public string ReadableSignature() =>
         $"{ReadableNameOf(@this.DeclaringType!)}.{@this.Name}({string.Join(", ", @this.GetParameters().Select(parameter => ReadableNameOf(parameter.ParameterType)))})";

      Type[]? GenericArgumentsOfItsType() => @this.DeclaringType is { IsGenericType: true } declaringType ? declaringType.GetGenericArguments() : null;

      Type[]? GenericArgumentsOfItself() => @this.IsGenericMethod ? @this.GetGenericArguments() : null;
   }

   static bool IsCompilerGenerated(string name) => name.StartsWithOrdinal("<");

   static string ReadableNameOf(Type type) =>
      type.IsGenericType ? $"{type.Name.Split('`')[0]}<{string.Join(", ", type.GetGenericArguments().Select(ReadableNameOf))}>" : type.Name;

   ///<summary>The name between the angle brackets that begin a compiler-generated name: <c>Dispose</c> for <c>&lt;Dispose&gt;b__3_0</c>, and<br/>
   /// for <c>&lt;&lt;Dispose&gt;b__3_0&gt;d</c>, the state machine of an async lambda. Empty for a type such as <c>&lt;&gt;c</c>, which holds<br/>
   /// the lambdas of every member of its type.</summary>
   static string NameOfTheMemberWrittenInTheSource(string compilerGeneratedName) => compilerGeneratedName.TrimStart('<').Split('>')[0];

   ///<summary>Decodes the instructions of a method body's IL, as ECMA-335 partition III lays them out: an opcode of one byte, or of two<br/>
   /// whose first is <c>0xFE</c>, followed by an operand whose size the opcode's <see cref="OperandType"/> gives.</summary>
   static class IL
   {
      const byte FirstByteOfATwoByteOpCode = 0xFE;

      static readonly IReadOnlyDictionary<ushort, OpCode> OpCodesByValue =
         typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
                        .Select(field => (OpCode)field.GetValue(null)!)
                        .ToDictionary(opCode => unchecked((ushort)opCode.Value));

      public static OpCode OpCodeAt(byte[] il, int position) =>
         il[position] == FirstByteOfATwoByteOpCode
            ? OpCodesByValue[(ushort)((FirstByteOfATwoByteOpCode << 8) | il[position + 1])]
            : OpCodesByValue[il[position]];

      public static int OperandSizeOf(OpCode opCode, byte[] il, int operandPosition) => opCode.OperandType switch
      {
         OperandType.InlineNone => 0,
         OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
         OperandType.InlineVar => 2,
         OperandType.InlineBrTarget or OperandType.InlineField or OperandType.InlineI or OperandType.InlineMethod or OperandType.InlineSig
            or OperandType.InlineString or OperandType.InlineTok or OperandType.InlineType or OperandType.ShortInlineR => 4,
         OperandType.InlineI8 or OperandType.InlineR => 8,
         OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, operandPosition), // the number of branch targets, then each target
         _ => throw new ArgumentOutOfRangeException(nameof(opCode), opCode.OperandType, $"{opCode.Name} has an operand type ECMA-335 doesn't define for a method body.")
      };
   }
}
