# Type ids

Compze stores and sends the type of a value by the type's **type id**: a GUID that the type's assembly maps the type to, in
its **type mapper**. A type renamed, or moved to another namespace or assembly, retains its type id, so what was stored and
sent before still reads as that type.

## The type mapper

An assembly whose types have type ids declares one type mapper, a class that implements `IAssemblyTypeMapper`, and names it
in an attribute of the assembly:

```csharp
[assembly: AssemblyTypeMapper(typeof(TypeIds))]
```

[!code-csharp[](type-ids.cs#mapper)]

* **`Map<T>("…")`** maps a type to its type id.
* **`MapOpenGeneric(typeof(T<>), "…")`** maps a generic type, or a type nested in one, such as `typeof(Page<>.Line)`. A type
  made of it, such as `Page<OrderPlaced>`, is identified by its type id and those of its type arguments.
* **`ReadRetiredTypeAs<T>("…")`** has what was stored with the type id of a type that no longer exists read as `T`, for when
  that type was merged into `T`.

A GUID is written once and never changed: what was stored or sent with the old one no longer reads.

## Where a value needs its type's id

Compze writes a value with the type id of its type wherever the type it is declared as isn't the type it is: a value held
behind an interface or an abstract type, and the items of an array or a list held behind one of .NET's collection interfaces,
such as an `IReadOnlyList<T>`. A type with no type id fails there, the first time such a value is written. So in an assembly
of values, such as a [tapi](~/docs/concepts.md#tapi) or a taggregate's tevents, every type that can be a value needs a type id:
interfaces, abstract types and enums too.

## Every type that can be a value has a type id

An assembly of values says so in the attribute that names its type mapper:

```csharp
[assembly: AssemblyTypeMapper(typeof(TypeIds), MapsEveryTypeThatCanBeAValue = true)]
```

Compze.TypeIdentifiers' package then gives your compiler and your IDE an analyzer that warns of each type of the assembly that
can be a value and has no type id, as you write it, and a code fix that maps it. A type that can never be a value needs no type
id: a static class, a delegate, a ref struct, an attribute, a JSON converter, the type mapper itself, a type of one file
(`file class`), and what the compiler or a source generator makes.

An assembly that also holds services, which never need type ids, doesn't say so: the analyzer would warn of each service.

<a id="CompzeTypeIdentifiers0001"></a>

### CompzeTypeIdentifiers0001: A type that can be a value has no type id

[!code-csharp[](type-ids.cs#CompzeTypeIdentifiers0001)]

Map `OrderRefunded` in the type mapper, or apply the code fix, which does: it adds `.Map<OrderRefunded>("…")` to the mapper,
with a new GUID, or, for a generic type, `.MapOpenGeneric(typeof(Page<>), "…")`. A type the mapper can't name, such as a
private nested class, is made accessible to it first.

<a id="CompzeTypeIdentifiers0002"></a>

### CompzeTypeIdentifiers0002: The analyzer can't tell which types the type mapper maps

The analyzer reads the mappings of the type mapper's `Map` method: its calls on the registrar, one after the other or as
statements of their own. Where the method does something it can't follow, it warns there, and warns of no type, as it can't
tell which types are mapped:

[!code-csharp[](type-ids.cs#CompzeTypeIdentifiers0002)]

It can't follow:

* the registrar passed on to another method, or the registrar a call returns;
* `MapOpenGeneric` given a `Type` that is no `typeof`;
* `Map<T>` of a type parameter;
* a type mapper declared in another assembly.

Write each mapping as a call in the type mapper's `Map` method.

## The code fix

The code fix only adds to the type mapper: every character of it is still there afterwards, in the same order, so no mapping
is removed or changed. Where the mappings are on lines of their own, it adds each new one as a line of its own, before the last
mapping, and every existing line stays as it was. Each GUID is made when the fix is applied.

* **In Rider or Visual Studio,** on the warning: *Map 'OrderRefunded' to a new type id*, or the same in the file, the project or
  the solution, which maps every type the warnings name at once.
* **From the command line,** in the folder of the project or the solution:
  `dotnet format analyzers --diagnostics CompzeTypeIdentifiers0001 --severity warn`.
