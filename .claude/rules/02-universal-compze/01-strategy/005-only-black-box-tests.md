Anything and everything we test should be tested through black box testing of the public API only.

If, for instance, you are about to write tests for an internal implementation detail such as a serializer used by some library, stop, and instead test what is externally observable by a normal consumer of the library.
* A message reaches the receiver with the correct data intact
* A taggregate is roundtripped to the tevent store with no data lost, etc. 
 
Unless we are building a public serialization library, the serializer MUST stay internal, and should NOT be tested in isolation.
The same applies to all implementation details of that kind.

If a consumer can't bring the library into the state we imagine we need to test, it is literally pointless to test it.

# When tests supposedly need a capability the public API lacks
1. Determine how to test it using the public API. If that is impossible, seriously question whether the test is needed.
2. Use a shipped public testing package (the `Compze.Tessaging.Hosting.Testing` pattern) — a first-class testing surface, not a breach of the library's encapsulation.
3. Use `*.InternalSpecifications` (below) as the last resort.

# Do NOT make the internals of a library visible to a test project using InternalsVisibleTo
If doing so seems unavoidable for some reason, use a separate test project dedicated to internals. Name it *.InternalSpecifications. This is enforced: Compze.Tests.CodePolicies' TestProjectInternalsVisibleToPolicy fails when a test project with neither Internals nor InternalSpecifications in its name receives an InternalsVisibleTo grant. Do so as rarely as possible. The vast majority of tests should use only the public API, and the need for any InternalSpecifications projects should be periodically re-evaluated. They are probably useful only as scaffolding while building new functionality based on the internal abstractions. Once the public functionality is in place and has its own tests, the tests of the internals will usually have lost their value, since the tests of the public API should already test all usages of the internals that are actually possible.

# Do use InternalsVisibleTo between library projects to keep things out of the public API.