namespace PostReleaseBindingCheck.Packages;

/// <summary>Where a <see cref="Package"/> of the <see cref="PostReleasePackageSet"/> comes from.</summary>
public enum PackageOrigin
{
   /// <summary>Packed from this commit: the release publishes it.</summary>
   ThisRelease,

   /// <summary>
   /// The newest version on the public feeds, nuget.org and the shared feed: the release leaves it as it is, so consumers<br/>
   /// keep getting this build.
   /// </summary>
   Published
}
