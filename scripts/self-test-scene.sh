#!/usr/bin/env bash
# Rewrites the self-test's scene file from the scene the tests build.
source "$(dirname "$0")/env.sh"
VISTA_WRITE_SELF_TEST_SCENE=1 "$ROOT/scripts/test.sh" --filter "FullyQualifiedName~SelfTestSceneTests.TheSceneFileIsCurrent"
