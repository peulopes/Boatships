#!/bin/sh
# Requires jq. Reads the tool call as JSON on stdin.
file=$(jq -r '.tool_input.file_path // empty')
case "$file" in
  *.unity|*.prefab|*.asset|*.meta|*.mat|*.controller)
    echo "Blocked: edit Unity assets through Editor APIs or Unity CLI, not as text. Do not edit .meta files." >&2
    exit 2 ;;
esac
exit 0
