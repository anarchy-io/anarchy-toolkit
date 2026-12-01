# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## PACKAGE CHECKS
#############################
#@ anarchy-develop

.PHONY: check_package_hierarchy
check_package_hierarchy: #? Verifies the package hierarchy: same-layer references only to name ancestors or allowed pairs (needs IPackageHierarchyBuild)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Checking Package Hierarchy'
	${MAKE} anarchy SKIP_TITLE=true TARGET=CheckPackageHierarchy

.PHONY: api_reference
api_reference: #? Generates the DocFX API reference website from the compiled packages (needs IApiReferenceBuild)
#@ anarchy-maintenance
	${MAKE} anarchy SKIP_TITLE=true TARGET=GenerateApiReference
# <<< anarchy-toolkit <<<
