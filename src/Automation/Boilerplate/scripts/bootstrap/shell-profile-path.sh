#!/usr/bin/env bash
# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
set -euo pipefail

SCRIPT_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
source "${SCRIPT_DIR}/../shared/colors.env"

current_shell=$(basename "${SHELL:-}")
target_file=""

case "$current_shell" in
    zsh)
        target_file="$HOME/.zshenv"
        ;;
    bash)
        if [[ -f "$HOME/.bashenv" ]]; then
            target_file="$HOME/.bashenv"
        else
            target_file="$HOME/.bash_profile"
        fi
        ;;
    sh)
        target_file="$HOME/.profile"
        ;;
    *)
        echo -e "${CL_RED_BOLD}Unsupported shell '${current_shell}'. Please set your env file manually.${CL_RESET}" >&2
        exit 1
        ;;
esac

# --read-only resolves the path without creating a missing file.
if [[ "${1:-}" != "--read-only" && ! -f "$target_file" ]]; then
    touch "$target_file"
    echo -e "${CL_YELLOW}Created new shell environment file: ${CL_RESET}${target_file}" >&2
fi

# Stdout must contain only the resolved path so callers can safely use command substitution.
printf '%s\n' "$target_file"
# <<< anarchy-toolkit <<<
