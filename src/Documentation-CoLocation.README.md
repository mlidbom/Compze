# Documentation Co-Location Pattern

## Overview
Documentation markdown files and example code are co-located with the production source code they document. This eliminates parallel hierarchies and makes documentation trivially discoverable.

There are two co-located documentation conventions, split by audience:

- **`_docs/`** — public documentation: Compze's pages on [compze.net](https://compze.net/).
- **`dev_docs/`** — internal documentation supporting development: design narratives, investigation notes, TODO plans. Never published to the website.

Never mix the two: `dev_docs` content must not become part of the website, and website content does not belong in `dev_docs`. (The `Solution.UserDocs` and `Solution.DevDocs` projects in `src/SolutionStructure` surface each set in the solution explorer.)

## File Organization

```
src/Compze.Teventive/Taggregates/
├── ...production code...
├── _docs/                          ← Public documentation (published on compze.net)
│   ├── introduction.md             ← Documentation markdown
│   ├── toc.yml                     ← DocFX table of contents for this folder
│   └── introduction.cs             ← Example code for the docs (compiled ONLY into Compze.Tests.DocumentationExamples)
└── dev_docs/                       ← Internal development documentation (never published)
```

The pages that belong to no sproj here are in `_docs/` at the root of the repository, with their example code beside them: on type ids,
and on serialized data.

[compze.net-pages.json](../compze.net-pages.json) says which address on compze.net each folder or page has. When a page moves, its old
address goes under `moved` there: published packages link to it.

Files in `_docs/` folders:
- Contain markdown documentation and code examples
- Code examples are referenced via DocFX `[!code-csharp[](file.cs#region)]` includes
- Use the SAME namespace as the production code where practical
- Are visible and editable in production projects (appear in Solution Explorer)
- Participate in refactoring (rename a class and it updates in `_docs/` files too)
- Are NOT compiled into production assemblies
- ARE compiled into the project Compze.Tests.DocumentationExamples — so the compiler catches documentation rot when the API changes

## Technical Implementation

### Part 1: Production projects exclude `_docs` code from compilation

Each documented project excludes its example code from compilation while keeping it visible:

```xml
<!-- Exclude _docs files from compilation but keep them visible. -->
<ItemGroup>
  <Compile Remove="_docs\**\*.cs" />
  <None Include="_docs\**\*.cs" />
</ItemGroup>
```

### Part 2: Compze.Tests.DocumentationExamples compiles every example

`test/Compze.Tests.DocumentationExamples` links in and compiles every example, so a rename or API change that breaks an example breaks the
build instead of silently rotting. It references the projects and packages whose types the examples use.

### Part 3: compze.net is assembled from each fproj's pages

[Compze.Website](https://github.com/mlidbom/Compze.Website) builds the site from the pages that Compze, Compze.Tessaging and it
publish. Its README.md says how. In a page, link to any other page by its address, whichever repository it is in, such as
`~/Compze/Teventive/Taggregates/_docs/definition.md` or `~/docs/tessaging/introduction.md`.

- **A release publishes its pages,** in the job `pages` of `publish-nuget.yml`.
- **To publish a correction between releases,** make it on a branch from the last release's tag, push the branch, and run
  `gh workflow run publish-pages.yml --ref <branch>`. Merge it into main too, or the next release takes the correction back.

## File Template

**Example C# file** (`_docs/MyFeature.cs`):

```csharp
// ReSharper disable All

#pragma warning disable // Documentation example code: deliberately illustrative fragments, not production code.

namespace Compze.Tessaging;

/// <summary>
/// Example code for documentation purposes.
/// This file is visible in production projects but only compiled into Compze.Tests.DocumentationExamples.
/// </summary>
class MyFeatureExamples
{
   #region basic_example
   void UseTheFeature()
   {
      // Example code here
   }
   #endregion

   #region advanced_example
   void AdvancedUsage()
   {
      // More complex example
   }
   #endregion
}
```

## Markdown Usage

In your markdown file (e.g., `_docs/basics.md`):

```markdown
# My Feature

Here's how to use it:

[!code-csharp[](MyFeature.cs#basic_example)]

And for advanced usage:

[!code-csharp[](MyFeature.cs#advanced_example)]
```

Note: Since the markdown file is in the same `_docs/` folder as the code file, you can reference it with just the filename.

## Benefits

1. **Zero Navigation Overhead**
   - Documentation is exactly where the code is
   - No need to "go find the docs"

2. **Namespace Alignment**
   - Docs use real production namespaces
   - No artificial namespaces of the website

3. **Automatic Refactoring**
   - Rename a type → it updates in example code automatically
   - Move a file → documentation moves with it

4. **Single Source of Truth**
   - One namespace hierarchy
   - One folder structure
   - One place to look

5. **Easier Maintenance**
   - Change code and docs in the same commit
   - Same PR review for related changes
   - The compiler fails the build when an example rots, instead of the site silently rendering nothing

## Best Practices

1. **Use `#region` tags** in `_docs/*.cs` files to create named snippets for DocFX includes
2. **Disable warnings** at the file top with `#pragma warning disable` (with its rationale on the same line) since these are deliberately illustrative fragments, not production code
3. **Document the purpose** with XML comments explaining these are documentation examples
4. **Keep examples simple** and focused on illustrating one concept
5. **Use real types** from production code where possible to leverage refactoring
6. **Group related documentation** — put multiple related `.md` and `.cs` files in the same `_docs/` folder
7. **Speak the ubiquitous language** — pages, example files, and regions carry the same names the code does (a page about tevents is `tevent-naming.md`, never `event-naming.md`)

## Verification

To verify the setup works:

```powershell
# Production projects do NOT compile _docs example files; Compze.Tests.DocumentationExamples DOES — and fails on rotted examples:
C-Build

# compze.net builds with this checkout's pages, and every include and link in them resolves: fails, listing them, if one doesn't:
C-Build-Website           # with -Serve, it also shows the site
```
