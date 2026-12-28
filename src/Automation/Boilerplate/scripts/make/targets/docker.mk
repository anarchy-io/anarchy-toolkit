# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
##############################
## LOCAL CONTAINER MANAGEMENT
##############################
#@ anarchy-environment

# Generated Make defaults must not mask saved preferences. Explicit adopter values
# (command-line, environment, or including Makefile) remain build overrides.
DOCKER_TARGET_OPTIONS = $(call ANARCHY_TARGET_SCALAR_IF_DEFINED,DOCKER_COMPOSE_FILE_NAME,--DockerComposeFile)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,DOCKER_PROJECT_NAME,--DockerProjectName)
DOCKER_START_OPTIONS = $(DOCKER_TARGET_OPTIONS)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,ARGS,--DockerArgs)$(call ANARCHY_TARGET_LIST_IF_DEFINED,WAIT_FOR,--DockerWaitFor)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,HEALTHY,--DockerWaitForHealthy)
FLYWAY_TARGET_OPTIONS = $(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,FLYWAY_IMAGE,--FlywayImage)$(call ANARCHY_TARGET_LIST_IF_NONEMPTY,FLYWAY_CONFIG_FILES,--FlywayConfigFiles)$(call ANARCHY_TARGET_LIST_IF_NONEMPTY,FLYWAY_LOCATIONS,--FlywayLocations)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,FLYWAY_NETWORK,--FlywayNetwork)

.PHONY: docker_info
docker_info: export ANARCHY_BUILD_TARGET = DockerInfo$(DOCKER_TARGET_OPTIONS)
docker_info: #? Outputs info about the host's Docker engine
	@$(SCRIPTS_DIR)/console/title.sh 'blue' 'Checking Docker Installation...'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: docker_stopall
docker_stopall: export ANARCHY_BUILD_TARGET = DockerStopAll$(DOCKER_TARGET_OPTIONS)
docker_stopall: #? Stops all docker containers running in the host (if any)
	@$(SCRIPTS_DIR)/console/title.sh 'red' 'Stopping all Docker containers running in the host'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: container_logs
container_logs: export ANARCHY_BUILD_TARGET = DockerLogs$(DOCKER_TARGET_OPTIONS)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,CONTAINER,--DockerContainer)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,ARGS,--DockerArgs)
container_logs: #? Prints the logs of running Docker containers
#+ CONTAINER|str|Allows to filter the logs of one specific container by name
#+ ARGS|str|Allows extra arguments to Docker's log command (default="")
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'DOCKER CONTAINER LOGS'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: start
start: export ANARCHY_BUILD_TARGET = DockerStart$(DOCKER_START_OPTIONS)
start: #? Starts the development environment
#+ ARGS|str|Allows extra arguments to Docker Compose's UP command (default="")
#+ WAIT_FOR|str|Space-separated containers to wait for after starting (default: saved docker.waitFor, otherwise none; set WAIT_FOR= to clear)
#+ HEALTHY|bool|Waits for WAIT_FOR containers to be healthy rather than running (default: saved docker.waitForHealthy, otherwise false)
	@$(SCRIPTS_DIR)/console/title.sh 'yellow' 'Starting the local development environment...'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: stop
stop: export ANARCHY_BUILD_TARGET = DockerStop$(DOCKER_TARGET_OPTIONS)
stop: #? Stops the development environment
	@$(SCRIPTS_DIR)/console/title.sh 'red' 'Stopping the local development environment...'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: restart
restart: export ANARCHY_BUILD_TARGET = DockerRestart$(DOCKER_TARGET_OPTIONS)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,CONTAINER,--DockerContainer)
restart: #? Restarts the development environment
#+ CONTAINER|str|Restarts only one specific container by name
	@$(SCRIPTS_DIR)/console/title.sh 'yellow' 'Restarting the local development environment...'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: destroy
destroy: export ANARCHY_BUILD_TARGET = DockerDestroy$(DOCKER_TARGET_OPTIONS)
destroy: #? Destroys the development environment
#! This removes the environment's volumes, and the data in them!
	@$(SCRIPTS_DIR)/console/title.sh 'red' 'Destroying the local development environment...'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: wait_running_container
wait_running_container: export ANARCHY_DOCKER_CONTAINER = $(call ANARCHY_MAKE_VALUE,CONTAINER)
wait_running_container: export ANARCHY_BUILD_TARGET = DockerWaitRunning$(DOCKER_TARGET_OPTIONS) --DockerContainer $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,CONTAINER))$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,TIMEOUT,--DockerTimeout)
wait_running_container: #? Waits for a container to be running
#+ CONTAINER|str|Name of the container (required)
#+ TIMEOUT|int|Seconds to wait (default=60)
	@test -n "$${ANARCHY_DOCKER_CONTAINER:-}" || { echo 'CONTAINER is required'; exit 1; }
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Verify container is running'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: wait_healthy_container
wait_healthy_container: export ANARCHY_DOCKER_CONTAINER = $(call ANARCHY_MAKE_VALUE,CONTAINER)
wait_healthy_container: export ANARCHY_BUILD_TARGET = DockerWaitHealthy$(DOCKER_TARGET_OPTIONS) --DockerContainer $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,CONTAINER))$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,TIMEOUT,--DockerTimeout)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,START_TIMEOUT,--DockerStartTimeout)
wait_healthy_container: #? Waits for a container to be running, then for its health check to pass
#+ CONTAINER|str|Name of the container (required)
#+ TIMEOUT|int|Seconds to wait for it to become healthy (default=60)
#+ START_TIMEOUT|int|Seconds to wait for it to be running first (default=180)
	@test -n "$${ANARCHY_DOCKER_CONTAINER:-}" || { echo 'CONTAINER is required'; exit 1; }
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Verify container is Healthy'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: prepare_test_environment
prepare_test_environment: export ANARCHY_BUILD_TARGET = PrepareTestEnvironment$(DOCKER_START_OPTIONS)$(FLYWAY_TARGET_OPTIONS)
prepare_test_environment: #? Starts and waits for the opted-in local test environment, then migrates if Flyway is enabled
#+ ARGS|str|Extra Docker Compose up arguments
#+ WAIT_FOR|str|Space-separated containers to wait for (default: saved docker.waitFor, otherwise none)
#+ HEALTHY|bool|Waits for the containers to be healthy rather than running (default: saved docker.waitForHealthy, otherwise false)
#+ FLYWAY_IMAGE|str|Flyway CLI image with tag or digest (default: redgate/flyway:11.8.2, if enabled)
#+ FLYWAY_CONFIG_FILES|str|Space-separated configuration files to mount, in loading order (required for Flyway unless configured)
#+ FLYWAY_LOCATIONS|str|Space-separated local migration directories to mount
#+ FLYWAY_NETWORK|str|Docker network for the Flyway container to join
	@$(SCRIPTS_DIR)/console/title.sh 'yellow' 'Preparing the local test environment...'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: flyway_migrate
flyway_migrate: export ANARCHY_BUILD_TARGET = FlywayMigrate$(DOCKER_TARGET_OPTIONS)$(FLYWAY_TARGET_OPTIONS)
flyway_migrate: #? Applies pending migrations in a one-shot Flyway container
#+ FLYWAY_IMAGE|str|Flyway CLI image with tag or digest (default: redgate/flyway:11.8.2)
#+ FLYWAY_CONFIG_FILES|str|Space-separated configuration files to mount, in loading order (required unless configured)
#+ FLYWAY_LOCATIONS|str|Space-separated local migration directories to mount
#+ FLYWAY_NETWORK|str|Docker network to join (default: Docker's default network)
	@$(SCRIPTS_DIR)/console/title.sh 'yellow' 'Applying Flyway migrations...'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: flyway_info
flyway_info: export ANARCHY_BUILD_TARGET = FlywayInfo$(FLYWAY_TARGET_OPTIONS)
flyway_info: #? Shows migration status in a one-shot Flyway container without starting Compose
#+ FLYWAY_IMAGE|str|Flyway CLI image with tag or digest (default: redgate/flyway:11.8.2)
#+ FLYWAY_CONFIG_FILES|str|Space-separated configuration files to mount, in loading order (required unless configured)
#+ FLYWAY_LOCATIONS|str|Space-separated local migration directories to mount
#+ FLYWAY_NETWORK|str|Docker network to join (default: Docker's default network)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Showing Flyway migration status...'
	${MAKE} anarchy SKIP_TITLE=true
# <<< anarchy-toolkit <<<
