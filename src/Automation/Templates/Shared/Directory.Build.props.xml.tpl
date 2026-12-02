  <!-- The shared settings of {{Directory}}, copied next to every application and test assembly. -->
  <ItemGroup Condition="!$([System.Text.RegularExpressions.Regex]::IsMatch($([MSBuild]::MakeRelative('$(MSBuildThisFileDirectory)', '$(MSBuildProjectDirectory)')), '^({{Libraries}}|build([\\/]|$))'))">
    <Content Include="$(MSBuildThisFileDirectory){{Directory}}\appsettings*.json"
             Link="%(Filename)%(Extension)"
             CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>

