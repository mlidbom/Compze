- **A sample records the serialized data versions it was stored at:** those that the build storing it declares with
  Compze.SerializedData's `SerializedDataVersionAttribute`, of the assemblies of the type map's types, as the file's
  `SerializedDataVersions`. A file without them was stored at version 0 of every assembly, as every sample stored until
  now was, and a build whose assemblies declare no version stores its samples as before.
- **A sample is read at the versions it was stored at,** and compared with what the store writes of it today: a member
  renamed or removed in a later version, as Compze.SerializedData's declarations say, is read as it was stored, and is no
  loss. A member renamed since a sample was stored holds a value in it under its current name, so it needs no other
  sample to guard it.
- **A sample stored at a version of an assembly below its `MinimumSupportedVersion`, or above the version the build
  declares, fails the check,** under "Stored at serialized data versions this build doesn't read". Below the minimum, the
  message says to delete the sample, with the declarations only it needed.
- **The failure lists the samples it stores under "Stored new",** where it said "Kept new".
- Requires Compze.Internals.Serialization 0.78.0-alpha (was 0.77.0-alpha), and Compze.SerializedData 0.1.0-alpha, a new
  dependency.
