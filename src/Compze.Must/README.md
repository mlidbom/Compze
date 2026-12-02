# Compze.Must: An assertion library with

* **failure messages that do the debugging for you**
* **a trivially easy to extend fluent API**
* **strict-by-default semantics**

## A one-line predicate → a complete diagnosis

```csharp
order.Must().Satisfy(it => it.Status == "Shipped");
```

```
Failing assertion:
order.Must().Satisfy(it => it.Status == "Shipped")

order was an Order with:
JSON:
{
  "Id": "ORD-4417",
  "ItemCount": 3,
  "Status": "Processing"
}
```

No re-running under the debugger to ask "well, what *was* the state of order?"

`Satisfy` reports the expression and the state for *any* predicate

## Asserting on equality 

### A unified diff provides every detail of how state was wrong

```csharp
actual.Must().Be(expected);
```

```
Failing assertion:
actual.Must().Be(expected)
Diff:
--- expected
+++ actual
 {
-  "Balance": 1250.00,
+  "Balance": 1000.00,
   "IsActive": true,
-  "Owner": "Ada"
+  "Owner": "John"
 }

 actual was: [Full details including full json here]
 expected was: [Full details including full json here]
```


## Deep comparison of arbitrary objects graphs, with unified diffs

```csharp
cart.Must().DeepEqual(expectedCart);
```

```
Diff:
--- expected
+++ actual
       "Product": "Bread",
-      "Quantity": 1
-    },
-    {
-      "Price": 3.20,
-      "Product": "Eggs",
-      "Quantity": 12
+      "Quantity": 3
     },
     {
       "Product": "Butter",
       ...
       "Product": "Coffee",
       "Quantity": 2
+    },
+    {
+      "Price": 1.20,
+      "Product": "Sugar",
+      "Quantity": 1
     }

cart was: [Full details including full json here]
expectedCart was: [Full details including full json here]
```

**Bread's quantity changed**, **Eggs went missing**, **Sugar appeared**.

## Plugging your own assertion method into the fluent API is two lines of code

```csharp
public static class MyCustomAssertions
{
   public static IAssertionContext<string> BeAValidEmailAddress(this IAssertionContext<string?> @this) => 
      @this.RunAssertionThatANullValueFails(it => it.Contains('@') && it.Contains('.'));
}
```

Call your assertion: `userInput.Must().BeAValidEmailAddress();`
```
Failing assertion:
userInput.Must().BeAValidEmailAddress()

userInput was a string with the value:
ada.example.com
```

Note the heading: the failure is automatically labelled **`BeAValidEmailAddress`** — your own method's name —
because `RunAssertionThatANullValueFails` captures it for you. **Every built-in assertion in `Must` is written exactly
this way**, on `RunAssertionThatANullValueFails` or on `RunAssertion`, so the assertions you add read just like the ones
that ship with the library.

`RunAssertionThatANullValueFails` is for an assertion that needs a value to check, as this one does. It accepts a
subject declared nullable, fails a `null` value itself, so your predicate never sees one, and returns a non-nullable
context. For anything else, such as an assertion over a value type, use `RunAssertion`.

Assertions can also take arguments and render them in the failure message; see
[Custom assertions with arguments](#custom-assertions-with-arguments) for that.

---

## Getting started

```csharp
using Compze.Must;

user.Email.Must().NotBeNullOrEmpty();
result.Must().Be(expected);
users.Must().HaveCount(3);
actual.Must().DeepEqual(expected);
```

Every assertion is an extension method on the value under test. Call `.Must()` on anything to start a chain;
chain further assertions onto the result. A failing assertion throws an `AssertionFailedException` carrying
the rich message; a passing one returns the context so you can keep going:

```csharp
caughtException.Must().NotBeNull().BeExactType<InvalidOperationException>();
```

For a check that no assertion here makes, use `Satisfy`: `items.Must().Satisfy(it => !it.Contains(item))` takes any
predicate, and its failure shows the predicate and the value. See [`Satisfy` — the universal assertion](#satisfy--the-universal-assertion).

## Subjects declared nullable

Assert on a `string?`, a `List<T>?` or any other subject declared nullable as on any other: no `!`, and no nullable
warning. A `null` value fails the assertion, unless the assertion asks for null, as `BeNull` and `BeNullOrEmpty` do.
The subject is what the code under test produced, so a `null` one is that code's failure, and the message says so:

```
Failing assertion:
entry.Must().StartWith(@"C:\Program Files\")
entry was null, so StartWith had no value to check.
```

An assertion only a non-null value can pass returns a non-nullable context, so you can keep chaining:

```csharp
string? entry = ReadTheEntry();
entry.Must().StartWith(@"C:\Program Files\").Satisfy(it => it.EndsWith(".exe"));
```

A nullable value type, such as `int?`, is a type of its own: `NotBeNull()` narrows it to its underlying type, which
the assertions over that type take:

```csharp
bool? accepted = form.Accepted;
accepted.Must().NotBeNull().BeTrue();
```

A `null` *expected* value is different: it is a bug in the test. Where null can't be what anyone expects, as for
`StartWith`, `Contain`, `SequenceEqual` and the comparisons, the assertion throws an `ArgumentNullException` naming the
expected value's expression. The compiler warns about such a value first.

Your own assertions accept nullable subjects the same way: build them on `RunAssertionThatANullValueFails`, as
`BeAValidEmailAddress` above is.

## `Be` / `NotBe` — equality, checked every which way

`Be` doesn't just call `Equals`. It verifies that two values agree across **every comparison mechanism the
type supports** — `Equals`, `IEquatable<T>`, `==`/`!=`, `IComparable`/`IComparable<T>`, structural equality,
and `GetHashCode` — and reports the first one that disagrees. That catches the classic bug where `Equals` and
`==` (or `GetHashCode`) quietly fall out of sync.

```csharp
var actual = 42;
var expected = 43;
actual.Must().Be(expected);
```

```
Failing assertion:
actual.Must().Be(expected)
Expected 43 but got 42

actual was a System.Int32 with the value: 42
expected was a System.Int32 with the value: 43
the first failing equivalency test was:
   it => Equals(it, expected)
```

Two strings are compared ordinally instead, and a failure shows a diff of their text.

For reference equality rather than value equality, use `ReferenceEqual` / `NotReferenceEqual`.

## `DeepEqual` — structural equality with a diff

`DeepEqual` compares two object graphs by serializing both and diffing the result, so you get the unified
diff shown above for arbitrarily deep structures. Two things set it apart:

**It sees private state.** Comparison is by *members*, not by the public surface — so two objects that look
identical from the outside but differ in a private field are correctly reported as different:

```csharp
actual.Must().DeepEqual(expected);
```

```
Diff:
--- expected
+++ actual
 {
   "InternalProperty": "internal_expected",
-  "PrivateField": "private_expected",
+  "PrivateField": "private_actual",
   "PublicProperty": "public_expected"
 }
```

**You choose the visibility scope.** Pick how deep "equal" goes:

| Method | Compares |
|---|---|
| `DeepEqual` / `DeepEqualPrivate` | all members — public, internal, **and private** |
| `DeepEqualInternal` | internal + public members |
| `DeepEqualPublic` | public members only |

And you can tune any comparison with serialization rules on the `Must` call (see below):

```csharp
// Ignore noisy identity fields:
actual.Must(serialization: it => it.ExcludeMember(actual => actual.Id)).DeepEqual(expected);

// Compare structurally, ignoring declared types:
actual.Must(serialization: it => it.WithoutTypeNames()).DeepEqual(expected);
```

## Serialization: what failure messages show, and what `DeepEqual` compares

Must serializes values with Newtonsoft.Json: every field and property, public or not, with `$type` annotations,
dictionaries and sets in a stable order, and enums by name. A few kinds of value are written as a short description
instead, because serializing their members can never work: exceptions (their type and message), delegates (the
methods they call), reflection objects (what they name), tasks (their status, and their result once they have
one), threads (their id, name and state) and execution contexts (a marker: they hold whatever flowed through an
`AsyncLocal<T>`, your test framework's machinery included). Members nothing can read are left out: indexers,
properties without a getter, and pointer, by-ref and ref-like members such as `Span<T>`.

**When Must cannot serialize a value, the failure message is still the assertion's own.** In place of the JSON it
says what was thrown, where, and how to leave it out:

```
order was an Order that Must could not serialize:
System.InvalidOperationException: Not computed yet
while reading Shop.Order.Total, at the path: Lines[2].Total
To leave it out of this assertion, configure the Must call:
   .Must(serialization: it => it.ExcludeMember(typeof(Shop.Order), "Total"))
To leave it out of every assertion, once when the test assembly starts:
   MustSerialization.ExcludeMember(typeof(Shop.Order), "Total");
```

`DeepEqual` then fails, saying why, instead of comparing what it could serialize.

**Rules for one assertion chain** go on the `Must` call. They apply to its failure messages and to `DeepEqual`:

```csharp
actual.Must(serialization: it => it.ExcludeMember(actual => actual.Id)).DeepEqual(expected);
// A private member, or one of a type the test cannot name:
actual.Must(serialization: it => it.ExcludeMember(typeof(Order), "_cache")).Satisfy(it => it.IsValid);
actual.Must(serialization: it => it.ExcludeType<ILogger>()).Satisfy(it => it.IsValid);
actual.Must(serialization: it => it.SerializeAs<JsonNode>(node => node.ToJsonString())).Satisfy(it => it.IsValid);
```

**Rules for every assertion** go on `MustSerialization`, once, where your test framework runs code as the test
assembly starts. A chain's own rules take precedence over them.

```csharp
MustSerialization.ExcludeType<NoteSubscription>();
MustSerialization.SerializeAs<JsonNode>(node => node.ToJsonString());
```

**Long text goes to a file.** A value's JSON, its `ToString()` or a diff longer than
`MustSerialization.LongestTextShownInFull` (100,000 characters by default) is written to a file under the test
assembly's output folder, `MustOutput`, and the message shows its start and the file's path.

**Nothing Must serializes can take the test process down, or stall an assertion.** A getter that throws, at any
depth, fails the serialization, not the process. A graph nested deeper than 1,000 levels, or than the thread's stack
allows, fails the same way, instead of overflowing the stack or running out of memory. So does JSON that grows longer
than 10,000,000 characters: Must writes an object by every path that leads to it, so a graph whose objects are shared
by many others can be immense without being deep. `DeepEqual` then fails, saying it could not compare the values and
why, as it does for any value it can't serialize.

## `Satisfy` — the universal assertion

When no built-in assertion fits, `Satisfy` takes any predicate and still gives you the full diagnostic
treatment — the predicate expression and the serialized state of the value (see the very first example). Add a
custom message when you want one:

```csharp
order.Must().Satisfy(it => it.Status == "Shipped");
order.Must().Satisfy(it => it.Total > 0, failureMessage: _ => "Orders must have a positive total");
```

## Asserting that something throws

Wrap the call in `Invoking(...)` (or `InvokingAsync(...)`), then assert on the exception — and keep asserting
on it via `.Which`:

```csharp
Invoking(() => account.Withdraw(1_000_000))
   .Must().Throw<InsufficientFundsException>()
   .Which.Balance.Must().Be(0);

await InvokingAsync(() => repository.SaveAsync(order))
   .Must().ThrowAsync<DbConcurrencyException>();
```

## The rest of the toolbox

| Category | Assertions |
|---|---|
| Equality | `Be`, `NotBe`, `DeepEqual` (+ `Public`/`Internal` scopes), `ReferenceEqual`, `NotReferenceEqual` |
| Nullability | `NotBeNull` (narrows to the non-null type, and an `int?` to an `int`), `BeNull` |
| Boolean | `BeTrue`, `BeFalse` |
| Strings | `Contain`, `NotContain`, `StartWith`, `EndWith`, `BeNullOrEmpty`, `NotBeNullOrEmpty`, `NotBeNullOrWhiteSpace` |
| Collections | `HaveCount`, `BeEmpty`, `NotBeEmpty`, `Contain`, `SequenceEqual` |
| Comparison | `BeGreaterThan`, `BeGreaterThanOrEqualTo`, `BeLessThan`, `BeLessThanOrEqualTo`, `BePositive`, `BeNegative` |
| Type | `BeExactType<T>`, `BeAssignableTo<T>` (both narrow the context to `T`) |
| Value sets | `BeOneOf`, `BeValidEnumValue` |
| Throwing | `Invoking(...).Must().Throw<T>()`, `InvokingAsync(...).Must().ThrowAsync<T>()` |
| General | `Satisfy`, for any check the others don't make |

The collection assertions take their element type from the subject, and return the context as an `IEnumerable<T>` of
it. So the expected values need no element type of their own: `names.Must().SequenceEqual([])` and
`shapes.Must().Contain(circle)` compile, as does `SequenceEqual(["a", "b"])` on a `List<string?>`. The assertions
chained after one see a sequence, not the subject's own collection type. A struct collection, such as an
`ImmutableArray<T>`, reaches them through `.AsEnumerable()`. A set's own comparer decides what it contains.

## Custom assertions with arguments

An assertion can take arguments and surface them in the failure message with their resolved values: pass them
as `expressionValues`, capturing each argument's source text with `[CallerArgumentExpression]`.

```csharp
public static IAssertionContext<int> BeInRange(this IAssertionContext<int> @this, int min, int max,
                                               [CallerArgumentExpression(nameof(min))] string minExpression = null!,
                                               [CallerArgumentExpression(nameof(max))] string maxExpression = null!) =>
   @this.RunAssertion(it => it >= min && it <= max,
                      expressionValues: [new(minExpression, min), new(maxExpression, max)]);
```

```csharp
age.Must().BeInRange(minimumAge, maximumAge);
```

```
Failing assertion:
age.Must().BeInRange(minimumAge, maximumAge)

age was a System.Int32 with the value: 17
minimumAge was a System.Int32 with the value: 18
maximumAge was a System.Int32 with the value: 65
```

`RunAssertion` and `RunAssertionThatANullValueFails` are the primitives every built-in assertion is built on, and
they're why a custom assertion reports its *own* name rather than `Satisfy`: `Satisfy` always labels failures
`Satisfy`, whereas they surface the calling method's name and the `expressionValues` you pass — automatically.

---

## Tips & considerations

### Property or object? A judgment call

Every assertion is a choice of *subject*, and the subject decides how much you see when it fails:

- **Assert on a property** — `order.Status.Must().Be("Shipped")` — less output to parse, pointed right at the
  value that's wrong; but the state of the owning object is missing in action.
- **Assert on the owning object** — `order.Must().Satisfy(it => it.Status == "Shipped")` — the full context of
  the object's state, right there in the failure; but you have to dig out what the state was from a potentially
  long bit of JSON.

Two things worth knowing when you make that call:

- It's about the *subject*, not about `Satisfy`. A **custom assertion built on `RunAssertion` keeps the same
  full-object context** — so reaching for a reusable, named assertion never costs you the state.
- For comparing whole objects, prefer `Be` / `DeepEqual`: their unified diff beats a `Satisfy` equality
  predicate. (And the object is only serialized on failure — passing tests pay nothing.)

---

## Related packages

| Package | Description |
|---------|-------------|
| [Compze.Tessaging.Hosting.Testing](https://www.nuget.org/packages/Compze.Tessaging.Hosting.Testing) | Full testing infrastructure |
| [Compze.xUnitMatrix](https://www.nuget.org/packages/Compze.xUnitMatrix) | xUnit utilities |

## License

Apache-2.0
