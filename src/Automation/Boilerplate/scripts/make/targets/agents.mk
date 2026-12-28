# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## AGENT SKILLS
#############################
#@ anarchy-maintenance

.PHONY: install_skills
install_skills: #? Installs the toolkit's agent skills into .agents/skills (existing files are kept)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Installing Agent Skills'
	${MAKE} anarchy SKIP_TITLE=true TARGET="SetupBoilerplate --BoilerplateItems skills"

.PHONY: skills_validate
skills_validate: export ANARCHY_BUILD_TARGET = ValidateAgentSkills$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,PREFIX,--AgentSkillsPrefix)
skills_validate: #? Checks that the agent skills required by #@ markers exist and list the current make targets
#+ PREFIX|str|Prefix of skills named by a bare #@ (DEFAULT=the solution's name)
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: skills_sync
skills_sync: export ANARCHY_BUILD_TARGET = SyncAgentSkills$(call ANARCHY_TARGET_SCALAR_IF_NONEMPTY,PREFIX,--AgentSkillsPrefix)
skills_sync: #? Creates missing agent skills and refreshes their generated commands from the make targets
#+ PREFIX|str|Prefix of skills named by a bare #@ (DEFAULT=the solution's name)
	@$(SCRIPTS_DIR)/console/title.sh 'cyan' 'Syncing Agent Skills'
	${MAKE} anarchy SKIP_TITLE=true
# <<< anarchy-toolkit <<<
