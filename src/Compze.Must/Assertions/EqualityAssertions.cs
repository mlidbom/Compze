using System.Collections;
using System.Runtime.CompilerServices;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Must._private;

namespace Compze.Must;

// ReSharper disable InconsistentNaming
/// <summary>
/// Value-equality assertions, checked consistently across every comparison mechanism the type supports.<br/>
/// For a check that no Compze.Must assertion makes, use <see cref="SatisfyAssertions.Satisfy{T}(IAssertionContext{T}, Func{T, bool}, Func{T, string}, string)"/>:<br/>
/// it takes any predicate, and its failure shows the predicate and the value.
/// </summary>
public static class EqualityAssertions
{
   /// <summary>
   /// Asserts that the value equals <paramref name="expected"/> consistently across <see cref="object.Equals(object)"/>, <see cref="System.IEquatable{T}"/>, equality and comparison operators, <see cref="System.IComparable"/>, structural equality, and <see cref="object.GetHashCode"/>.<br/>
   /// Two strings are compared ordinally instead, and a failure shows a diff of their text.<br/>
   /// Two <see cref="double.NaN"/>s, or two <see cref="float.NaN"/>s, are equal, as <see cref="object.Equals(object)"/> and <see cref="System.IComparable"/> find them, though the operators don't.
   /// </summary>
   /// <remarks>
   /// Whatever nullability the value is declared with, it is accepted: a <see langword="null"/> value simply fails, unless <paramref name="expected"/> is <see langword="null"/> too.<br/>
   /// The returned context keeps the value's declared nullability.<br/>
   /// A tuple is compared with CompareTo only when each of its items can be compared: a tuple implements <see cref="System.IComparable"/> whatever its items,<br/>
   /// and its CompareTo throws for an item that implements none.
   /// </remarks>
   public static IAssertionContext<TValue> Be<TValue, TExpected>(this IAssertionContext<TValue> context, TExpected expected, [CallerArgumentExpression(nameof(expected))] string expectedExpression = null!) =>
      context.Actual is string && expected is string expectedString
         ? context.Be_the_same_string_rendering_a_diff_of_the_text_on_failure(expectedString, expectedExpression)
         : context.Be_transitively_equal_to_according_to_every_supported_comparison_method_and_hashcode(expected, expectedExpression);

   static IAssertionContext<TValue> Be_the_same_string_rendering_a_diff_of_the_text_on_failure<TValue>(this IAssertionContext<TValue> context, string expected, string expectedExpression)
   {
      var stringContext = context.Cast<string>();
      stringContext.RunAssertion(it => Equals(it, expected),
                                 messageOverride: _ =>
                                    $"""
                                     {stringContext.FailingAssertionHeading(nameof(Be), [new(expectedExpression, expected)])}
                                     {stringContext.Diff(expected, stringContext.Actual)}
                                     {stringContext.ExpressionValue()}
                                     {stringContext.ExpressionValue(expectedExpression, expected)}
                                     """);
      return context;
   }

   static IAssertionContext<TValue> Be_transitively_equal_to_according_to_every_supported_comparison_method_and_hashcode<TValue, TExpected>(this IAssertionContext<TValue> context, TExpected expected, [CallerArgumentExpression(nameof(expected))] string expectedExpression = null!)
   {
      if(expected is TValue expectedAsActual)
      {
         return context.Be_transitively_equal_to_according_to_every_supported_comparison_method_and_hashcode_internal(expectedAsActual, expectedExpression);
      }

      if(context.Actual is TExpected)
      {
         return context.Cast<TExpected>().Be_transitively_equal_to_according_to_every_supported_comparison_method_and_hashcode_internal(expected, expectedExpression).Cast<TValue>();
      }

      return context.Cast<object>()
                    .Be_transitively_equal_to_according_to_every_supported_comparison_method_and_hashcode_internal(expected!, expectedExpression)
                    .Cast<TValue>();
   }

   static IAssertionContext<TValue> Be_transitively_equal_to_according_to_every_supported_comparison_method_and_hashcode_internal<TValue>(this IAssertionContext<TValue> context, TValue expected, [CallerArgumentExpression(nameof(expected))] string expectedExpression = null!)
   {
      if(expected is null && context.Actual is null)
         return context;

      if(AreTwoNaNsOfOneType(context.Actual, expected))
         return context;

      context.RunAssertion(it => Equals(it, expected), messageOverride: BuildFailureMessage);
      context.RunAssertion(it => Equals(expected, it), messageOverride: BuildFailureMessage);

      context.RunAssertion(it => (it as IEquatable<TValue>)?.Equals(expected) ?? true, messageOverride: BuildFailureMessage);
      context.RunAssertion(it => (expected as IEquatable<TValue>)?.Equals(it) ?? true, messageOverride: BuildFailureMessage);

      context.RunAssertion(it => it.DeclaredType().Operators.Equality?.Invoke(it, expected) ?? true, failureMessage: _ => "it == expected should have returned true", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => it.DeclaredType().Operators.Equality?.Invoke(expected, it) ?? true, failureMessage: _ => "expected == it should have returned true", messageOverride: BuildFailureMessage);

      context.RunAssertion(it => !it.DeclaredType().Operators.InEquality?.Invoke(it, expected) ?? true, failureMessage: _ => "it != expected should have returned false", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => !it.DeclaredType().Operators.InEquality?.Invoke(expected, it) ?? true, failureMessage: _ => "expected != it should have returned false", messageOverride: BuildFailureMessage);

      context.RunAssertion(it => (it as IStructuralEquatable)?.Equals(expected, StructuralComparisons.StructuralEqualityComparer) ?? true, failureMessage: _ => "it.Equals(expected, StructuralEqualityComparer) should have returned true", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => (expected as IStructuralEquatable)?.Equals(it, StructuralComparisons.StructuralEqualityComparer) ?? true, failureMessage: _ => "expected.Equals(it, StructuralEqualityComparer) should have returned true", messageOverride: BuildFailureMessage);

      if(ItsCompareToCanAnswer(context.Actual) && ItsCompareToCanAnswer(expected))
      {
         context.RunAssertion(it => (it as IComparable<TValue>)?.CompareTo(expected).Equals(0) ?? true, failureMessage: _ => "it.CompareTo(expected) (IComparable<T>) should have returned 0", messageOverride: BuildFailureMessage);
         context.RunAssertion(it => (expected as IComparable<TValue>)?.CompareTo(it).Equals(0) ?? true, failureMessage: _ => "expected.CompareTo(it) (IComparable<T>) should have returned 0", messageOverride: BuildFailureMessage);

         context.RunAssertion(it => (it as IComparable)?.CompareTo(expected).Equals(0) ?? true, failureMessage: _ => "it.CompareTo(expected) (IComparable) should have returned 0", messageOverride: BuildFailureMessage);
         context.RunAssertion(it => (expected as IComparable)?.CompareTo(it).Equals(0) ?? true, failureMessage: _ => "expected.CompareTo(it) (IComparable) should have returned 0", messageOverride: BuildFailureMessage);

         context.RunAssertion(it => (it as IStructuralComparable)?.CompareTo(expected, StructuralComparisons.StructuralComparer).Equals(0) ?? true, failureMessage: _ => "it.CompareTo(expected, StructuralComparer) should have returned 0", messageOverride: BuildFailureMessage);
         context.RunAssertion(it => (expected as IStructuralComparable)?.CompareTo(it, StructuralComparisons.StructuralComparer).Equals(0) ?? true, failureMessage: _ => "expected.CompareTo(it, StructuralComparer) should have returned 0", messageOverride: BuildFailureMessage);
      }

      context.RunAssertion(it => !it.DeclaredType().Operators.LessThan?.Invoke(it, expected) ?? true, failureMessage: _ => "it < expected should have returned false", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => !it.DeclaredType().Operators.LessThan?.Invoke(expected, it) ?? true, failureMessage: _ => "expected < it should have returned false", messageOverride: BuildFailureMessage);

      context.RunAssertion(it => it.DeclaredType().Operators.LessThanOrEqual?.Invoke(it, expected) ?? true, failureMessage: _ => "it <= expected should have returned true", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => it.DeclaredType().Operators.LessThanOrEqual?.Invoke(expected, it) ?? true, failureMessage: _ => "expected <= it should have returned true", messageOverride: BuildFailureMessage);

      context.RunAssertion(it => !it.DeclaredType().Operators.GreaterThan?.Invoke(expected, it) ?? true, failureMessage: _ => "expected > it should have returned false", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => !it.DeclaredType().Operators.GreaterThan?.Invoke(it, expected) ?? true, failureMessage: _ => "it > expected should have returned false", messageOverride: BuildFailureMessage);

      context.RunAssertion(it => it.DeclaredType().Operators.GreaterThanOrEqual?.Invoke(expected, it) ?? true, failureMessage: _ => "expected >= it should have returned true", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => it.DeclaredType().Operators.GreaterThanOrEqual?.Invoke(it, expected) ?? true, failureMessage: _ => "it >= expected should have returned true", messageOverride: BuildFailureMessage);

      context.RunAssertion(it => it!.GetHashCode() == expected!.GetHashCode(), messageOverride: BuildFailureMessage);

      return context;

      string BuildFailureMessage(AssertionCallInfo<TValue> info)
      {
         return $"""
                 {context.FailingAssertionHeading(nameof(Be), expectedExpression)}
                 {DiffMessage()}
                 {AssertionContext.Separator}
                 {context.ExpressionValue()}
                 {context.ExpressionValue(expectedExpression, expected)}
                 the first failing equivalency test was: 
                 {info.PredicateExpression.Indent()}{FailureMessage()}
                 {AssertionContext.Separator}
                 """;

         string DiffMessage()
         {
            var actualSerialized = context.SerializedForMessages(context.Actual);
            var expectedSerialized = context.SerializedForMessages(expected);
            if(!actualSerialized.Succeeded || !expectedSerialized.Succeeded)
               return AssertionContextWriter.NoDiffBecauseMustCouldNotSerializeBothValues;

            var actualToString = context.Actual?.ToString();
            var expectedToString = expected?.ToString();

            return actualToString == actualSerialized.Json && expectedToString == expectedSerialized.Json
                      ? ExpectedButGot(expectedSerialized.Json, actualSerialized.Json)
                      : $"""
                         Diff:
                         {AssertionContext.Separator}
                         {DiffGenerator.CreateDiff(expectedSerialized.Json, actualSerialized.Json).ShownInAMessage($"{context.Expression}-diff", "diff")}
                         """;

            string ExpectedButGot(string expectedText, string actualText) =>
               // Values of different types can print the same, as a long 1 and an int 1 do: then only their types tell them apart.
               expectedText == actualText && TypeNameOf(expected) != TypeNameOf(context.Actual)
                  ? $"Expected {expectedText} ({TypeNameOf(expected)}) but got {actualText} ({TypeNameOf(context.Actual)})"
                  : $"Expected {expectedText} but got {actualText}";

            static string? TypeNameOf(object? value) => value?.GetType().GetFullNameCompilable();
         }

         string FailureMessage() =>
            info.FailureMessage != null
               ? $""""

                  with the message: {info.FailureMessage?.Invoke(context.Actual)}"""
                  """"
               : "";
      }

      // A ValueTuple or a Tuple implements IComparable whatever its items, and compares item by item with Comparer.Default, which throws
      // an ArgumentException for an item that implements no IComparable. So a tuple's CompareTo answers only when every item, through
      // nested tuples, is null or implements IComparable. Any other value's CompareTo is checked wherever it implements one.
      static bool ItsCompareToCanAnswer(object? value) => value is not ITuple tuple || EveryItemCanBeCompared(tuple);

      static bool EveryItemCanBeCompared(ITuple tuple) => Enumerable.Range(0, tuple.Length).All(index => CanBeComparedAsAnItem(tuple[index]));

      static bool CanBeComparedAsAnItem(object? item) => item is ITuple tuple ? EveryItemCanBeCompared(tuple) : item is null or IComparable;
   }

   /// <summary>Whether <paramref name="actual"/> and <paramref name="expected"/> are two <see cref="double.NaN"/>s or two <see cref="float.NaN"/>s,<br/>
   /// which <see cref="double.Equals(double)"/> and <see cref="double.CompareTo(double)"/> find equal, as <see cref="Be{TValue,TExpected}"/> does:<br/>
   /// the operators find them unequal, as IEEE 754 has them, so <see cref="Be{TValue,TExpected}"/> leaves the operators out for them.</summary>
   static bool AreTwoNaNsOfOneType(object? actual, object? expected) =>
      actual is double actualDouble && double.IsNaN(actualDouble) && expected is double expectedDouble && double.IsNaN(expectedDouble)
      || actual is float actualFloat && float.IsNaN(actualFloat) && expected is float expectedFloat && float.IsNaN(expectedFloat);

   /// <summary>Asserts that the value is not equal to <paramref name="unexpected"/> by any supported comparison mechanism.</summary>
   public static IAssertionContext<TValue> NotBe<TValue, TUnExpected>(this IAssertionContext<TValue> context, TUnExpected unexpected, [CallerArgumentExpression(nameof(unexpected))] string unexpectedExpression = null!) =>
      context.Not_be_equal_to_according_to_any_supported_comparison_method_in_any_direction(unexpected, unexpectedExpression);

   static IAssertionContext<TValue> Not_be_equal_to_according_to_any_supported_comparison_method_in_any_direction<TValue, TUnExpected>(this IAssertionContext<TValue> context, TUnExpected unexpected, [CallerArgumentExpression(nameof(unexpected))] string unexpectedExpression = null!)
   {
      if(unexpected is TValue unExpectedAsActual)
      {
         return context.Not_be_equal_to_according_to_any_supported_comparison_method_in_any_direction_internal(unExpectedAsActual, unexpectedExpression);
      }

      if(context.Actual is TUnExpected)
      {
         return context.Cast<TUnExpected>().Not_be_equal_to_according_to_any_supported_comparison_method_in_any_direction_internal(unexpected, unexpectedExpression)
                       .Cast<TValue>();
      }

      return context.Cast<object>()
                    .Not_be_equal_to_according_to_any_supported_comparison_method_in_any_direction_internal(unexpected!, unexpectedExpression)
                    .Cast<TValue>();
   }

   static IAssertionContext<TValue> Not_be_equal_to_according_to_any_supported_comparison_method_in_any_direction_internal<TValue>(this IAssertionContext<TValue> context, TValue unexpected, [CallerArgumentExpression(nameof(unexpected))] string unexpectedExpression = null!)
   {
      if(unexpected is null && context.Actual is null)
         throw new AssertionFailedException("Both values are null, so they are equal");

      if(unexpected is null || context.Actual is null)
         return context; // One is null, the other isn't, so they're not equal

      // Equality checks - these are the only reliable indicators that objects are NOT equal
      context.RunAssertion(it => !Equals(it, unexpected), messageOverride: BuildFailureMessage);
      context.RunAssertion(it => !Equals(unexpected, it), messageOverride: BuildFailureMessage);

      context.RunAssertion(it => !((it as IEquatable<TValue>)?.Equals(unexpected) ?? false), messageOverride: BuildFailureMessage);
      context.RunAssertion(it => !((unexpected as IEquatable<TValue>)?.Equals(it) ?? false), messageOverride: BuildFailureMessage);

      context.RunAssertion(it => !(it.DeclaredType().Operators.Equality?.Invoke(it, unexpected) ?? false), failureMessage: _ => "it == unexpected should have returned false", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => !(it.DeclaredType().Operators.Equality?.Invoke(unexpected, it) ?? false), failureMessage: _ => "unexpected == it should have returned false", messageOverride: BuildFailureMessage);

      context.RunAssertion(it => it.DeclaredType().Operators.InEquality?.Invoke(it, unexpected) ?? true, failureMessage: _ => "it != unexpected should have returned true", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => it.DeclaredType().Operators.InEquality?.Invoke(unexpected, it) ?? true, failureMessage: _ => "unexpected != it should have returned true", messageOverride: BuildFailureMessage);

      // IStructuralEquatable - used for structural equality (e.g., arrays, tuples)
      context.RunAssertion(it => !((it as IStructuralEquatable)?.Equals(unexpected, StructuralComparisons.StructuralEqualityComparer) ?? false), failureMessage: _ => "it.Equals(unexpected, StructuralEqualityComparer) should have returned false", messageOverride: BuildFailureMessage);
      context.RunAssertion(it => !((unexpected as IStructuralEquatable)?.Equals(it, StructuralComparisons.StructuralEqualityComparer) ?? false), failureMessage: _ => "unexpected.Equals(it, StructuralEqualityComparer) should have returned false", messageOverride: BuildFailureMessage);

      // Unlike in the Be_ version we do not check any of the below, because none of them have any return values that are guaranteed to be wrong for non-equal objects:
      // - GetHashCode(), IComparable/IComparable<T>, IStructuralComparable, Comparison operators (<, >, <=, >=)

      return context;

      string BuildFailureMessage(AssertionCallInfo<TValue> info)
      {
         return $"""
                 {context.FailingAssertionHeading(nameof(NotBe), unexpectedExpression)}
                 first failing test: 
                 {info.PredicateExpression.Indent()}{FailureMessage()}
                 {AssertionContext.Separator}
                 {context.Diff(unexpected, context.Actual, "unexpected", "actual")}
                 {context.ExpressionValue()}
                 {context.ExpressionValue(unexpectedExpression, unexpected)}
                 """;

         string FailureMessage() =>
            info.FailureMessage != null
               ? $""""

                  with the message: {info.FailureMessage?.Invoke(context.Actual)}""" 
                  """"
               : "";
      }
   }
}
