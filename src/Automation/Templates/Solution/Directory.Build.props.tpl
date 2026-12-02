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
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <NoWarn>$(NoWarn);1591</NoWarn>
  </PropertyGroup>

  <!-- Embedded resources -->
  <ItemGroup>
    <EmbeddedResource Include="**\Queries\**\*.sql" />
  </ItemGroup>

  <!-- CPM visible from all projects -->
  <ItemGroup>
    <Content Include="$(MSBuildThisFileDirectory)Directory.Packages.props" Condition="Exists('$(MSBuildThisFileDirectory)Directory.Packages.props')" Pack="false">
      <Link>Directory.Packages.props</Link>
    </Content>
  </ItemGroup>

</Project>
