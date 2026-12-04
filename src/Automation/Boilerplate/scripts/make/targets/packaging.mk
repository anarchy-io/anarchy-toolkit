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

ifneq ($(origin RELEASE_PLAN),undefined)
export RELEASE_PLAN
ifneq ($(origin RELEASE_BASE),undefined)
export RELEASE_BASE
endif
ifneq ($(origin RELEASE_PROJECT),undefined)
export RELEASE_PROJECT
endif
ifneq ($(origin RELEASE_BUMP),undefined)
export RELEASE_BUMP
endif
endif
ifneq ($(origin RELEASE_EXEMPT),undefined)
export RELEASE_EXEMPT
endif

.PHONY: release_bump
release_bump: #? Bumps a package or a baseline-relative mixed-severity plan and their dependents
#+ RELEASE_PROJECT|str|Project name to release (required without RELEASE_PLAN)
#+ RELEASE_BUMP|str|Version increment: patch, minor or major (required without RELEASE_PLAN)
#+ RELEASE_PLAN|str|Comma-separated project=severity pairs (alternative to RELEASE_PROJECT and RELEASE_BUMP)
#+ RELEASE_BASE|str|Baseline Git ref for RELEASE_PLAN (default: saved release.base)
#+ RELEASE_EXEMPT|str|Reviewed initial-version projects to leave unchanged, comma-separated (plan only)
ifneq ($(origin RELEASE_PLAN),undefined)
# Values travel through the environment and are expanded only by the final shell, as single arguments.
	@$(SCRIPTS_DIR)/console/title.sh 'magenta' 'Planning NuGet Package Versions'
	${MAKE} anarchy SKIP_TITLE=true TARGET='GeneratePlannedRelease --ReleasePlan "$$$$RELEASE_PLAN"$(if $(filter undefined,$(origin RELEASE_BASE)),, --ReleaseBase "$$$$RELEASE_BASE")$(if $(filter undefined,$(origin RELEASE_EXEMPT)),, --ReleaseExempt "$$$$RELEASE_EXEMPT")$(if $(filter undefined,$(origin RELEASE_PROJECT)),, --ReleaseProject "$$$$RELEASE_PROJECT")$(if $(filter undefined,$(origin RELEASE_BUMP)),, --ReleaseBump "$$$$RELEASE_BUMP")'
else
ifneq ($(origin RELEASE_EXEMPT),undefined)
	@echo 'RELEASE_EXEMPT requires RELEASE_PLAN'; exit 1
endif
	@test -n "$(RELEASE_PROJECT)" || { echo 'RELEASE_PROJECT is required'; exit 1; }
	@test -n "$(RELEASE_BUMP)" || { echo 'RELEASE_BUMP is required'; exit 1; }
	@$(SCRIPTS_DIR)/console/title.sh 'magenta' 'Bumping NuGet Package Versions'
	${MAKE} anarchy SKIP_TITLE=true TARGET="GenerateLocalRelease --ReleaseProject $(RELEASE_PROJECT) --ReleaseBump $(RELEASE_BUMP)"
endif

.PHONY: release_bump_changed
release_bump_changed: #? Bumps packages affected by changes between Git commits
#+ RELEASE_BASE|str|Base Git commit or ref (default: saved release.base)
#+ RELEASE_HEAD|str|Head Git commit (defaults to HEAD; must be checked out)
#+ RELEASE_BUMP|str|Version increment: patch (default), minor or major
	${MAKE} anarchy SKIP_TITLE=true TARGET="GenerateReleaseFromChanges$(if $(filter undefined,$(origin RELEASE_BASE)),, --ReleaseBase '$(RELEASE_BASE)')$(if $(RELEASE_HEAD), --ReleaseHead $(RELEASE_HEAD),)$(if $(RELEASE_BUMP), --ReleaseBump $(RELEASE_BUMP),)"

.PHONY: release_notes
release_notes: #? Adds missing release notes to each package's RELEASE-NOTES.md from its commits
#+ RELEASE_BASE|str|Base Git commit or ref (default: saved release.base)
#+ RELEASE_HEAD|str|Head Git commit (defaults to HEAD; must be checked out)
	${MAKE} anarchy SKIP_TITLE=true TARGET="GenerateReleaseNotes$(if $(filter undefined,$(origin RELEASE_BASE)),, --ReleaseBase '$(RELEASE_BASE)')$(if $(RELEASE_HEAD), --ReleaseHead $(RELEASE_HEAD),)"

.PHONY: publish
publish: #? Packs and pushes all packages to the NuGet feed
#+ API_KEY|str|API key for the feed
#+ SOURCE|str|NuGet feed URL (required)
	@$(SCRIPTS_DIR)/console/title.sh 'magenta' 'Publishing NuGet Packages'
	${MAKE} anarchy SKIP_TITLE=true TARGET="Publish$(if $(API_KEY), --NuGetApiKey $(API_KEY),)$(if $(SOURCE), --NuGetSource $(SOURCE),)"

.PHONY: validate_release
validate_release: #? Checks that changed packages and their dependents have the version bumps they need
#+ RELEASE_BASE|str|Base Git commit or ref (default: saved release.base)
#+ RELEASE_HEAD|str|Head Git commit (defaults to HEAD)
#+ RELEASE_EXEMPT|str|Reviewed initial-version projects that need no dependent bump, comma-separated
	${MAKE} anarchy SKIP_TITLE=true TARGET="ValidateLocalRelease$(if $(filter undefined,$(origin RELEASE_BASE)),, --ReleaseBase '$(RELEASE_BASE)')$(if $(RELEASE_HEAD), --ReleaseHead $(RELEASE_HEAD),)"'$(if $(filter undefined,$(origin RELEASE_EXEMPT)),, --ReleaseExempt "$$$$RELEASE_EXEMPT")'
# <<< anarchy-toolkit <<<
