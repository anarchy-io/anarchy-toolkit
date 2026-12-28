# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## MONOREPO APPLICATIONS
#############################
#@ anarchy-develop

.PHONY: anarchy_run_app
anarchy_run_app: export ANARCHY_PROJECT_NAME = $(call ANARCHY_MAKE_VALUE,PROJECT_NAME)
anarchy_run_app: export ANARCHY_BUILD_TARGET = RunApp$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,PROJECT_NAME,--AppName)
anarchy_run_app: #? Runs one of the solution applications via the Build project
#+ PROJECT_NAME|str|Name of the application to run
	@[[ "$${ANARCHY_PROJECT_NAME}" =~ [^[:space:]] ]] || { echo 'PROJECT_NAME is required'; exit 1; }
	@$(SCRIPTS_DIR)/console/title.sh 'green' "Running App: $${ANARCHY_PROJECT_NAME}"
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: run_app
run_app: export ANARCHY_PROJECT_PATH = $(call ANARCHY_MAKE_VALUE,PROJECT_PATH)
run_app: #? Runs one of the solution applications in the CLI
#+ PROJECT_PATH|str|Path to the application's project
	@test -n "$${ANARCHY_PROJECT_PATH:-}" || { echo 'PROJECT_PATH is required'; exit 1; }
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' "Running App: $${ANARCHY_PROJECT_PATH}"
	@dotnet run --property:Configuration=Release --project "$${ANARCHY_PROJECT_PATH}"

.PHONY: run_apps
run_apps: export ANARCHY_PROJECT_NAMES = $(call ANARCHY_MAKE_VALUE,PROJECT_NAMES)
run_apps: export ANARCHY_BUILD_TARGET = RunApps --AppNames$(if $(strip $(call ANARCHY_MAKE_VALUE,PROJECT_NAMES)), $(space)$(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,PROJECT_NAMES)))
run_apps: #? Runs multiple runnable (OutputType=Exe) projects under src/ in parallel
#+ PROJECT_NAMES|str|Comma-separated names of the applications to run
	@$(SCRIPTS_DIR)/console/title.sh 'green' "Running Apps: $${ANARCHY_PROJECT_NAMES}"
	${MAKE} anarchy SKIP_TITLE=true
# <<< anarchy-toolkit <<<
