#!/bin/bash
set -euo pipefail

project_dir="$(cd "$(dirname "$0")/IdleARPG" && pwd -P)"
scene="Assets/_Game/Scenes/Diorama.unity"

if ! /usr/sbin/lsof -t "$project_dir/Temp/UnityLockfile" >/dev/null 2>&1; then
    unity open "$project_dir"
fi
unity status --project-path "$project_dir" --until-ready >/dev/null

editor=(unity command --project-path "$project_dir")
"${editor[@]}" editor focus
scenes="$("${editor[@]}" --result-only scene list_open)"
scene_action="$(jq -sr --arg scene "$scene" '
    if any(.. | objects; .isActive == true and .path == $scene) then "play"
    elif any(.. | objects; .isDirty == true) then "dirty"
    else "open" end
' <<< "$scenes")"
case "$scene_action" in
    dirty)
        echo "当前场景有未保存的修改。请先在 Unity 中保存，再运行 ./run.sh。" >&2
        exit 1 ;;
    open) "${editor[@]}" scene open "$scene" ;;
esac

exec "${editor[@]}" editor.playmode start
