# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## MONOREPO APPLICATIONS
#############################
#@ anarchy-develop

.PHONY: anarchy_run_app
anarchy_run_app: #? Runs one of the solution applications via the Build project
#+ PROJECT_NAME|str|Name of the application to run
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Running App: ${PROJECT_NAME}'
	${MAKE} anarchy SKIP_TITLE=true TARGET="RunApp --AppName ${PROJECT_NAME}"

.PHONY: run_app
run_app: #? Runs one of the solution applications in the CLI
#+ PROJECT_PATH|str|Path to the application's project
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running App: ${PROJECT_PATH}'
	@dotnet run --property:Configuration=Release --project ${PROJECT_PATH}

.PHONY: run_apps
run_apps: #? Runs multiple runnable (OutputType=Exe) projects under src/ in parallel
#+ PROJECT_NAMES|str|Comma-separated names of the applications to run
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Running Apps: ${PROJECT_NAMES}'
	${MAKE} anarchy SKIP_TITLE=true TARGET="RunApps --AppNames ${PROJECT_NAMES}"
# <<< anarchy-toolkit <<<
