#!/usr/bin/env bash
# Writes the storybook's list of the icons the plugin's sources use, since the whole icon font doesn't bake cleanly.
source "$(dirname "$0")/env.sh"
native="$ROOT/tools/storybook/native"
mkdir -p "$native"
{
  echo "using Dalamud.Interface;"
  echo "namespace Storybook.App;"
  echo "/// <summary>The icons the plugin's sources name; written by scripts/storybook-icons.sh.</summary>"
  echo "internal static class UsedIcons { public static readonly FontAwesomeIcon[] All = ["
  grep -rhoE 'FontAwesomeIcon\.[A-Z][A-Za-z0-9]*' "$ROOT/src/Vista.Plugin" --include='*.cs' | sort -u | sed 's/$/,/'
  echo "]; }"
} > "$native/UsedIcons.cs"
