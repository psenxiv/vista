#!/usr/bin/env bash
# Builds the plugin, in Debug and Release, and the tests with every analyzer warning as an error; the rules live in .editorconfig.
# Then compiles the storybook, which needs no native ImGui for that.
source "$(dirname "$0")/env.sh"
require_dalamud
"$ROOT/scripts/build.sh" -warnaserror
dotnet build "$PROJECT" -c Release -warnaserror
dotnet build "$ROOT/tests/Vista.Tests/Vista.Tests.csproj" -warnaserror
"$ROOT/scripts/storybook-icons.sh"
dotnet build "$ROOT/tools/storybook/Storybook.csproj"
