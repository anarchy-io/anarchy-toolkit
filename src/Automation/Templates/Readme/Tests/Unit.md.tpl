# {{ProjectName}}

Fast, isolated tests of one class or function at a time, with every dependency replaced by a fake or a mock: no
network, database, file system or clock. Folders and namespaces mirror the code under test (`src/Core/Services/...`
is tested in `Core/Services/...`).

Run them with `make test_unit`. Shared fixtures and helpers belong in the common test project.

See [Testing](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html) and
[ADR 0008](https://anarchy-io.github.io/anarchy-toolkit/decisions/0008-test-levels.html).
