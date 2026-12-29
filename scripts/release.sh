#!/usr/bin/env bash
# Tags the current version for a channel, pushes the tag, and follows the Release workflow it starts to its result.
# scripts/release.sh prod   -> prod-vX.Y.Z.N, a release for everyone
# scripts/release.sh test   -> test-vX.Y.Z.N, a build for opted-in testers
# A release with a test build tags that build's commit, so both tags name the same source.
source "$(dirname "$0")/env.sh"
cd "$ROOT"

channel="${1:?usage: release.sh prod|test}"
if [ "$channel" != prod ] && [ "$channel" != test ]; then
  fail "Channel must be prod or test, got $channel"
fi

# The pre-push hook checks every commit that reaches origin and asks before a release tag goes; without it nothing would.
if [ ! -x "$(git rev-parse --git-path hooks/pre-push)" ]; then
  fail "The pre-push hook isn't installed."
fi

# The tree must be clean, on main, and in step with origin.
if [ -n "$(git status --porcelain --untracked-files=no)" ]; then
  fail "Commit or discard changes first."
fi
if [ "$(git rev-parse --abbrev-ref HEAD)" != main ]; then
  fail "Release from main."
fi
git fetch -q origin main --tags
if [ "$(git rev-parse HEAD)" != "$(git rev-parse origin/main)" ]; then
  fail "main isn't in step with origin/main; push or pull first."
fi

# The version must be set, have a changelog section, and not be tagged already.
v="$(version)"
if ! is_version "$v"; then
  fail "Version must be X.Y.Z.N, got $v; run make bump."
fi
tag="$channel-v$v"
if git rev-parse -q --verify "refs/tags/$tag" > /dev/null; then
  fail "Tag $tag already exists."
fi

# The workflow's repo.json commit moves main past a test build, so a release promotes the test build's own commit.
target="$(git rev-parse HEAD)"
if [ "$channel" = prod ] && git rev-parse -q --verify "refs/tags/test-v$v" > /dev/null; then
  target="$(git rev-parse "test-v$v^{commit}")"
fi
if ! git show "$target:CHANGELOG.md" | grep -qx "## $v"; then
  fail "CHANGELOG.md has no '## $v' section; make bump names the pending one."
fi

# The hook asks before the tag goes; a tag that wasn't pushed is taken back so the next run can make it again.
echo "Tagging $(git log -1 --format='%h %s' "$target") as $tag."
git tag "$tag" "$target"
if ! git push origin "$tag"; then
  git tag -d "$tag" > /dev/null
  fail "Stopped; $tag wasn't pushed."
fi

# Follows the run as the repository's owner, whichever account gh has active.
repo="$(git remote get-url origin | sed -E 's#^.*[:/]([^/]+/[^/]+)$#\1#; s#\.git$##')"
actions="https://github.com/$repo/actions"
if ! GH_TOKEN="$(gh auth token --user "${repo%%/*}" 2> /dev/null)"; then
  echo "Pushed $tag. gh isn't signed in as ${repo%%/*}, so watch it at $actions"
  exit 0
fi
export GH_TOKEN

run=""
for _ in {1..30}; do
  run="$(gh run list -R "$repo" --workflow release.yml --branch "$tag" --limit 1 --json databaseId --jq '.[0].databaseId // empty' || true)"
  if [ -n "$run" ]; then
    break
  fi
  sleep 2
done
if [ -z "$run" ]; then
  fail "Pushed $tag, but its run didn't appear within a minute; watch it at $actions"
fi

if ! gh run watch "$run" -R "$repo" --compact --exit-status; then
  gh run view "$run" -R "$repo" --log-failed || true
  fail "$tag failed: $actions/runs/$run"
fi

# The run ends by committing repo.json to main.
git pull -q --ff-only origin main
echo "Published $tag."
