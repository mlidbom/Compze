# A merge to main that raises Compze's version is its release

Every release publishes all of Compze's packages at one version, the one `CompzeVersion.props` sets (Magnus,
2026-12-18). A change to a package gets its changelog entry in a file of its own,
`src/<PackageId>/changelog-entries/<any name>.md`, which the release moves into its section of the package's changelog.
Before preparing or making a release or changing Compze's version, load the `releasing-compze-packages`
skill. The haigent prepares and verifies the release on its work branch after its final merge of main. On
`compze-owner-rep`'s review and go, main fast-forwards to the verified commit and Create Releases starts immediately.
Magnus gave standing approval for this procedure on 2026-12-02, topic `b205074208c54f1289c06957e6bb53fe`.

The release gate requires a passing full CI run covering that commit, including the Release configuration. Create Releases
packs once for the shared feed and nuget.org. Tell the owner when the shared feed serves the version so consumers on
this machine, threadripper and CI can upgrade. A merge that doesn't raise the version publishes nothing.
