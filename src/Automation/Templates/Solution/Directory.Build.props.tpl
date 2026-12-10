<Project>

  <!-- Build configuration -->
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>14.0</LangVersion>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <!-- Code analysis and documentation -->
  <PropertyGroup>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <WarningsNotAsErrors>$(WarningsNotAsErrors);NU1901;NU1902;NU1903;NU1904</WarningsNotAsErrors>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <NoWarn>$(NoWarn);1591</NoWarn>
  </PropertyGroup>

  <!-- Embedded resources -->
  <ItemGroup>
    <EmbeddedResource Include="**\Queries\**\*.sql" />
  </ItemGroup>

  <!-- Optional solution-wide settings shipped by a preset -->
  <Import Project="Directory.Build.local.props" Condition="Exists('$(MSBuildThisFileDirectory)Directory.Build.local.props')" />

  <!-- CPM visible from all projects -->
  <ItemGroup>
    <Content Include="$(MSBuildThisFileDirectory)Directory.Packages.props" Condition="Exists('$(MSBuildThisFileDirectory)Directory.Packages.props')" Pack="false">
      <Link>Directory.Packages.props</Link>
    </Content>
  </ItemGroup>

</Project>
