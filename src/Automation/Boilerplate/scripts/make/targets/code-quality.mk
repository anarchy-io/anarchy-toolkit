# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## CODE QUALITY
#############################
#@ anarchy-develop

.PHONY: lint
lint: #? Runs linter analysis on the whole solution
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running Lint Analysis'
	${MAKE} anarchy SKIP_TITLE=true TARGET="Lint"

.PHONY: lint_fix
lint_fix: #? Runs the linter auto-fixer on the whole solution
#+ AUTO_STAGE|bool|Restages files during pre-commit
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running Lint Auto-Fix'
	${MAKE} anarchy SKIP_TITLE=true TARGET="LintFix$(if $(filter true,$(call ANARCHY_MAKE_VALUE,AUTO_STAGE)), --AutoStageLintFixes true,)"

.PHONY: pull_request
pull_request: export ANARCHY_BUILD_TARGET = PullRequest$(DOCKER_TARGET_OPTIONS)
pull_request: #? Runs all tests and validations for the Pull Request CI-pipeline
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running Pull Request Checks'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: test
test: export ANARCHY_BUILD_TARGET = TestAll$(DOCKER_TARGET_OPTIONS)
test: #? Runs all solution tests
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running All Tests'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: test_unit
test_unit: #? Runs unit tests
#+ COMPILE|bool|Rebuilds the solution before running tests (DEFAULT=false)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running Unit Tests'
ifeq ($(call ANARCHY_MAKE_VALUE,COMPILE),true)
	unset ANARCHY_BUILD_TARGET; $(MAKE) compile
endif
	${MAKE} anarchy SKIP_TITLE=true TARGET="TestUnit"

.PHONY: test_integration
test_integration: export ANARCHY_BUILD_TARGET = TestIntegration$(DOCKER_TARGET_OPTIONS)
test_integration: #? Runs integration tests, preparing local services if the build opts in
#+ COMPILE|bool|Rebuilds the solution before running tests (DEFAULT=false)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running Integration Tests'
ifeq ($(call ANARCHY_MAKE_VALUE,COMPILE),true)
	unset ANARCHY_BUILD_TARGET; $(MAKE) compile
endif
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: test_end_to_end
test_end_to_end: export ANARCHY_BUILD_TARGET = TestEndToEnd$(DOCKER_TARGET_OPTIONS)
test_end_to_end: #? Runs end-to-end tests
#+ COMPILE|bool|Rebuilds the solution before running tests (DEFAULT=false)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Running End-to-End Tests'
ifeq ($(call ANARCHY_MAKE_VALUE,COMPILE),true)
	unset ANARCHY_BUILD_TARGET; $(MAKE) compile
endif
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: check_layering
check_layering: #? Verifies the layered architecture: references, imports, layer folders
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Checking Layering'
	${MAKE} anarchy SKIP_TITLE=true TARGET=CheckLayering

.PHONY: dependency_map
dependency_map: #? Generates docs/dependency-map.html: project references, layers and where the code lives
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Generating Dependency Map'
	${MAKE} anarchy SKIP_TITLE=true TARGET=GenerateDependencyMap
# <<< anarchy-toolkit <<<
