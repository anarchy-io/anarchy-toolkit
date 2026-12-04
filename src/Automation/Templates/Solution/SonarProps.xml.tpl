  <!-- Sonar analyzers: applied by `dotnet format` (make lint_fix / make lint) and IDEs, kept out of compiler builds (see
       the target below). build/_build.csproj does not import this file, so the build host is never analyzed. -->
  <ItemGroup>
    <PackageReference Include="SonarAnalyzer.CSharp" PrivateAssets="all" IncludeAssets="analyzers" />
    <AdditionalFiles Include="$(MSBuildThisFileDirectory)SonarLint.xml" Link="SonarLint.xml" Visible="false" />
  </ItemGroup>

  <!-- Compiler builds skip the Sonar analyzers so lint findings never reach the build log or break
       TreatWarningsAsErrors; design-time builds (dotnet format, IDEs) keep them. Pass
       -p:RunSonarAnalyzersDuringBuild=true to list every Sonar finding, suggestions included, with -p:ErrorLog. -->
  <Target Name="RemoveSonarAnalyzersFromBuild" BeforeTargets="CoreCompile" Condition="'$(DesignTimeBuild)' != 'true' And '$(RunSonarAnalyzersDuringBuild)' != 'true'">
    <ItemGroup>
      <Analyzer Remove="@(Analyzer)" Condition="'%(Analyzer.NuGetPackageId)' == 'SonarAnalyzer.CSharp'" />
    </ItemGroup>
  </Target>

