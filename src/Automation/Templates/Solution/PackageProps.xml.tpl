  <!-- NuGet packages: each package's RELEASE-NOTES.md is packed as its release notes -->
  <PropertyGroup>
    <PackageReleaseNotes Condition="Exists('$(MSBuildProjectDirectory)/RELEASE-NOTES.md')">
      $([System.IO.File]::ReadAllText("$(MSBuildProjectDirectory)/RELEASE-NOTES.md"))
    </PackageReleaseNotes>
    <IncludeSymbols>true</IncludeSymbols>
    <SymbolPackageFormat>snupkg</SymbolPackageFormat>
  </PropertyGroup>


