# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## PACKAGING & PUBLISHING
#############################
#@ anarchy-release

.PHONY: pack
pack: #? Packs every package into a .nupkg under artifacts/packages
	@$(SCRIPTS_DIR)/console/title.sh 'magenta' 'Packing NuGet Packages'
	${MAKE} anarchy SKIP_TITLE=true TARGET=Pack

.PHONY: list_packages
list_packages: #? Lists every package (id + version) produced by the solution
	${MAKE} anarchy SKIP_TITLE=true TARGET=ListPackages

.PHONY: release_bump
# The target is exported as one literal string and parsed by the anarchy wrapper's argument lexer.
release_bump: export ANARCHY_RELEASE_PROJECT_RAW = $(call ANARCHY_MAKE_VALUE,RELEASE_PROJECT)
release_bump: export ANARCHY_RELEASE_BUMP_RAW = $(call ANARCHY_MAKE_VALUE,RELEASE_BUMP)
ifneq ($(origin RELEASE_PLAN),undefined)
release_bump: export ANARCHY_BUILD_TARGET = GeneratePlannedRelease$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,RELEASE_PLAN,--ReleasePlan)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,RELEASE_BASE,--ReleaseBase)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,RELEASE_EXEMPT,--ReleaseExempt)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,RELEASE_PROJECT,--ReleaseProject)$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,RELEASE_BUMP,--ReleaseBump)
else
release_bump: export ANARCHY_BUILD_TARGET = GenerateLocalRelease --ReleaseProject $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,RELEASE_PROJECT)) --ReleaseBump $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,RELEASE_BUMP))
endif
release_bump: #? Bumps a package or a baseline-relative mixed-severity plan and their dependents
#+ RELEASE_PROJECT|str|Project name to release (required without RELEASE_PLAN)
#+ RELEASE_BUMP|str|Version increment: patch, minor or major (required without RELEASE_PLAN)
#+ RELEASE_PLAN|str|Comma-separated project=severity pairs (alternative to RELEASE_PROJECT and RELEASE_BUMP)
#+ RELEASE_BASE|str|Baseline Git ref for RELEASE_PLAN (default: saved release.base)
#+ RELEASE_EXEMPT|str|Reviewed initial-version projects to leave unchanged, comma-separated (plan only; empty means none)
ifneq ($(origin RELEASE_PLAN),undefined)
	@$(SCRIPTS_DIR)/console/title.sh 'magenta' 'Planning NuGet Package Versions'
else
ifneq ($(strip $(call ANARCHY_MAKE_VALUE,RELEASE_EXEMPT)),)
	@echo 'RELEASE_EXEMPT requires RELEASE_PLAN'; exit 1
endif
	@test -n "$${ANARCHY_RELEASE_PROJECT_RAW:-}" || { echo 'RELEASE_PROJECT is required'; exit 1; }
	@test -n "$${ANARCHY_RELEASE_BUMP_RAW:-}" || { echo 'RELEASE_BUMP is required'; exit 1; }
	@$(SCRIPTS_DIR)/console/title.sh 'magenta' 'Bumping NuGet Package Versions'
endif
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: release_bump_changed
release_bump_changed: export ANARCHY_BUILD_TARGET = GenerateReleaseFromChanges$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,RELEASE_BASE,--ReleaseBase)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,RELEASE_HEAD,--ReleaseHead)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,RELEASE_BUMP,--ReleaseBump)
release_bump_changed: #? Bumps packages affected by changes between Git commits
#+ RELEASE_BASE|str|Base Git commit or ref (default: saved release.base)
#+ RELEASE_HEAD|str|Head Git commit (defaults to HEAD; must be checked out)
#+ RELEASE_BUMP|str|Version increment: patch (default), minor or major
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: release_notes
release_notes: export ANARCHY_BUILD_TARGET = GenerateReleaseNotes$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,RELEASE_BASE,--ReleaseBase)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,RELEASE_HEAD,--ReleaseHead)
release_notes: #? Adds missing release notes to each package's RELEASE-NOTES.md from its commits
#+ RELEASE_BASE|str|Base Git commit or ref (default: saved release.base)
#+ RELEASE_HEAD|str|Head Git commit (defaults to HEAD; must be checked out)
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: publish
publish: export ANARCHY_BUILD_TARGET = Publish$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,API_KEY,--NuGetApiKey)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,SOURCE,--NuGetSource)
publish: #? Packs and pushes all packages to the NuGet feed
#+ API_KEY|str|API key for the feed
#+ SOURCE|str|NuGet feed URL (required)
	@$(SCRIPTS_DIR)/console/title.sh 'magenta' 'Publishing NuGet Packages'
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: validate_release
validate_release: export ANARCHY_BUILD_TARGET = ValidateLocalRelease$(call ANARCHY_TARGET_SCALAR_IF_DEFINED,RELEASE_BASE,--ReleaseBase)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,RELEASE_HEAD,--ReleaseHead)$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,RELEASE_EXEMPT,--ReleaseExempt)
validate_release: #? Checks that changed packages and their dependents have the version bumps they need
#+ RELEASE_BASE|str|Base Git commit or ref (default: saved release.base)
#+ RELEASE_HEAD|str|Head Git commit (defaults to HEAD)
#+ RELEASE_EXEMPT|str|Reviewed initial-version projects that need no dependent bump, comma-separated (empty means none)
	${MAKE} anarchy SKIP_TITLE=true
# <<< anarchy-toolkit <<<
