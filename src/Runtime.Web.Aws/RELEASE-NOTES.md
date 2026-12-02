## Releases

### 3.1.0

- Follows `Runtime.Web` 3.1.0 and `Bootstrap` 2.2.0.

### 3.0.0

- Add `AwsWebAppMultiTriggerEntryPointBase<T>`: REST, HTTP API 2.0 and ALB handlers over the same startup, one host per invoked trigger, and opt-in response streaming.
- Both entry points flush buffered metrics after every invocation; the trace id startup filter is registered once.
- Update dependencies for the current package release.

### 2.0.0

- Expose host configuration hooks for the existing Lambda web entry point.
- feat(Core)!: Add health and telemetry extension points
- feat(Infrastructure): Add configurable provider and messaging seams
- feat(Bootstrap)!: Classify environments safely and configure AWS secrets
- feat(Runtime)!: Add hosting health workers and UI extensibility
- build(solution): Register cache packages and update tooling

### 1.0.0

- Introduced the package with the AWS implementations extracted from its provider-neutral parent.
