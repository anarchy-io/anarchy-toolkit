# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## UTILITIES
#############################
#@ anarchy-maintenance

ifndef ANARCHY_MAKE_TARGET_HELPERS
ANARCHY_MAKE_TARGET_HELPERS := true

# Wraps a scalar as one shell-style literal token for the TARGET lexer.
ANARCHY_MAKE_SHELL_LITERAL = '$(subst ','"'"',$(1))'

# Adds " <option> <value>" when the variable exists (even if empty): used by options where empty means clear.
ANARCHY_TARGET_SCALAR_IF_DEFINED = $(if $(filter undefined,$(origin $(1))),, $(2) $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,$(1))))

# Adds " <option> <value>" only when the variable has non-whitespace content.
ANARCHY_TARGET_SCALAR_IF_NONEMPTY = $(if $(strip $(call ANARCHY_MAKE_VALUE,$(1))), $(2) $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,$(1))))

# Adds " <option> <values...>" when the variable exists (even if empty): used by documented space-separated lists.
ANARCHY_TARGET_LIST_IF_DEFINED = $(if $(filter undefined,$(origin $(1))),, $(2) $(call ANARCHY_MAKE_VALUE,$(1)))

# Adds " <option> <values...>" only when the variable has non-whitespace content.
ANARCHY_TARGET_LIST_IF_NONEMPTY = $(if $(strip $(call ANARCHY_MAKE_VALUE,$(1))), $(2) $(call ANARCHY_MAKE_VALUE,$(1)))
endif

.PHONY: anarchy
# Wrappers export ANARCHY_BUILD_TARGET so an inherited command-line TARGET in MAKEFLAGS cannot override them.
anarchy: export ANARCHY_TARGET_RAW = $(call ANARCHY_MAKE_VALUE,TARGET)
anarchy: export ANARCHY_ENV_RAW = $(call ANARCHY_MAKE_VALUE,ENV)
anarchy: export ANARCHY_RELOAD_ENV_RAW = $(call ANARCHY_MAKE_VALUE,ANARCHY_RELOAD_ENV)
anarchy: #? Runs any target via the build project
#+ TARGET|str|Build target and parameters, parsed as a shell-style argument list without command substitution
#+ ENV|str|Set to "ci" to run it as a CI build (--IsCiBuild true)
#+ ANARCHY_RELOAD_ENV|bool|Reload the shell environment before running the build (default=true)
#+ ANARCHY_LOG_LEVEL|str|Build log level (default=Information)
ifneq ($(call ANARCHY_MAKE_VALUE,SKIP_TITLE),true)
	@$(SCRIPTS_DIR)/console/title.sh 'blue' 'Running Build Target'
endif
	@set -euo pipefail; \
	target="$${ANARCHY_BUILD_TARGET-$${ANARCHY_TARGET_RAW:-}}"; \
	unset ANARCHY_BUILD_TARGET; \
	if [ -z "$$target" ]; then \
		echo -e "\n${CL_RED}You must provide a TARGET=<TargetName> to execute a build task.${CL_RESET}\n"; \
		ANARCHY_RELOAD_ENV="$${ANARCHY_RELOAD_ENV_RAW:-}" "$(SCRIPTS_DIR)/build.anarchy.sh" --help; \
		exit; \
	fi; \
	parsed_args_file="$$(mktemp)"; \
	trap 'rm -f "$$parsed_args_file"' EXIT; \
	"$(SCRIPTS_DIR)/make/argument-lexer.sh" "$$target" > "$$parsed_args_file"; \
	args=(); \
	while IFS= read -r -d '' argument; do \
		args+=("$$argument"); \
	done < "$$parsed_args_file"; \
	rm -f "$$parsed_args_file"; \
	trap - EXIT; \
	if [ "$${ANARCHY_ENV_RAW:-}" = "ci" ]; then \
		has_ci=false; \
		for argument in "$${args[@]+$${args[@]}}"; do \
			case "$$argument" in \
				--IsCiBuild|--IsCiBuild=*) has_ci=true; break ;; \
			esac; \
		done; \
		if [ "$$has_ci" = false ]; then \
			args+=(--IsCiBuild true); \
		fi; \
	fi; \
	ANARCHY_RELOAD_ENV="$${ANARCHY_RELOAD_ENV_RAW:-}" "$(SCRIPTS_DIR)/build.anarchy.sh" "$${args[@]+$${args[@]}}"

.PHONY: anarchy_help
anarchy_help: export ANARCHY_RELOAD_ENV_RAW = $(call ANARCHY_MAKE_VALUE,ANARCHY_RELOAD_ENV)
anarchy_help: #? Prints the build project's help information
#+ ANARCHY_RELOAD_ENV|bool|Reload the shell environment before running the build (default=true)
#+ ANARCHY_LOG_LEVEL|str|Build log level (default=Information)
	@$(SCRIPTS_DIR)/console/title.sh 'blue' "Build Help"
	ANARCHY_RELOAD_ENV="$${ANARCHY_RELOAD_ENV_RAW:-}" $(SCRIPTS_DIR)/build.anarchy.sh --help

.PHONY: upgrade_dependencies
upgrade_dependencies: export ANARCHY_BUILD_TARGET = UpgradeDependencies$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,LOCK,--DependencyVersionLock)$(if $(filter true,$(call ANARCHY_MAKE_VALUE,UPGRADE)), --DependencyUpgrade true,)
upgrade_dependencies: #? Allows for upgrading all solution dependencies at once (powered by dotnet-outdated, https://github.com/dotnet-outdated/dotnet-outdated)
#+ LOCK|str|Specifies whether package versions should be partially locked. Possible values: "Major" (default), "Minor" or "None".
#+ UPGRADE|bool|Allow upgrading without prompting (DEFAULT=false)
	@$(SCRIPTS_DIR)/console/title.sh 'blue' 'UPGRADE DEPENDENCIES'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: art_logo
art_logo:
	@$(SCRIPTS_DIR)/console/banner.sh

.PHONY: git_get_head_sha
git_get_head_sha: #? Gets the current HEAD SHA of the Git repository
	@echo ${GIT_HEAD_SHA}

.PHONY: git_hooks_enable
git_hooks_enable: export ANARCHY_GIT_HOOK_OPTIONS_RAW = $(call ANARCHY_MAKE_VALUE,OPTIONS)
git_hooks_enable: export ANARCHY_RELOAD_ENV_RAW = $(call ANARCHY_MAKE_VALUE,ANARCHY_RELOAD_ENV)
git_hooks_enable: #? Sets up a GIT hook
#+ OPTIONS|str|Set to "--help" for options, including --no-skip-* overrides for saved hook preferences
	@$(SCRIPTS_DIR)/console/title.sh 'yellow' 'ENABLE GIT HOOK'
	@set -euo pipefail; args=(EnableGitHook); options=(); parsed_options_file="$$(mktemp)"; \
	trap 'rm -f "$$parsed_options_file"' EXIT; \
	"$(SCRIPTS_DIR)/make/argument-lexer.sh" "$${ANARCHY_GIT_HOOK_OPTIONS_RAW:-}" > "$$parsed_options_file"; \
	while IFS= read -r -d '' option; do \
		options+=("$$option"); \
	done < "$$parsed_options_file"; \
	rm -f "$$parsed_options_file"; \
	trap - EXIT; \
	set -- "$${options[@]+$${options[@]}}"; \
	while [ "$$#" -gt 0 ]; do \
		case "$$1" in \
			--hook-type) [ "$$#" -ge 2 ] || { echo 'Missing hook type' >&2; exit 1; }; args+=(--HookType "$$2"); shift 2 ;; \
			--skip-lint-fix) args+=(--HookSkipLintFix true); shift ;; \
			--skip-test-static) args+=(--HookSkipTestStatic true); shift ;; \
			--skip-test-runtime) args+=(--HookSkipTestRuntime true); shift ;; \
			--no-skip-lint-fix) args+=(--HookSkipLintFix false); shift ;; \
			--no-skip-test-static) args+=(--HookSkipTestStatic false); shift ;; \
			--no-skip-test-runtime) args+=(--HookSkipTestRuntime false); shift ;; \
			--dry-run) args+=(--HookDryRun true); shift ;; \
			--force) args+=(--HookForce true); shift ;; \
			--help) echo 'Usage: make git_hooks_enable OPTIONS="[--hook-type TYPE] [--skip-lint-fix|--no-skip-lint-fix] [--skip-test-static|--no-skip-test-static] [--skip-test-runtime|--no-skip-test-runtime] [--dry-run] [--force]"'; exit 0 ;; \
			*) echo "Unknown option: $$1" >&2; exit 1 ;; \
		esac; \
	done; \
	ANARCHY_RELOAD_ENV="$${ANARCHY_RELOAD_ENV_RAW:-}" $(SCRIPTS_DIR)/build.anarchy.sh "$${args[@]}"

.PHONY: config_show config_set config_unset config_configure
config_show: #? Shows saved Anarchy preferences separately from effective defaults
	${MAKE} anarchy SKIP_TITLE=true TARGET=ShowAnarchyPreferences

config_set: export ANARCHY_PREFERENCE_KEY = $(call ANARCHY_MAKE_VALUE,KEY)
config_set: export ANARCHY_PREFERENCE_VALUE = $(call ANARCHY_MAKE_VALUE,VALUE)
config_set: export ANARCHY_RELOAD_ENV_RAW = $(call ANARCHY_MAKE_VALUE,ANARCHY_RELOAD_ENV)
config_set: #? Saves one typed JSON preference override
#+ KEY|str|Preference path, e.g. docker.waitForHealthy (required)
#+ VALUE|str|JSON value, e.g. false, ["db"], or "a string" (required)
	@set -e; test -n "$${ANARCHY_PREFERENCE_KEY:-}" || { echo 'KEY is required' >&2; exit 1; }; test -n "$${ANARCHY_PREFERENCE_VALUE:-}" || { echo 'VALUE must be a JSON value' >&2; exit 1; }; args=(SetAnarchyPreference --PreferenceKey "$${ANARCHY_PREFERENCE_KEY}" --PreferenceValue "$${ANARCHY_PREFERENCE_VALUE}"); ANARCHY_RELOAD_ENV="$${ANARCHY_RELOAD_ENV_RAW:-}" $(SCRIPTS_DIR)/build.anarchy.sh "$${args[@]}"

config_unset: export ANARCHY_PREFERENCE_KEY = $(call ANARCHY_MAKE_VALUE,KEY)
config_unset: export ANARCHY_RELOAD_ENV_RAW = $(call ANARCHY_MAKE_VALUE,ANARCHY_RELOAD_ENV)
config_unset: #? Removes one saved Anarchy preference override
#+ KEY|str|Preference path, e.g. docker.waitForHealthy (required)
	@set -e; test -n "$${ANARCHY_PREFERENCE_KEY:-}" || { echo 'KEY is required' >&2; exit 1; }; args=(UnsetAnarchyPreference --PreferenceKey "$${ANARCHY_PREFERENCE_KEY}"); ANARCHY_RELOAD_ENV="$${ANARCHY_RELOAD_ENV_RAW:-}" $(SCRIPTS_DIR)/build.anarchy.sh "$${args[@]}"

config_configure: export ANARCHY_RELOAD_ENV_RAW = $(call ANARCHY_MAKE_VALUE,ANARCHY_RELOAD_ENV)
config_configure: #? Interactively edits optional Anarchy preference overrides
	ANARCHY_RELOAD_ENV="$${ANARCHY_RELOAD_ENV_RAW:-}" $(SCRIPTS_DIR)/build.anarchy.sh ConfigureAnarchyPreferences

.PHONY: git_hooks_disable
git_hooks_disable: export ANARCHY_BUILD_TARGET = DisableGitHook --HookType $(call ANARCHY_MAKE_SHELL_LITERAL,$(if $(strip $(call ANARCHY_MAKE_VALUE,HOOK_TYPE)),$(call ANARCHY_MAKE_VALUE,HOOK_TYPE),pre-commit))
git_hooks_disable: #? Removes a configured Git Hook
#+ HOOK_TYPE|str|Name of the hook (default: pre-commit)
	@$(SCRIPTS_DIR)/console/title.sh 'yellow' 'DISABLE GIT HOOK'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: git_hooks_show
git_hooks_show: export ANARCHY_BUILD_TARGET = ShowGitHooks$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,HOOK_TYPE,--HookType)
git_hooks_show: #? Shows content of a configured Git Hook
#+ HOOK_TYPE|str|Name of the hook (default: all)
	@$(SCRIPTS_DIR)/console/title.sh 'yellow' 'SHOW GIT HOOKS'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: boilerplate
boilerplate: export ANARCHY_BUILD_TARGET = SetupBoilerplate$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,ITEMS,--BoilerplateItems)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,EXCLUDE,--BoilerplateExclude)$(if $(filter true,$(call ANARCHY_MAKE_VALUE,APPEND)), --AppendExisting true,)$(if $(filter true,$(call ANARCHY_MAKE_VALUE,DRY_RUN)), --BoilerplateDryRun true,)
boilerplate: #? Installs selected boilerplate items (Makefile, scripts, settings files...) without overwriting files
#+ ITEMS|str|Comma-separated items, e.g. Makefile,scripts (DEFAULT=all but the agent skills)
#+ EXCLUDE|str|Comma-separated items to leave out
#+ APPEND|bool|Sync the managed block of existing settings files, Makefile, make targets, scripts and nuget.config (DEFAULT=false)
#+ DRY_RUN|bool|Only report what would be created, kept, updated or conflict (DEFAULT=false)
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: boilerplate_diff
boilerplate_diff: export ANARCHY_BUILD_TARGET = DiffBoilerplate$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,ITEMS,--BoilerplateItems)
boilerplate_diff: #? Shows how the solution's boilerplate files differ from the packaged ones, without writing
#+ ITEMS|str|Comma-separated packaged paths or folders, e.g. Makefile,scripts (DEFAULT=all but the agent skills)
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: boilerplate_sync
boilerplate_sync: export ANARCHY_BUILD_TARGET = SyncBoilerplate$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,ITEMS,--BoilerplateItems)$(if $(filter true,$(call ANARCHY_MAKE_VALUE,DRY_RUN)), --BoilerplateDryRun true,)
boilerplate_sync: #? Adopts the newest packaged boilerplate: rewrites the anarchy-toolkit blocks and adds missing files
#+ ITEMS|str|Comma-separated packaged paths or folders, e.g. Makefile,scripts (DEFAULT=all but the agent skills)
#+ DRY_RUN|bool|Only show the planned changes and their diffs (DEFAULT=false)
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: readme_map_sync
readme_map_sync: export ANARCHY_BUILD_TARGET = SyncReadmeMap$(if $(filter true,$(call ANARCHY_MAKE_VALUE,DRY_RUN)), --BoilerplateDryRun true,)
readme_map_sync: #? Regenerates the project map between the anarchy-toolkit markers of the root README.md
#@ anarchy-maintenance
#+ DRY_RUN|bool|Only show whether the map would change, and its diff (DEFAULT=false)
	${MAKE} anarchy SKIP_TITLE=true
# <<< anarchy-toolkit <<<
