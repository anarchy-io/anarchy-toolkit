---
name: anarchy-environment
description: "Local dependencies of an Anarchy Toolkit solution: start, stop, restart, inspect and destroy the Docker Compose environment (databases, brokers), wait for containers, read their logs, and run the HTTP mock server or test against it, including syncing mock expectations from an OpenAPI specification. Use it when applications or integration tests need local services."
---

# Local environment and mock server

## When to use

- Integration or end-to-end tests, or a running application, need a database, broker or other local service.
- An external HTTP API must be mocked, or its mock expectations refreshed from an OpenAPI specification.

## Workflows

**Docker environment** (`docker/docker-compose.yml` by default): `make start` brings it up; pass
`WAIT_FOR="db broker" HEALTHY=true` to block until those containers are healthy before running tests. Use
`make container_logs CONTAINER=<name>` when something fails against a container, and `make stop` when done.
- `make destroy` deletes the volumes and their data; `make docker_stopall` stops every container on the host,
  including other projects'. Ask the user before either.
- When `make start` fails, check `make docker_info` first: Docker may not be running.

**Automatic test preparation**: opt in with `ITestEnvironmentBuild` on the build class and configure
`docker.waitFor` and `docker.waitForHealthy` in `.anarchy-toolkit.json`. Integration and end-to-end targets start
and wait for Compose; unit tests do not. `make prepare_test_environment` runs the preparation without tests.
Containers and their volumes remain in place after testing.
`make test`, `test_integration`, `test_end_to_end`, `pull_request` and `flyway_migrate` forward an explicit
`DOCKER_COMPOSE_FILE_NAME` or `DOCKER_PROJECT_NAME`, like `make start`. If unset, saved preferences and defaults apply.
Configure readiness via `docker.waitFor` and `docker.waitForHealthy`, or use `make prepare_test_environment` to pass
`WAIT_FOR`, `HEALTHY` and `ARGS` explicitly for that preparation.

**Owned database migrations**: add `IFlywayBuild` to expose `make flyway_migrate` and `make flyway_info`, configured
with `FLYWAY_CONFIG_FILES`, `FLYWAY_LOCATIONS` and, for Compose services, `FLYWAY_NETWORK`. When combined with
`ITestEnvironmentBuild`, migration runs after Compose readiness and before tests. `make flyway_info` never starts
Compose. See the [Automation.Build package guide](https://anarchy-io.github.io/anarchy-toolkit/packages/Automation.Build/).

**Mock server** (a runnable project ending in `MockServer`): prefer `make mock_server_start` (background, waits until
ready, logs in `artifacts/mock-server/mock-server.log`) over `make mock_server`, which blocks until Ctrl+C. Stop it with
`make mock_server_stop`. `make test_integration_mocked` and `make test_end_to_end_mocked` start and stop it around the
tests and expose it as `MOCKSERVER_URL`. These test targets also forward the explicit Compose file or project name.
Recorded requests go to `artifacts/mock-server/requests.jsonl`.
Keep the listener on loopback for local tests. A remote bind does not enable authentication; hosts you configure can
opt into `MockServerOptions.ControlApiAuthorization` for `/__mock`. Stop a background server with the version that
started it before upgrading the build package: newer builds may not be able to verify its saved process identity.

Before concluding the mock server lacks something, check what it already does (guide:
https://anarchy-io.github.io/anarchy-toolkit/guides/mock-server.html, and the `Anarchy.Toolkit.Runtime.Web.MockServer` and
`Anarchy.Toolkit.Testing.MockServer` package READMEs in the NuGet cache):

| Need | Use |
|---|---|
| Fixed answers | Expectation files in MockServer's JSON shape |
| Computed answers, fake auth, proxying | A middleware in the host's `Program.cs`: `MockServerEntryPoint.RunAsync(args, server => server.Use(...))`; `context.GetMockServer().Expectation` is `null` when nothing matched |
| One answer for one test | `MockServerClient.AddExpectationAsync`, then `ResetAsync` |
| What the application sent | `AssertReceivedAsync` / `ShouldHaveReceived`, or `RecordedRequestsFile.Read(...)` after the run |
| Fail on unmocked calls | `RecordedRequestsFile.Read(...).ShouldAllHaveBeenMatched()` |
| Record a real upstream as expectations | The guide's recording middleware (forward unmatched requests, save each answer as a file); review before committing |

**Setting it up**: a runnable project ending in `MockServer` with `MockServerEntryPoint.RunAsync(args)`,
`IMockServerBuild` with `MockServerExpectations`, a pinned `MockServerPort`, `ResetAsync` between tests,
`AssertReceivedAsync` for what was sent and `ShouldAllHaveBeenMatched` for unmocked calls. Callbacks, templates and
proxy forwarding are not built in: use a middleware, such as the recording one.

**OpenAPI changes**: `make mock_server_sync_openapi SPEC=<file-or-url> DRY_RUN=true` first and show the user what
would be added; then run it without `DRY_RUN`. It only adds expectations for new endpoints and reports changed or
removed ones: update those by hand, and review and commit the new files.

## Commands

<!-- anarchy:commands:begin (generated by 'make skills_sync' from the Makefiles' #? comments) -->
| Command | What it does | Parameters |
|---|---|---|
| `make docker_info` | Outputs info about the host's Docker engine |  |
| `make docker_stopall` | Stops all docker containers running in the host (if any) |  |
| `make container_logs` | Prints the logs of running Docker containers | `CONTAINER` (str): Allows to filter the logs of one specific container by name<br>`ARGS` (str): Allows extra arguments to Docker's log command (default="") |
| `make start` | Starts the development environment | `ARGS` (str): Allows extra arguments to Docker Compose's UP command (default="")<br>`WAIT_FOR` (str): Space-separated containers to wait for after starting (default: saved docker.waitFor, otherwise none; set WAIT_FOR= to clear)<br>`HEALTHY` (bool): Waits for WAIT_FOR containers to be healthy rather than running (default: saved docker.waitForHealthy, otherwise false) |
| `make stop` | Stops the development environment |  |
| `make restart` | Restarts the development environment | `CONTAINER` (str): Restarts only one specific container by name |
| `make destroy` | Destroys the development environment **Warning:** This removes the environment's volumes, and the data in them! |  |
| `make wait_running_container` | Waits for a container to be running | `CONTAINER` (str): Name of the container (required)<br>`TIMEOUT` (int): Seconds to wait (default=60) |
| `make wait_healthy_container` | Waits for a container to be running, then for its health check to pass | `CONTAINER` (str): Name of the container (required)<br>`TIMEOUT` (int): Seconds to wait for it to become healthy (default=60)<br>`START_TIMEOUT` (int): Seconds to wait for it to be running first (default=180) |
| `make prepare_test_environment` | Starts and waits for the opted-in local test environment, then migrates if Flyway is enabled | `ARGS` (str): Extra Docker Compose up arguments<br>`WAIT_FOR` (str): Space-separated containers to wait for (default: saved docker.waitFor, otherwise none)<br>`HEALTHY` (bool): Waits for the containers to be healthy rather than running (default: saved docker.waitForHealthy, otherwise false)<br>`FLYWAY_IMAGE` (str): Flyway CLI image with tag or digest (default: redgate/flyway:11.8.2, if enabled)<br>`FLYWAY_CONFIG_FILES` (str): Space-separated configuration files to mount, in loading order (required for Flyway unless configured)<br>`FLYWAY_LOCATIONS` (str): Space-separated local migration directories to mount<br>`FLYWAY_NETWORK` (str): Docker network for the Flyway container to join |
| `make flyway_migrate` | Applies pending migrations in a one-shot Flyway container | `FLYWAY_IMAGE` (str): Flyway CLI image with tag or digest (default: redgate/flyway:11.8.2)<br>`FLYWAY_CONFIG_FILES` (str): Space-separated configuration files to mount, in loading order (required unless configured)<br>`FLYWAY_LOCATIONS` (str): Space-separated local migration directories to mount<br>`FLYWAY_NETWORK` (str): Docker network to join (default: Docker's default network) |
| `make flyway_info` | Shows migration status in a one-shot Flyway container without starting Compose | `FLYWAY_IMAGE` (str): Flyway CLI image with tag or digest (default: redgate/flyway:11.8.2)<br>`FLYWAY_CONFIG_FILES` (str): Space-separated configuration files to mount, in loading order (required unless configured)<br>`FLYWAY_LOCATIONS` (str): Space-separated local migration directories to mount<br>`FLYWAY_NETWORK` (str): Docker network to join (default: Docker's default network) |
| `make mock_server` | Runs the mock server in the foreground until Ctrl+C | `MOCK_PROJECT` (str): Mock server host project (default: the runnable project whose name ends in MockServer)<br>`PORT` (int): Port (default: 6001, or the next free one)<br>`EXPECTATIONS` (str): Space-separated expectation files, directories or globs (default: saved preference; set EXPECTATIONS= to clear)<br>`RECORD` (str): Record file (default: saved preference, otherwise artifacts/mock-server/requests.jsonl; set RECORD= to clear)<br>`VERBOSITY` (str): quiet, minimal, normal, detailed or diagnostic (default: normal)<br>`ARGS` (str): Extra mock server arguments, e.g. '--watch'<br>`UI` (bool): Serve the UI at /__mock/ui when the host has one (default: saved preference, otherwise true) |
| `make mock_server_start` | Starts the mock server in the background | `MOCK_PROJECT` (str): Mock server host project (default: the runnable project whose name ends in MockServer)<br>`PORT` (int): Port (default: 6001, or the next free one)<br>`EXPECTATIONS` (str): Space-separated expectation files, directories or globs (default: saved preference; set EXPECTATIONS= to clear)<br>`RECORD` (str): Record file (default: saved preference, otherwise artifacts/mock-server/requests.jsonl; set RECORD= to clear)<br>`VERBOSITY` (str): quiet, minimal, normal, detailed or diagnostic (default: normal)<br>`ARGS` (str): Extra mock server arguments, e.g. '--watch'<br>`UI` (bool): Serve the UI at /__mock/ui when the host has one (default: saved preference, otherwise true) |
| `make mock_server_stop` | Stops the background mock server |  |
| `make test_integration_mocked` | Runs integration tests with the mock server (MOCKSERVER_URL) | `EXPECTATIONS` (str): Space-separated expectation files, directories or globs (default: saved preference; set EXPECTATIONS= to clear)<br>`VERBOSITY` (str): quiet, minimal, normal, detailed or diagnostic (default: normal)<br>`UI` (bool): Serve the UI at /__mock/ui when the host has one (default: saved preference, otherwise true) |
| `make test_end_to_end_mocked` | Runs end-to-end tests with the mock server (MOCKSERVER_URL) | `EXPECTATIONS` (str): Space-separated expectation files, directories or globs (default: saved preference; set EXPECTATIONS= to clear)<br>`VERBOSITY` (str): quiet, minimal, normal, detailed or diagnostic (default: normal)<br>`UI` (bool): Serve the UI at /__mock/ui when the host has one (default: saved preference, otherwise true) |
| `make mock_server_sync_openapi` | Adds expectations for new OpenAPI endpoints; never changes existing ones, reports changed or removed ones | `SPEC` (str): OpenAPI or Swagger file (JSON or YAML) or URL (default: saved preference)<br>`OUT` (str): Expectations directory (default: saved preference, then the first EXPECTATIONS directory, else tests/mocks)<br>`DRY_RUN` (bool): Only report what would be added (DEFAULT=false) |
<!-- anarchy:commands:end -->
