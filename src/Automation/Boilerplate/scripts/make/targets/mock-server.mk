# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
##############################
## MOCK SERVER
##############################
#@ anarchy-environment

# Requires the build project to implement IMockServerBuild and the solution to hold a mock server host: a runnable
# project whose name ends in MockServer (or MOCK_PROJECT) calling MockServerEntryPoint.RunAsync(args).
MOCK_SERVER_OPTIONS = $(call ANARCHY_TARGET_SCALAR_IF_DEFINED,MOCK_PROJECT,--MockServerProject)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,PORT,--MockServerPort)$(call ANARCHY_TARGET_LIST_IF_DEFINED,EXPECTATIONS,--MockServerExpectations)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,RECORD,--MockServerRecord)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,VERBOSITY,--MockServerVerbosity)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,ARGS,--MockServerArgs)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,UI,--MockServerUi)

.PHONY: mock_server
mock_server: export ANARCHY_BUILD_TARGET = MockServerRun$(MOCK_SERVER_OPTIONS)
mock_server: #? Runs the mock server in the foreground until Ctrl+C
#+ MOCK_PROJECT|str|Mock server host project (default: the runnable project whose name ends in MockServer)
#+ PORT|int|Port (default: 6001, or the next free one)
#+ EXPECTATIONS|str|Space-separated expectation files, directories or globs (default: saved preference; set EXPECTATIONS= to clear)
#+ RECORD|str|Record file (default: saved preference, otherwise artifacts/mock-server/requests.jsonl; set RECORD= to clear)
#+ VERBOSITY|str|quiet, minimal, normal, detailed or diagnostic (default: normal)
#+ ARGS|str|Extra mock server arguments, e.g. '--watch'
#+ UI|bool|Serve the UI at /__mock/ui when the host has one (default: saved preference, otherwise true)
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Running the mock server'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: mock_server_start
mock_server_start: export ANARCHY_BUILD_TARGET = MockServerStart$(MOCK_SERVER_OPTIONS)
mock_server_start: #? Starts the mock server in the background
#+ MOCK_PROJECT|str|Mock server host project (default: the runnable project whose name ends in MockServer)
#+ PORT|int|Port (default: 6001, or the next free one)
#+ EXPECTATIONS|str|Space-separated expectation files, directories or globs (default: saved preference; set EXPECTATIONS= to clear)
#+ RECORD|str|Record file (default: saved preference, otherwise artifacts/mock-server/requests.jsonl; set RECORD= to clear)
#+ VERBOSITY|str|quiet, minimal, normal, detailed or diagnostic (default: normal)
#+ ARGS|str|Extra mock server arguments, e.g. '--watch'
#+ UI|bool|Serve the UI at /__mock/ui when the host has one (default: saved preference, otherwise true)
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Starting the mock server'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: mock_server_stop
mock_server_stop: #? Stops the background mock server
	@$(SCRIPTS_DIR)/console/title.sh 'red' 'Stopping the mock server'
	${MAKE} anarchy SKIP_TITLE=true TARGET=MockServerStop

.PHONY: test_integration_mocked
test_integration_mocked: export ANARCHY_BUILD_TARGET = TestIntegrationWithMockServer$(MOCK_SERVER_OPTIONS)$(DOCKER_TARGET_OPTIONS)
test_integration_mocked: #? Runs integration tests with the mock server (MOCKSERVER_URL)
#+ EXPECTATIONS|str|Space-separated expectation files, directories or globs (default: saved preference; set EXPECTATIONS= to clear)
#+ VERBOSITY|str|quiet, minimal, normal, detailed or diagnostic (default: normal)
#+ UI|bool|Serve the UI at /__mock/ui when the host has one (default: saved preference, otherwise true)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running Integration Tests with the mock server'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: test_end_to_end_mocked
test_end_to_end_mocked: export ANARCHY_BUILD_TARGET = TestEndToEndWithMockServer$(MOCK_SERVER_OPTIONS)$(DOCKER_TARGET_OPTIONS)
test_end_to_end_mocked: #? Runs end-to-end tests with the mock server (MOCKSERVER_URL)
#+ EXPECTATIONS|str|Space-separated expectation files, directories or globs (default: saved preference; set EXPECTATIONS= to clear)
#+ VERBOSITY|str|quiet, minimal, normal, detailed or diagnostic (default: normal)
#+ UI|bool|Serve the UI at /__mock/ui when the host has one (default: saved preference, otherwise true)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running End-to-End Tests with the mock server'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: mock_server_sync_openapi
mock_server_sync_openapi: export ANARCHY_BUILD_TARGET = MockServerSyncOpenApi$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,SPEC,--MockServerOpenApi)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,OUT,--MockServerOpenApiOutput)$(call ANARCHY_TARGET_LIST_IF_DEFINED,EXPECTATIONS,--MockServerExpectations)$(if $(filter true,$(call ANARCHY_MAKE_VALUE,DRY_RUN)), --MockServerOpenApiDryRun true,)
mock_server_sync_openapi: #? Adds expectations for new OpenAPI endpoints; never changes existing ones, reports changed or removed ones
#+ SPEC|str|OpenAPI or Swagger file (JSON or YAML) or URL (default: saved preference)
#+ OUT|str|Expectations directory (default: saved preference, then the first EXPECTATIONS directory, else tests/mocks)
#+ DRY_RUN|bool|Only report what would be added (DEFAULT=false)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Synchronizing mock server expectations with OpenAPI'
	${MAKE} anarchy SKIP_TITLE=true
# <<< anarchy-toolkit <<<
