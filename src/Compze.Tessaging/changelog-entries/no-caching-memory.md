- **No longer depends on Microsoft.Extensions.Caching.Memory,** which it didn't use. Code that got that package only through this one
  must reference it itself.
