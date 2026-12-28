# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## SOLUTION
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

.PHONY: appsettings
appsettings: #? Generates the untracked appsettings.Development.json files from their appsettings.json.template
#+ RESET|bool|Ask again for every template key, offering the current value as default (DEFAULT=false)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Generating Development AppSettings'
ifeq ($(call ANARCHY_MAKE_VALUE,RESET),true)
	${MAKE} anarchy SKIP_TITLE=true TARGET="GenerateAppSettings --reset-app-settings"
else
	${MAKE} anarchy SKIP_TITLE=true TARGET=GenerateAppSettings
endif
# <<< anarchy-toolkit <<<
