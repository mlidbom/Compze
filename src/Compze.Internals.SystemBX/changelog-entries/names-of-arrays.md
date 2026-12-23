- **Fixed: `Type.GetFullNameCompilable()` writes arrays as C# does.** It wrote .NET's own name for them: an array of a
  generic type had the versions of assemblies in its name, where it is now
  `System.Collections.Generic.List<System.String>[]`, and an array of arrays had its dimensions in reverse order.
