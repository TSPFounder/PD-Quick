# Building PD Quick

The solution uses relative paths and includes the required external library source snapshots under `External`.
Stable DLL inputs under `External/BuildReferences` preserve the existing library dependency arrangement.
No sibling DreamWorldMaker checkout on C: or D: is required.

Install Visual Studio/Build Tools with MSBuild, the .NET 10 SDK, and Windows desktop build support.
From the repository root, run:

```powershell
.\Build-Portable.ps1
```

Use `-AppOnly` to build the application and its dependencies, or `-Configuration Release`.
GitHub checkouts restore packages from NuGet.org into `.packages/restored`.
Local bundles with `.packages/feed` use that offline feed instead. Package caches are not committed.

The F: development copies retain external repository history locally. This repository tracks source files,
not embedded Git repositories or gitlinks, so a fresh clone includes the build inputs.
The source snapshots originate from the owner's ApplicationLibrary, CAD_Library, CommonObjectsLibrary,
FEMAP_Library, MathematicsLibrary, StructuresLibrary, and SystemsEngineeringLibrary repositories.

Application data continues to use the normal AppData location. Local DataSnapshot backups are not committed.
MATLAB, Fusion, Unreal, FEMAP, Office, and their licences remain separate installations.
