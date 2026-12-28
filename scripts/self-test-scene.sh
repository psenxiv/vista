#!/usr/bin/env bash
# Rewrites the self-test's scene file, and the list of its camera cases' snaps beside it, from the scene and the cases in the tests.
source "$(dirname "$0")/env.sh"
VISTA_WRITE_SELF_TEST_SCENE=1 "$ROOT/scripts/test.sh" --filter "FullyQualifiedName~SelfTestSceneTests.TheSceneFileIsCurrent|FullyQualifiedName~RegressionSceneTests.TheCasesFileIsCurrent"
