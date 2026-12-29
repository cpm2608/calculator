#!/bin/bash
set -euo pipefail

buildManager() {
	local compiler="$1"
	local arch="$2"

	if ! command -v "$compiler" >/dev/null 2>&1; then
		echo "Skipping CalcManager for $arch ($compiler not found)"
		return 0
	fi

	CALCMANAGER_PATH="bin/runtimes/linux-$arch/native"
	mkdir -p "$CALCMANAGER_PATH"

	echo "Building CalcManager for $arch - $CALCMANAGER_PATH"

	"$compiler" \
		-std=c++1z \
		-D__LINUX__=1 \
		-include cstdint \
		-fPIC \
		-shared \
		-static-libstdc++ \
		-Bstatic \
		-lgcc \
		-lstdc++ \
		-o "$CALCMANAGER_PATH/libCalcManager.so" \
		CEngine/*.cpp Ratpack/*.cpp *.cpp -I.
}

if [ "$#" -ge 1 ]; then
	case "$1" in
		x64|amd64|x86_64) buildManager "g++" "x64" ;;
		arm64|aarch64) buildManager "aarch64-linux-gnu-g++" "arm64" ;;
		arm|armhf) buildManager "arm-linux-gnueabihf-g++" "arm" ;;
		*) echo "Unknown target arch: $1" >&2; exit 1 ;;
	esac
else
	buildManager "g++" "x64"
	buildManager "arm-linux-gnueabihf-g++" "arm"
	buildManager "aarch64-linux-gnu-g++" "arm64"
fi
