# Automation Preferences

Automation preferences are optional solution-level overrides for the Anarchy Toolkit's build and scaffolding defaults.
They live in one hidden file at the solution root, `./.anarchy-toolkit.json`; no configuration file is needed to use
the CLI, Anarchy automation components or Make targets. `{}`, a partial file, or no file at all are valid. Omitted values use
explicit in-code defaults, not layout inference.

The JSON Schema is [`anarchy-toolkit.schema.json`](../schemas/anarchy-toolkit.schema.json), published at
`https://anarchy-io.github.io/anarchy-toolkit/schemas/anarchy-toolkit.schema.json`. All properties are optional at
every level. Configured relative paths are relative to the solution root. The file stores policy only: never put
credentials, API keys, CI identity, build numbers, application selections, release project/increment/head selections,
or destructive-operation approvals in it.

More generally, do not persist operation inputs or code hooks: application names to run or publish, Docker operation
container names or extra arguments, force/dry-run/confirmation switches, appsettings reset, automatic staging,
delegates, predicates, telemetry callbacks, or transient process/state paths. Preferences are data policy, not secrets,
capabilities or a record of one particular operation.

## Resolution and defaults

For Anarchy builds, the underlying Fallout engine's normal resolution wins first (command-line parameters, environment variables and
`parameters.json` as resolved by Fallout), followed by an override in `.anarchy-toolkit.json`, then the toolkit's
in-code default or derived value. Existing build-member overrides remain available. The standalone `anarchy-toolkit`
CLI uses explicit command arguments before saved overrides and then its in-code defaults. A saved preference is a
default, never a lock: a command can override it for one operation.

## Which settings file?

These locations have different owners and lifetimes; use the one that matches the value:

| Location | Owner | What belongs there | Required? | Precedence |
|---|---|---|---|---|
| Command-line arguments, environment variables, or Make variables forwarded to a build | The caller; Fallout resolves build parameters | One-run choices such as a target's `--LayeringMode`, build configuration, test filter, app name, or operation flags | No | Explicit operation/build inputs take precedence over saved preferences. Fallout resolves its arguments, environment and parameter file using its own rules. |
| `.fallout/parameters.json` | Fallout | The solution selector (`Solution`) and stable Fallout build parameters; keep engine-owned settings here | Needed by a Fallout build host to identify its solution; not needed by `anarchy-toolkit bootstrap` | Fallout resolves its values before the Toolkit reads saved preferences. |
| Root `.anarchy-toolkit.json` | Anarchy Toolkit | Reusable, non-secret policy overrides from the settings inventory below | No | Used only when no explicit argument or resolved Fallout parameter supplies the value; omitted settings use in-code defaults. |

Do not copy the same value into both JSON files just to make it effective. Put a one-time exception in operation arguments;
put a repeatable build-host setting in Fallout's parameter file; put a reusable Toolkit policy override in
`.anarchy-toolkit.json`. Neither file is a place for credentials or transient operation approvals.

Layering follows the same explicit-override → saved-override → default model. With nothing saved or passed, the
effective baseline is folder mode under `src`: standard layers (`Core`, `Infrastructure`, `Bootstrap`, `Runtime`,
`Apps`), libraries under `src/Library`, and standard application folders `src/Apps/Apis`, `src/Apps/Jobs`,
`src/Apps/Ui` and `src/Apps/Cli` (all in the `Apps` layer). The effective layout is validated before use. The tool does not guess a mode from
project names or folders. Select prefix mode explicitly when needed; folder-only defaults are suppressed for prefix
mode. A single-application bootstrap can use `--layout single-app` (or explicitly set `libraryRoot: "src"` and one
application-folder mapping) without changing the global baseline. In prefix mode, the single-app intent is explicit:
`singleApplication: true` and `applicationName: "Shop"` produce the outer `Apps.Shop` project and its project/namespace
segment, with `Apps` as the outermost effective layer and no separate `Runtime` library. The toolkit never infers this layout from missing layers or
project names. With `--save-preferences`, bootstrap saves the intent, name, and effective layers for later scaffolds and
layering checks. Without it, no preferences file is created just for this choice; the suggested follow-up commands carry
`--layout single-app`, the application name, and the effective prefix-layer arguments.

Fallout parameters therefore remain the best way to make a one-command exception, while the root file is for a
deliberate reusable preference. Normal build execution never creates or updates this file. Preferences have one
solution-root location and no alternate-directory setting.

`--verbosity Quiet` also quiets the build's informational target output and defaults child-tool verbosity to quiet.
An explicit `--tool-verbosity` still takes precedence. Tests that invoke automation tasks directly pass quiet verbosity
so successful helper operations do not bury the test summary; errors remain failures rather than being silenced.

## Settings inventory

Use camelCase JSON names. The schema describes types, constraints and defaults; this table summarizes the supported
policy. A missing property is not an error. Some settings deliberately have no global default and are required only
by operations that need them.

| Section | Properties and purpose |
|---|---|
| `layering` | `mode`, `layers`, checked `root`, `libraryRoot`, `applicationFolders`, and prefix single-app `singleApplication` plus `applicationName`. Optional; effective omissions use the folder baseline above. Prefix mode does not inherit folder mappings or infer single-app intent. |
| `build` | `configuration`, production `sourceRoot`, `testsRoot`, `toolVerbosity`, `treatWarningsAsErrors`. `sourceRoot` is distinct from layering's checked root. |
| `tests` | `commonProject` (the shared, non-executable test project every test project references; default `Common`, i.e. `tests/Common`), `kindAliases`, VSTest `filter`, and Microsoft.Testing.Platform `testingPlatformArguments`. The two runner filter syntaxes remain separate. |
| `docker` | `composeFile`, `projectName`, startup `waitFor` list, `waitForHealthy`, readiness `timeout`, and `startTimeout`. |
| `mockServer` | `project`, `port`, `expectations`, `record`, `verbosity`, `ui`, extra `args`, `timeout`, `openApi`, and `openApiOutput`. |
| `documentation` | `dependencyMapOutput`, DocFX `apiReferenceConfig`, and `apiReferenceMetadataOutput`; derived output paths follow the configured parent paths. |
| `dependencies` | `versionLock` policy only. This does not grant permission to install a tool or upgrade packages. |
| `nuget` | Publishing `source` and `skipDuplicate`; never feed credentials or API keys. A feed is needed only for publishing. |
| `release` | Comparison `base` only. Project, increment and head are operation-specific. |
| `container` | `registry`, optional `imageName`, `dockerfile`, `runtimeIdentifier`. Image names and runtime remain derived when absent; tags are invocation-specific. A registry is needed only for image operations. |
| `agentSkills` | `prefix` and ordered, solution-relative `directories`; the first directory is the creation destination. Absolute paths and traversal are rejected for installation and synchronization. |
| `gitHooks` | `skipLintFix`, `skipTestStatic`, and `skipTestRuntime`; hook choice, force and dry-run remain operation-specific. |
| `boilerplate` | Default `items` and `exclude` selection; an explicit install selection wins. `preserve` lists solution-relative files (or folders ending with `/`) that boilerplate synchronization (`make boilerplate_sync`, `anarchy-toolkit upgrade`) never rewrites or creates, such as `["Makefile", "scripts/make/targets/utilities.mk"]`. |
| `scaffolding` | `swagger` (whether generated APIs include Swagger through `Anarchy.Toolkit.Runtime.Web.Swagger`; default `true`), `swaggerTheme` (the default Swagger UI theme choice; default `true`), `appSettings` (`shared`: applications use one `AppSettings` in the Infrastructure library and one `ModuleAppSettings` with `appsettings*.json` in the Bootstrap library; `isolated`: each application has its own. Bootstrap shares by default when the layout has both libraries, `--isolated-app-settings` opts out; later scaffolds follow the solution, detected from its `Directory.Build.props` unless this key is saved), `rootNamespace` (the root of generated namespaces; default the solution name) and `namespacePrefix` (put before the root, e.g. `Acme`; default none; the two are joined with a dot and never de-duplicated, so do not repeat the prefix in the root). |
| `aws` | `parameterStorePaths`: the Systems Manager Parameter Store paths loaded by generated entry points of applications that reference `Bootstrap.Aws` (the Lambda ones), in order, through one `AddAwsSystemsManagerParameterStore` call per entry point placed after the presets' host-builder lines and before the environment variables. Entries may contain `${env:NAME}`. Default: the path derived from the application name, as an optional source. |
| `workers` | `heartbeat` (whether `scaffold job` registers `AddHeartbeat()`; default `true`) and `health` (`selfHost`, the default, or `inProcess`). `scaffold job --container` uses in-process health and records `inProcess` only with `--save-preferences`; the saved value does not select a host for later scaffolds. |
| `presets` | A top-level list, not a section: the presets bootstrap applied (folders relative to the solution, or package ids with an optional `@version`). Later scaffolds read their modules, host-builder lines and packages from it. |

| `extensions` | A top-level object, not a section: free-form settings of other packages keyed by package id (`extensions.<PackageId>.<setting>`, for example `extensions.Acme.Toolkit.Build.region`). The Toolkit stores and shows them and never interprets them; `config set` and `config unset` accept them. Never store secrets. Readers call `AutomationPreferences.Get<T>("extensions.<PackageId>.<setting>")`. |

Collections replace rather than append. Explicit `false`, empty collections and supported empty strings can intentionally
override saved values. Do not copy the schema's defaults into the file just to make them effective.

## Inspect and edit preferences

The global tool and Anarchy build components use the same validated preference editor. `show` reports each effective
preference with its source (`saved value` or `in-code default`), separately from the saved document and schema fallbacks,
and does not create a file. It cannot show arguments for a different build invocation. The Anarchy build's
`ShowAnarchyPreferences` target labels active layering values supplied as Fallout parameters when they are passed to
that target. `set` accepts a JSON value, and `unset` removes that override so the next-precedence source applies:

```bash
anarchy-toolkit config show
anarchy-toolkit config set build.configuration '"Release"'
anarchy-toolkit config set docker.waitFor '["anarchy-db-postgres", "anarchy-infra-aws"]'
anarchy-toolkit config unset build.configuration
anarchy-toolkit config configure
```

The distributed Makefile wraps the corresponding Anarchy build targets:

```bash
make config_show
make config_set KEY=build.configuration VALUE='"Release"'
make config_unset KEY=build.configuration
make config_configure
```

Quote JSON values so the complete value reaches the command as one argument; strings require JSON double quotes inside
the shell quoting, while booleans, arrays and objects are JSON literals.

Edits are always explicit. `set` merges only the selected property and preserves unrelated preferences. It rejects
unknown keys, secrets and invocation-only settings; validates the resulting document and effective combinations
before writing; and writes atomically. An invalid existing file is reported and left untouched. `configure` previews
the proposed changes and asks before saving. Neither editing route runs builds, installs dependencies, publishes,
stages files or grants destructive-operation permissions.

## Generated namespaces

A generated project's namespace is the root namespace followed by its folders under `src` (the `Library` segment
stays): with root `Acme.Orders`, `src/Library/Core` is `Acme.Orders.Library.Core` and `src/Apps/Apis/Orders` is
`Acme.Orders.Apps.Apis.Orders`. Tests use `<root>.Tests.<Kind>` and the build host `<root>.Build`; the build folder stays
`./build` and file names keep the solution name. The root is `scaffolding.namespacePrefix` + `scaffolding.rootNamespace`
(default: the solution name), overridden per command by `--root-namespace` and `--namespace-prefix` on `bootstrap`
and `scaffold`, which save them only with `--save-preferences`.

The two settings complement each other: the prefix is joined to the root with a dot, and nothing is de-duplicated. A
value repeated in both appears twice. With prefix `Acme` and root `Acme.Orders` the namespaces start with
`Acme.Acme.Orders`; use prefix `Acme` with root `Orders` (or no prefix with root `Acme.Orders`). Without a root, the
solution name is the root, so `Shop` with prefix `Acme` gives `Acme.Shop`. This also applies when a preset sets
`scaffolding.namespacePrefix` (as in the example below) and you pass a `--root-namespace` that already starts with it.

To produce a specific layout, combine the namespace with the layers, for example:

```bash
anarchy-toolkit bootstrap Shop --root-namespace Acme.Orders \
  --layering-layers '["Core","Infrastructure","Bootstrap","Apps"]' --save-preferences
```

## Presets

A preset is how a company layer reaches new solutions without changing the toolkit: a folder (or a NuGet package)
with an `anarchy-preset.json` manifest (schema: `docs/portal/schemas/anarchy-preset.schema.json`). Select it with
`anarchy-toolkit bootstrap <Name> --preset <path|id[@version]>` (repeatable; later presets win key by key). A package id
is read from the NuGet global packages folder (`NUGET_PACKAGES`, else `~/.nuget/packages`), at its root or in a
`preset` folder; restore it first, the tool never downloads anything. A preset never carries credentials.

| Manifest part | Effect |
|---|---|
| `id`, `version` | Identify the preset. |
| `preferences` | Merged into `.anarchy-toolkit.json` at bootstrap, section by section: for example `layering.layers`, `scaffolding.rootNamespace`, `scaffolding.namespacePrefix`, `aws.parameterStorePaths`, `workers.health`, `workers.heartbeat`. |
| `sources` | `{ key, url, patterns }`: written into the managed block of `nuget.config` (`packageSources` and `packageSourceMapping`). |
| `packages` | `{ id, version }` lists per application kind (`all`, `api`, `job`, `ui`): referenced by the applications, versions in `Directory.Packages.props`. With shared settings the Bootstrap library references the `all` ones. |
| `modules` | `{ usings, lines }`: module expressions applied with `UseModule` **before** the toolkit's modules. With shared settings they go into a generated `ModuleLibraryComposition` in the Bootstrap library, which every startup applies once; otherwise into each startup. |
| `hostBuilderHooks` | `{ usings, lines }`: statements written into every generated entry point's host-builder hook (`builder` in scope): override bodies for jobs, workers and Lambda, delegates of `RunWebHost` / `RunContainerWebHost`. Set the environment options there. |
| `build` | `{ packages, baseType, interfaces, usings }`: references of `build/_build.csproj`, the base type of `Build` (default `AnarchyBuild`), extra components such as `IContainerBuild`. |
| `boilerplate` | `{ source, target, overwrite }` files copied into the solution (kept when they exist, unless `overwrite` is `true`). `overwrite` replaces an existing file, such as the packaged `scripts/console/banner.sh`, and boilerplate synchronization (`make boilerplate_sync`, `anarchy-toolkit upgrade`) then never rewrites it, as if it were listed in `boilerplate.preserve`: it reads the solution's saved presets, so the preset must still be resolvable. Two paths are read by the generated solution with no further edit: `Directory.Build.local.props`, imported by the generated `Directory.Build.props` (add analyzers or version settings solution-wide), and `scripts/make/extra/*.mk`, included by the Makefile after the distributed targets and listed by `make help` (ship its scripts the same way). Both are no-ops when absent; new solutions get the props import, existing solutions get the Makefile line through `make boilerplate_sync`. |
| `preserve` | Solution-relative files (or folders ending with `/`) that boilerplate synchronization never rewrites. Bootstrap adds them to the solution's `boilerplate.preserve` preference, skipping entries it already lists, so the solution can see and edit them. |
| `skills` | A folder of agent skills installed with `--with-skills`, or later with `anarchy-toolkit skills install --preset <reference>`. |

```json
{
  "id": "Acme.Toolkit.Preset",
  "preferences": { "scaffolding": { "namespacePrefix": "Acme" }, "aws": { "parameterStorePaths": ["/acme/${env:STAGE}/${env:APP}"] } },
  "sources": [{ "key": "acme", "url": "https://nuget.acme.example/v3/index.json", "patterns": ["Acme.*"] }],
  "packages": { "all": [{ "id": "Acme.Toolkit.Telemetry", "version": "1.4.0" }] },
  "modules": { "usings": ["Acme.Toolkit.Telemetry"], "lines": ["new ModuleAcmeTelemetry()"] },
  "hostBuilderHooks": { "usings": ["Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration"], "lines": ["AppEnvironments.Configure(options => options.LocalEnvironments.Add(\"Sandbox\"))"] },
  "build": { "packages": [{ "id": "Acme.Toolkit.Build", "version": "1.0.0" }], "baseType": "AcmeBuild", "interfaces": ["IContainerBuild"] }
}
```

Bootstrap saves the preset references as the top-level `presets` preference with the preset's own preferences: they are
the solution's deliberate choice, and later `scaffold` commands need them. A preset folder is always stored relative to
the solution's physical (symlink-resolved) root, and later commands resolve it against the physical root too, so the
reference keeps working whether you reach the solution through a symbolic link (such as macOS's `/var` to
`/private/var`) or its real path.

### Install a preset package

In a throwaway directory outside the solution, create `PresetRestore.csproj`, substituting the preset package ID and
version:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup><PackageReference Include="Preset.Package" Version="1.0.0" /></ItemGroup>
</Project>
```

Restore against the feed, then bootstrap into a new directory (replace the feed URL, ID and version as needed):

```bash
dotnet restore PresetRestore.csproj --source "<feed-url>"
anarchy-toolkit bootstrap MyApp --output ./MyApp --preset Preset.Package
```

Add other `--source` options if dependencies need additional feeds. Restore and bootstrap must use the same global
packages folder: `NUGET_PACKAGES`, if set, otherwise `~/.nuget/packages`. If NuGet config redirects the global packages
folder, set `NUGET_PACKAGES` for both commands. Use `--preset Preset.Package@1.0.0` to select a specific installed
version. Alternatively, use `--preset <folder>` for a folder containing `anarchy-preset.json`; no package restore is
needed. Keep feed credentials in NuGet's credential configuration, not the preset.

### Test a preset

[`Anarchy.Toolkit.Testing.Automation`](../packages/Testing.Automation/README.md) runs a preset's verification from a test
project: `PresetVerificationRun.RunAsync` bootstraps a solution with the preset, scaffolds a container API, a Lambda API and
a container job, runs `CheckLayering`, builds every host in Release with warnings as errors (NuGet advisories NU1901-NU1904 stay warnings) and probes each host's health
against a fake Systems Manager endpoint. Every host must answer `healthy` and request exactly the expected Parameter
Store paths; check what the preset adds in the per-host `VerifyHost` callback. It drives the installed `anarchy-toolkit`
tool by default.

## Saving during bootstrap or scaffolding

Bootstrap and scaffold do not save preferences automatically, except what a selected preset sets. Use `--save-preferences` to request persistence.
Interactive wizards offer to save the selected, persistable preferences and default the answer to **No**. Noninteractive
commands save only when the explicit flag is passed. Only preferences deliberately selected for that operation are
saved; transient identifiers and the rest of the effective configuration are not copied. Existing unrelated settings
are preserved.

Without saving, generation still uses the selected layout for that invocation and reports any nondefault layout
arguments that later commands need. An adopter can repeat those arguments or provide them from a custom skill; a
preferences file is a reproducibility convenience, not a prerequisite.
