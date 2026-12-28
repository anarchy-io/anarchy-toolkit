#!/usr/bin/env bash
# >>> anarchy-toolkit: managed by 'make boilerplate'; add your own content outside the block >>>
set -euo pipefail

if [ "$#" -ne 1 ]; then
    echo "Usage: argument-lexer.sh <raw-arguments>" >&2
    exit 64
fi

raw="$1"
length=${#raw}
index=0
state="plain"
current=""
has_current=false

emit_current() {
    printf '%s\0' "$current"
    current=""
    has_current=false
}

append_current() {
    current+="$1"
    has_current=true
}

while [ "$index" -lt "$length" ]; do
    character="${raw:index:1}"

    case "$state" in
        plain)
            case "$character" in
                ' ' | $'\t' | $'\n' | $'\r')
                    if [ "$has_current" = true ]; then
                        emit_current
                    fi
                    ;;
                "'")
                    state="single"
                    has_current=true
                    ;;
                '"')
                    state="double"
                    has_current=true
                    ;;
                \\)
                    index=$((index + 1))
                    if [ "$index" -ge "$length" ]; then
                        echo "Invalid argument list: trailing escape ('\\')." >&2
                        exit 65
                    fi

                    next="${raw:index:1}"
                    if [ "$next" != $'\n' ]; then
                        append_current "$next"
                    fi
                    ;;
                *)
                    append_current "$character"
                    ;;
            esac
            ;;
        single)
            if [ "$character" = "'" ]; then
                state="plain"
            else
                append_current "$character"
            fi
            ;;
        double)
            case "$character" in
                '"')
                    state="plain"
                    ;;
                \\)
                    index=$((index + 1))
                    if [ "$index" -ge "$length" ]; then
                        echo "Invalid argument list: trailing escape ('\\') in double quotes." >&2
                        exit 65
                    fi

                    next="${raw:index:1}"
                    case "$next" in
                        '$'|'"'|\\)
                            append_current "$next"
                            ;;
                        $'\n')
                            # Keep shell-style line continuation semantics: backslash + newline disappears.
                            ;;
                        *)
                            append_current "\\"
                            append_current "$next"
                            ;;
                    esac
                    ;;
                *)
                    append_current "$character"
                    ;;
            esac
            ;;
    esac

    index=$((index + 1))
done

case "$state" in
    single)
        echo "Invalid argument list: unmatched single quote." >&2
        exit 65
        ;;
    double)
        echo "Invalid argument list: unmatched double quote." >&2
        exit 65
        ;;
esac

if [ "$has_current" = true ]; then
    emit_current
fi
# <<< anarchy-toolkit <<<
