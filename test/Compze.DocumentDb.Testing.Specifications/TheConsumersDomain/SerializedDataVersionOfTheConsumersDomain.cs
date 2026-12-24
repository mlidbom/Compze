using Compze.SerializedData;

//The consumer's domain renamed and removed members in version 2 of its serialized data, and migrates no data stored before version 1.
[assembly: SerializedDataVersion(2, MinimumSupportedVersion = 1)]
