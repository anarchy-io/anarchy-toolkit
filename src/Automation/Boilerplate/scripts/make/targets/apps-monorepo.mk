# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## MONOREPO APPLICATIONS
#############################
#@ anarchy-develop

.PHONY: run_apps
run_apps: #? Runs multiple runnable (OutputType=Exe) projects under src/ in parallel
#+ APP_NAMES|str|Comma-separated names of the applications to run
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Running Apps: ${APP_NAMES}'
	${MAKE} anarchy SKIP_TITLE=true TARGET="RunApps --AppNames ${APP_NAMES}"
# <<< anarchy-toolkit <<<
