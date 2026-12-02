<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <RootNamespace>{{Namespace}}</RootNamespace>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <!-- Fallout's generated code is not part of the solution's public API. -->
    <GenerateDocumentationFile>false</GenerateDocumentationFile>
    <NoWarn>$(NoWarn);CS0649;CS0169</NoWarn>
  </PropertyGroup>

  <ItemGroup>
{{PackageReferences}}  </ItemGroup>

  <ItemGroup>
    <!-- Shown in the solution view: the parameters Fallout reads, e.g. the solution file. -->
    <None Include="..\.fallout\parameters.json" Link=".fallout\parameters.json" />
    <Content Include="..\Directory.Build.props" Link="Directory.Build.props" Condition="Exists('..\Directory.Build.props')" />
  </ItemGroup>

</Project>
