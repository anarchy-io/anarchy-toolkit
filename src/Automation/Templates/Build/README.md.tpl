# Build

This project hosts the solution's build, powered by Anarchy Toolkit and Fallout. It only runs the build:

- `make <target>` (run `make help` for the list);
- `scripts/build.anarchy.sh <Target>` or `scripts/build.anarchy.ps1 <Target>`;
- `dotnet run --project build/_build.csproj -- <Target>`.

It is excluded from the solution builds, so building, testing or packing the solution does not compile it, and it is
never packed or deployed: running the build compiles it on demand.

Application and library code belongs under the source root (`src/`), not here. Add custom build logic, such as
targets, parameters or component interfaces, in `build/Build.*.cs` files (for example, parts of a `partial` `Build`
class declared in `build/Build.cs`).
