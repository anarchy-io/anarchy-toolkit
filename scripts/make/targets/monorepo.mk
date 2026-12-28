#############################
## MONOREPO
#############################
#@ anarchy-monorepo

TOOL_PROJECT := $(abspath src/Automation.Build.Cli/Automation.Build.Cli.csproj)

$(call ANARCHY_MAKE_UNEXPORT_COMMAND_LINE,CHECK NO_BUILD TOOL_ARGS TOOL_DIR)

.PHONY: run_dotnet_tool
run_dotnet_tool: export ANARCHY_TOOL_ARGS_RAW = $(call ANARCHY_MAKE_VALUE,TOOL_ARGS)
run_dotnet_tool: export ANARCHY_TOOL_DIR_RAW = $(call ANARCHY_MAKE_VALUE,TOOL_DIR)
run_dotnet_tool: #? Runs the anarchy-toolkit tool from source, to test it locally
#+ TOOL_ARGS|str|Arguments for the tool, parsed as a shell-style argument list without command substitution
#+ TOOL_DIR|str|Directory to run it in, where scaffold looks for a solution (defaults to the current one)
	@$(SCRIPTS_DIR)/console/title.sh 'green' 'Running anarchy-toolkit'
	@set -euo pipefail; \
	parsed_tool_args_file="$$(mktemp)"; \
	trap 'rm -f "$$parsed_tool_args_file"' EXIT; \
	"$(SCRIPTS_DIR)/make/argument-lexer.sh" "$${ANARCHY_TOOL_ARGS_RAW:-}" > "$$parsed_tool_args_file"; \
	args=(); \
	while IFS= read -r -d '' argument; do \
		args+=("$$argument"); \
	done < "$$parsed_tool_args_file"; \
	rm -f "$$parsed_tool_args_file"; \
	trap - EXIT; \
	tool_dir="$${ANARCHY_TOOL_DIR_RAW:-$$PWD}"; \
	cd "$$tool_dir" && dotnet run --project '$(subst ','"'"',$(TOOL_PROJECT))' -- "$${args[@]+$${args[@]}}"

#############################
## DOCUMENTATION
#############################

DOCS_DIR := $(abspath docs/portal)
DOCS_API_DIR := $(abspath docs/api-reference)

# Install the gems in the user's gem directory instead of the system Ruby's (e.g. /opt/homebrew),
# which often isn't writable. Bundler appends ruby/<version>, matching `gem env user_gemhome`.
# Exported so `bundle exec` in the targets below resolves the gems from the same place.
export BUNDLE_PATH ?= $(HOME)/.local/share/gem

.PHONY: docs_sync
docs_sync: #? Copies the package and sample READMEs into the documentation site
	@$(DOCS_DIR)/scripts/sync-readmes.sh

.PHONY: skills_docs_sync
skills_docs_sync: #? Copies the conventions, decisions and onboarding guides into the distributed skills' references
#+ CHECK|bool|Only check that the skill is up to date, failing otherwise (as CI does)
	@$(DOCS_DIR)/scripts/sync-skill-docs.sh $(if $(filter true,$(call ANARCHY_MAKE_VALUE,CHECK)),--check,)

.PHONY: docs_install
docs_install: #? Installs the documentation site's Ruby gems (needs Ruby and Bundler)
	@cd "$(DOCS_DIR)" && bundle install

.PHONY: docs_build
docs_build: docs_sync docs_install #? Builds the documentation site into docs/portal/_site
	@cd "$(DOCS_DIR)" && bundle exec jekyll build

.PHONY: docs_serve
docs_serve: docs_sync docs_install #? Serves the documentation site locally with live reload
	@cd "$(DOCS_DIR)" && bundle exec jekyll serve --livereload

.PHONY: docs_api_build
docs_api_build: #? Builds the DocFX API reference into artifacts/docs-api
	${MAKE} anarchy SKIP_TITLE=true TARGET=GenerateApiReference

DOCS_API_OUTPUT := $(abspath artifacts/docs-api)

.PHONY: docs_api_serve
docs_api_serve: $(if $(filter true,$(call ANARCHY_MAKE_VALUE,NO_BUILD)),,docs_api_build) #? Serves the DocFX API reference locally on http://localhost:8080
#+ NO_BUILD|bool|Serve the existing build as is, refreshing only its stylesheets (template and tokens), to check style changes quickly
ifeq ($(call ANARCHY_MAKE_VALUE,NO_BUILD),true)
	@set -e; \
		test -d "$(DOCS_API_OUTPUT)/public" || { echo "No API reference in $(DOCS_API_OUTPUT): run without NO_BUILD first" >&2; exit 1; }; \
		cp "$(DOCS_API_DIR)/template/public/main.css" "$(DOCS_DIR)/assets/css/tokens.css" "$(DOCS_API_OUTPUT)/public/"
endif
	@cd "$(DOCS_API_OUTPUT)" && python3 -m http.server 8080

.PHONY: samples_run_api
samples_run_api: #? Compiles and runs the API Sample application from the CLI
	@${MAKE} run_app PROJECT_PATH="./samples/Samples.Api/Samples.Api.csproj"

.PHONY: samples_run_job
samples_run_job: #? Compiles and runs the Job Sample application from the CLI
	@${MAKE} run_app PROJECT_PATH="./samples/Samples.Job/Samples.Job.csproj"

.PHONY: samples_run_mockserver
samples_run_mockserver: #? Compiles and runs the MockServer Sample application from the CLI
	@${MAKE} run_app PROJECT_PATH="./samples/Samples.MockServer/Samples.MockServer.csproj"

.PHONY: samples_run_ui
samples_run_ui: #? Compiles and runs the UI Sample application from the CLI
	@${MAKE} run_app PROJECT_PATH="./samples/Samples.Ui/Samples.Ui.csproj"

.PHONY: samples_run_worker
samples_run_worker: #? Compiles and runs the Worker Sample application from the CLI
	@${MAKE} run_app PROJECT_PATH="./samples/Samples.Worker/Samples.Worker.csproj"
