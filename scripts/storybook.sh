#!/usr/bin/env bash
# Runs the plugin's windows outside the game, on a Mac, with fakes for the game. Edits to their sources show as they're saved.
#   storybook.sh [part of a story's name]
#   storybook.sh --shots <folder> [part of a story's name]    writes pictures instead
# Needs Homebrew's sdl3, Dalamud's files, and clones of gc-cimgui and its ImGui fork beside each other in CLONES.
source "$(dirname "$0")/env.sh"
require_dalamud
BOOK="$ROOT/tools/storybook"
CLONES="${CLONES:-$HOME/code/ffxiv-plugins}"
# The commits Dalamud 15 builds its own copy from.
CIMGUI=ecd32e56
IMGUI=33d28f5
export DALAMUD_ASSETS="${DALAMUD_ASSETS:-$(ls -d "$DALAMUD_HOME"/../../../dalamudAssets/*/UIRes | sort -V | tail -1)}"

# The game's own files, for the emotes' names and lengths.
export FFXIV_SQPACK="${FFXIV_SQPACK:-$HOME/Library/Application Support/FINAL FANTASY XIV ONLINE/Bottles/published_Final_Fantasy/drive_c/Program Files (x86)/SquareEnix/FINAL FANTASY XIV - A Realm Reborn/game/sqpack}"

# Builds Dalamud's ImGui for this machine, once.
build_imgui() {
  [ -f "$BOOK/native/cimgui.so" ] && return
  for clone in cimgui imgui; do
    [ -d "$CLONES/$clone" ] || fail "There's no clone of $clone in $CLONES."
  done
  local work
  work="$(mktemp -d)"
  git -C "$CLONES/cimgui" archive "$CIMGUI" | tar -x -C "$work"
  git -C "$CLONES/imgui" archive "$IMGUI" | tar -x -C "$work/imgui"
  (cd "$work" && clang++ -dynamiclib -std=c++17 -O1 -I. -Iimgui -DNDEBUG -DIMGUI_DISABLE_OBSOLETE_FUNCTIONS=1 \
    -o "$BOOK/native/cimgui.so" cimgui.cpp imgui/imgui.cpp imgui/imgui_draw.cpp imgui/imgui_tables.cpp \
    imgui/imgui_widgets.cpp imgui/imgui_demo.cpp)
  rm -rf "$work"
}

mkdir -p "$BOOK/native"
build_imgui
"$ROOT/scripts/storybook-icons.sh"
if [ "${1:-}" = "--shots" ]; then
  dotnet run --project "$BOOK/Storybook.csproj" -- "$@"
else
  dotnet watch --project "$BOOK/Storybook.csproj" run -- "$@"
fi
