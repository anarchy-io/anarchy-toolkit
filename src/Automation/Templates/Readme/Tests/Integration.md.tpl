# {{ProjectName}}

Tests of the solution's code against real dependencies: databases, brokers and HTTP services started locally (`make start`) or served by the mock server. Folders and namespaces mirror the code under test, like the unit tests.

Run them with `make test_integration`. Shared fixtures and helpers belong in the common test project.

See [Testing](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html) and
[ADR 0008](https://anarchy-io.github.io/anarchy-toolkit/decisions/0008-test-levels.html).
