# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## PROJECT COMPILATION
#############################
#@ anarchy-develop

.PHONY: clean
clean: #? Cleans build outputs across the solution
	@$(SCRIPTS_DIR)/console/title.sh 'red' 'Cleaning Up Solution'
	${MAKE} anarchy SKIP_TITLE=true TARGET=Clean

.PHONY: build
build: #? Cleans and builds the full solution
	@$(SCRIPTS_DIR)/console/title.sh 'yellow' 'Building Solution'
	${MAKE} anarchy SKIP_TITLE=true TARGET=Build

.PHONY: compile
compile: #? Compiles the solution
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Compiling Solution'
	${MAKE} anarchy SKIP_TITLE=true TARGET=Compile

.PHONY: list_projects
list_projects: #? Lists all projects within the solution
	${MAKE} anarchy SKIP_TITLE=true TARGET=ListProjects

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

.PHONY: run_apps
run_apps: #? Runs multiple runnable (OutputType=Exe) projects under src/ in parallel
#+ APP_NAMES|str|Comma-separated names of the applications to run
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Running Apps: ${APP_NAMES}'
	${MAKE} anarchy SKIP_TITLE=true TARGET="RunApps --AppNames ${APP_NAMES}"
# <<< anarchy-toolkit <<<
