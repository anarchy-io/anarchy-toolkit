# {{ProjectName}}

An HTTP mock server host, standing in for the external services the applications and tests call. It serves the JSON
expectations under `mocks/` and a UI to inspect the requests it receives; it is not a test project.

Run it with `make mock_server`; add expectations to `mocks/`, or sync them from an OpenAPI specification.

See the [Mock server guide](https://anarchy-io.github.io/anarchy-toolkit/guides/mock-server.html).
