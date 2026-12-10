#!/usr/bin/env bash
# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>

########################################################################
#       __      __  ___     __  ___         __     _                   #
#      / /     /  |/  /    /  |/  /__  ____/ /__  (_)________  _____   #
#     / /     / /|_/ /    / /|_/ / _ \/ __  / _ \/ / ___/ __ \/ ___/   #
#    / /____ / /  / /    / /  / /  __/ /_/ /  __/ / /  / /_/ (__  )    #
#   /_____(_)_/  /_(_)  /_/  /_/\___/\__,_/\___/_/_/   \____/____/     #
#                                                                      #
#   Leandro M. Medeiros                                                #
#   leandro.m.medeiros@me.com                                          #
########################################################################

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source "${SCRIPT_DIR}/../shared/colors.env"

term_width=$({ stty size < /dev/tty; } 2>/dev/null)
term_width=${term_width##* }
term_width=${term_width:-40}

if [[ $term_width -gt 115 ]]; then
    "${SCRIPT_DIR}/banner-wide.sh"
elif [[ $term_width -gt 65 ]]; then
    "${SCRIPT_DIR}/banner-compact.sh"
else
    "${SCRIPT_DIR}/title.sh" 'red' 'Anarchy I/O Toolkit'
fi

exit 0;
# <<< anarchy-toolkit <<<
