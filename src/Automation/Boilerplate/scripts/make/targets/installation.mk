# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## ENVIRONMENT BUILDING
#############################
#@ anarchy-develop

.PHONY: install
install: art_logo #? Sets up the development environment, restores dependencies and compiles
#+ ENV|str|Defaults to "dev"; "ci" skips local environment setup
#+ WITH_HOOKS|bool|Enable local GIT hooks (DEFAULT=false)
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Installing Environment'
ifneq ($(call ANARCHY_MAKE_VALUE,ENV),ci)
	@$(MAKE) install_dev_env
endif
	@$(MAKE) install_dependencies compile
ifeq ($(call ANARCHY_MAKE_VALUE,WITH_HOOKS),true)
	@$(MAKE) git_hooks_enable OPTIONS="--skip-test-runtime"
endif

.PHONY: install_dev_env
install_dev_env: #? Installs the SDK and configures the local development environment
	@$(SCRIPTS_DIR)/bootstrap/install-development-environment.sh

.PHONY: install_sdk
install_sdk: #? Installs or validates the .NET SDK required by global.json
	@$(SCRIPTS_DIR)/bootstrap/install-sdk.sh

.PHONY: install_dependencies restore
install_dependencies restore: #? Installs the dependency packages
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Installing Dependencies'
	${MAKE} anarchy SKIP_TITLE=true TARGET=Restore

.PHONY: rebuild
rebuild: #? Cleans and reinstalls the local development environment
	@$(MAKE) clean
	@$(MAKE) install
# <<< anarchy-toolkit <<<
