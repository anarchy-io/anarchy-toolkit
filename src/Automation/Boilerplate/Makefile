# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
ifndef MAKEFILE_PATH
MAKEFILE_PATH := $(abspath $(lastword $(MAKEFILE_LIST)))
endif
# Where the scripts live, relative to the project root. An including Makefile or the command line may set it; a
# value inherited from another project's make (which exports it) is ignored. An including Makefile that keeps the
# scripts elsewhere should prefer SCRIPTS_ROOT (e.g. 'SCRIPTS_ROOT := tools/'): shell completion reads this
# assignment literally, ignoring the condition, and can only follow the includes below when it resolves here.
ifneq ($(filter undefined environment,$(origin SCRIPTS_DIR)),)
SCRIPTS_DIR := $(SCRIPTS_ROOT)scripts
endif
# Project-specific target files listed by 'make help'; likewise only from an including Makefile or the command line.
ifneq ($(filter undefined environment,$(origin MAKE_EXTRA_TARGETS)),)
MAKE_EXTRA_TARGETS :=
endif
export MAKE_EXTRA_TARGETS

# Include one by one to keep CLI autocompletion support. A solution gets only the target files relevant to it (e.g. no
# packaging targets for applications); installing the boilerplate drops the includes of the files it does not have.
include $(SCRIPTS_DIR)/make/targets/globals.mk
include $(SCRIPTS_DIR)/make/targets/solution.mk
include $(SCRIPTS_DIR)/make/targets/application.mk
include $(SCRIPTS_DIR)/make/targets/code-quality.mk
include $(SCRIPTS_DIR)/make/targets/docker.mk
include $(SCRIPTS_DIR)/make/targets/mock-server.mk
include $(SCRIPTS_DIR)/make/targets/installation.mk
include $(SCRIPTS_DIR)/make/targets/packaging.mk
include $(SCRIPTS_DIR)/make/targets/packages.mk
include $(SCRIPTS_DIR)/make/targets/utilities.mk
include $(SCRIPTS_DIR)/make/targets/container.mk
include $(SCRIPTS_DIR)/make/targets/agents.mk
# Optional target files shipped by a preset; nothing happens when the folder is empty or absent.
-include $(wildcard $(SCRIPTS_DIR)/make/extra/*.mk)

.PHONY: help
help: art_logo #? Prints the available make targets
	@$(MAKE) help_dynamic

.PHONY: help_dynamic
help_dynamic:
	@$(SCRIPTS_DIR)/make/help.sh

%:
	@printf "\n%s UNKNOWN TARGET '%s' %s\n\n" '$(BG_RED)' '$(subst ','"'"',$@)' '$(CL_RESET)'
	@echo -e "Try running '${CL_YELLOW}make ${CL_CYAN}help${CL_RESET}' to see available commands\n"
# <<< anarchy-toolkit <<<
