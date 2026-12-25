#!/usr/bin/env bash
#
# Builds SPIRV-Cross for iOS and stages it under runtimes/ios-arm64/native next to the C# project, which packs that
# folder as it is: the Vulkan SDK has no build of it for iOS. Needs a Mac with Xcode and CMake.
# The source is $SPIRV_CROSS_DIR, a checkout of https://github.com/KhronosGroup/SPIRV-Cross at the tag of the Vulkan
# SDK the other platforms' libraries come from.
#   Usage:  SPIRV_CROSS_DIR=<checkout> ./native/build-ios.sh
#
set -euo pipefail

NATIVE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
STAGE="$(dirname "$NATIVE")/runtimes/ios-arm64/native"
LIBRARY=libspirv-cross-c-shared.dylib

if [ -z "${SPIRV_CROSS_DIR:-}" ]; then
    echo "Set SPIRV_CROSS_DIR to a checkout of SPIRV-Cross." >&2
    exit 1
fi

BUILD="$(mktemp -d)"
trap 'rm -rf "$BUILD"' EXIT

cmake -S "$SPIRV_CROSS_DIR" -B "$BUILD" -DCMAKE_BUILD_TYPE=Release \
    -DCMAKE_SYSTEM_NAME=iOS -DCMAKE_OSX_ARCHITECTURES=arm64 -DCMAKE_OSX_DEPLOYMENT_TARGET=26.0 \
    -DSPIRV_CROSS_SHARED=ON -DSPIRV_CROSS_STATIC=OFF -DSPIRV_CROSS_CLI=OFF -DSPIRV_CROSS_ENABLE_TESTS=OFF
cmake --build "$BUILD" --parallel

# One real file under the name it is loaded by, not the versioned one with symlinks to it.
mkdir -p "$STAGE"
cp -L "$BUILD/$LIBRARY" "$STAGE/$LIBRARY"
install_name_tool -id "@rpath/$LIBRARY" "$STAGE/$LIBRARY"
strip -x "$STAGE/$LIBRARY"
codesign --force --sign - "$STAGE/$LIBRARY"
