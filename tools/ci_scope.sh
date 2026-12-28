#!/usr/bin/env bash
# What a change needs from the CI, written as scope=... for $GITHUB_OUTPUT:
#   all       a push (main, ci-test), a change of the library or of anything else, or a change not known
#   designer  a pull request that changes only the designer, its extension for VS Code, its example or ci/
#   docs      a pull request that changes only the documentation (docs/, the .md files at the top)
# A pull request is checked out as its merge commit: its first parent is the base, so HEAD^1..HEAD is the change. A file
# moved counts in the folder it left too (--no-renames: a deletion there and an addition here).
set -u
if [ "${GITHUB_EVENT_NAME:-}" != "pull_request" ]; then echo "scope=all"; exit 0; fi
files=$(git diff --name-only --no-renames HEAD^1 HEAD 2>/dev/null) || { echo "changed files not known: everything runs" >&2; echo "scope=all"; exit 0; }
if [ -z "$files" ]; then echo "scope=all"; exit 0; fi
echo "changed files:" >&2; echo "$files" | sed 's/^/  /' >&2
designer=0; other=0
while IFS= read -r f; do
  case "$f" in
    docs/*|*.md) ;;   # the documentation alone: checked in every scope
    src/AtlasPlot.Designer/*|src/AtlasPlot.VSCode/*|src/examples/AtlasPlot.Examples.Designer/*|ci/*) designer=1 ;;
    *) other=1 ;;
  esac
done <<< "$files"
if [ $other = 1 ]; then echo "scope=all"; elif [ $designer = 1 ]; then echo "scope=designer"; else echo "scope=docs"; fi
