# {{ProjectName}}

Tests of whole application flows, from the outside: requests to a running host, its pages or its jobs, with external
services served by the mock server. Organize them by flow rather than by the code under test.

Run them with `make test_end_to_end`. Shared fixtures and helpers belong in the common test project.

See [Testing](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html) and
[ADR 0008](https://anarchy-io.github.io/anarchy-toolkit/decisions/0008-test-levels.html).
