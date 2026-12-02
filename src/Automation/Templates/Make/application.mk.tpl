# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## APPLICATIONS
#############################
#@ anarchy-develop

.PHONY: anarchy_run_app
anarchy_run_app: #? Runs the main application via the Build project
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Running {{PROJECT_NAME}}'
	${MAKE} anarchy SKIP_TITLE=true TARGET="RunApp --AppName {{PROJECT_NAME}}"

.PHONY: run_app
run_app: #? Runs the main application in the CLI
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running {{PROJECT_NAME}}'
	@dotnet run --property:Configuration=Release --project {{PROJECT_NAME}}
# <<< anarchy-toolkit <<<
