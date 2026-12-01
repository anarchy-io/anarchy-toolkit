# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## APPLICATIONS
#############################
#@ anarchy-develop

.PHONY: anarchy_run_app
anarchy_run_app: #? Runs one of the solution applications via the Build project
#+ APP_NAME|str|Name of the application to run
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Running App: ${APP_NAME}'
	${MAKE} anarchy SKIP_TITLE=true TARGET="RunApp --AppName ${APP_NAME}"

.PHONY: run_app
run_app: #? Runs one of the solution applications in the CLI
#+ PROJECT|str|Path to the application's project
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running App: ${PROJECT}'
	@dotnet run --property:Configuration=Release --project ${PROJECT}

.PHONY: appsettings
appsettings: #? Generates the untracked appsettings.Development.json files from their appsettings.json.template
#+ RESET|bool|Ask again for every template key, offering the current value as default (DEFAULT=false)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Generating Development AppSettings'
ifeq ($(RESET),true)
	${MAKE} anarchy SKIP_TITLE=true TARGET="GenerateAppSettings --reset-app-settings"
else
	${MAKE} anarchy SKIP_TITLE=true TARGET=GenerateAppSettings
endif
# <<< anarchy-toolkit <<<
