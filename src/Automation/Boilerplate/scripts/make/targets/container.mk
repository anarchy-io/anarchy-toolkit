# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
#############################
## CONTAINER IMAGES
#############################
#@ anarchy-release

.PHONY: container_publish_app_artifact
container_publish_app_artifact: export ANARCHY_APP_NAME = $(call ANARCHY_MAKE_VALUE,APP_NAME)
container_publish_app_artifact: export ANARCHY_BUILD_TARGET = ContainerPublishAppArtifact --AppName $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,APP_NAME))
container_publish_app_artifact: #? Publishes a runnable application to be included in a container image (needs IContainerBuild)
#+ APP_NAME|str|Runnable project to publish (required)
	@test -n "$${ANARCHY_APP_NAME:-}" || { echo 'APP_NAME is required'; exit 1; }
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: container_image_build
container_image_build: export ANARCHY_APP_NAME = $(call ANARCHY_MAKE_VALUE,APP_NAME)
container_image_build: export ANARCHY_BUILD_TARGET = ContainerImageBuild --AppName $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,APP_NAME))
container_image_build: #? Builds the container image of a published application (needs IContainerBuild)
#+ APP_NAME|str|Runnable project of the image (required)
	@test -n "$${ANARCHY_APP_NAME:-}" || { echo 'APP_NAME is required'; exit 1; }
	${MAKE} anarchy SKIP_TITLE=true

.PHONY: container_image_push
container_image_push: export ANARCHY_APP_NAME = $(call ANARCHY_MAKE_VALUE,APP_NAME)
container_image_push: export ANARCHY_BUILD_TARGET = ContainerImagePush --AppName $(call ANARCHY_MAKE_SHELL_LITERAL,$(call ANARCHY_MAKE_VALUE,APP_NAME))
container_image_push: #? Pushes an application's container image to the configured registry (needs IContainerBuild)
#+ APP_NAME|str|Runnable project of the image (required)
	@test -n "$${ANARCHY_APP_NAME:-}" || { echo 'APP_NAME is required'; exit 1; }
	${MAKE} anarchy SKIP_TITLE=true
# <<< anarchy-toolkit <<<
