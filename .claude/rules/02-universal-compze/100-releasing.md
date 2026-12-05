# A merge to main that changes a package is its release

Before preparing or making a release, changing a package version, or publishing a trial build, load the
`releasing-compze-packages` skill. The haigent prepares and verifies the release on its work branch after its final
merge of main. On `compze-owner-rep`'s review and go, main fast-forwards to the verified commit and Create Releases
starts immediately. Magnus gave standing approval for this procedure on 2026-12-02, topic `b205074208c54f1289c06957e6bb53fe`.

The release gate requires a passing full CI run covering that commit, including the Release configuration. Create Releases
packs once for the shared feed and nuget.org. Tell the owner when the shared feed serves the versions so consumers on
this machine, threadripper and CI can upgrade. A merge with no releasable packages publishes nothing.
