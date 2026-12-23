- **Fixed: `Type.GetFullNameCompilable()` writes an array of a generic type as C# does,** such as
  ``System.Collections.Generic.List<System.String>[]``. It wrote .NET's own name for one, with the versions of the
  assemblies in it.
