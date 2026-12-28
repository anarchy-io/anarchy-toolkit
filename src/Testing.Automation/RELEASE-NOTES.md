## Releases

### 2.0.1

- Apply readiness deadlines to HTTP work, terminate owned child processes on cancellation, and normalize preset-verification roots. Rewrite only the two port literals in supported generated entry points; ports are not reserved.

### 2.0.0

- **Breaking:** the obsolete `PresetAcceptance*` types and `AcceptanceHostKind` are removed. Use `PresetVerificationRun`, `PresetVerificationOptions`, `PresetVerificationContext`, `PresetVerificationResult`, `PresetVerificationException` and `PresetHostKind`, to which they forwarded.

### 1.1.0

- chore(build): Keep NuGet advisories as warnings in this repository
  > NU1901-NU1904 are listed in WarningsNotAsErrors so a newly reported advisory cannot turn TreatWarningsAsErrors into a build failure on an otherwise unchanged commit.
- feat(Testing.Automation): Rename the preset run to verification and add health paths
  > The run is local (bootstrap, scaffold, layering check, build, health probe against a
  > fake Parameter Store), so PresetAcceptance* and AcceptanceHostKind become
  > PresetVerification* and PresetHostKind; the published names stay as [Obsolete]
  > wrappers. The run creates a missing Root, probes AdditionalHealthPaths on every host
  > and passes PORT to the container API like the job.

### 1.0.0

- Introduced `PresetAcceptanceRun`, the reusable preset acceptance run, with its fake Parameter Store, free-port, Lambda runner, health-probe and process helpers.
