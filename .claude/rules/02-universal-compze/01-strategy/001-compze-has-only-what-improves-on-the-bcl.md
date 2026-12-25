# Compze has only what improves on the BCL

A Compze type or member is worth having only where it improves on what .NET's base class library offers. Magnus: "Compze
needs to improve on something available in the BCL for a Compze version to be worth it." A better, more intuitive API is
improvement enough: `StartsWithOrdinal` and the other `*Ordinal` string methods in Compze.SystemBX do nothing the BCL
can't, and are more readable than passing `StringComparison.Ordinal` each time. Where the BCL does the job equally well,
Compze adds nothing, and its code uses the BCL.

- **Before adding to Compze,** check what the BCL offers, and add only what improves on it.
- **When Compze has something the BCL does equally well,** recommend removing it. The BCL may have added it since, or it
  was written without knowing that the BCL had it.
- **A BCL type that does the job fully is not a gap in Compze:** using it calls for no Compze counterpart.
  `SemaphoreSlim`, for limiting the number of requests in flight, is an example.
