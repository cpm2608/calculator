#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DEFAULT_VERSION="1.2.10"
if [ -f "$ROOT_DIR/VERSION" ]; then
	DEFAULT_VERSION="$(tr -d '[:space:]' < "$ROOT_DIR/VERSION")"
fi
VERSION="${VERSION:-$DEFAULT_VERSION}"
RELEASE="${RELEASE:-1}"
PKG_NAME="uno-calculator"
SKIP_BUILD="${SKIP_BUILD:-0}"

case "${1:-}" in
	--skip-build)
		SKIP_BUILD=1
		shift
		;;
esac

UNAME_ARCH="${ARCH:-$(uname -m)}"
case "$UNAME_ARCH" in
	x86_64|amd64|x64)
		RID="linux-x64"
		CALC_ARCH="x64"
		DEB_ARCH="amd64"
		RPM_ARCH="x86_64"
		;;
	aarch64|arm64)
		RID="linux-arm64"
		CALC_ARCH="arm64"
		DEB_ARCH="arm64"
		RPM_ARCH="aarch64"
		;;
	*)
		echo "Arquitectura no soportada: $UNAME_ARCH" >&2
		exit 1
		;;
esac

PUBLISH_DIR="$ROOT_DIR/src/Calculator.Skia.Gtk/bin/Release/net9.0/$RID/publish"
DIST_DIR="$ROOT_DIR/dist"
WORK_DIR="$(mktemp -d)"
trap 'rm -rf "$WORK_DIR"' EXIT

if [ "$SKIP_BUILD" != "1" ]; then
	echo "==> Compilando libCalcManager.so ($CALC_ARCH)..."
	(cd "$ROOT_DIR/src/CalcManager" && bash ./build_linux.sh "$CALC_ARCH")

	echo "==> Publicando Calculator.Skia.Gtk ($RID, self-contained)..."
	dotnet publish "$ROOT_DIR/src/Calculator.Skia.Gtk/Calculator.Skia.Gtk.csproj" \
		-c Release \
		-r "$RID" \
		--self-contained true
fi

if [ ! -f "$PUBLISH_DIR/Calculator.Skia.Gtk" ]; then
	echo "ERROR: No se encontró el binario publicado en $PUBLISH_DIR/Calculator.Skia.Gtk" >&2
	exit 1
fi

if [ ! -f "$PUBLISH_DIR/libCalcManager.so" ]; then
	NATIVE_SO="$ROOT_DIR/src/CalcManager/bin/runtimes/$RID/native/libCalcManager.so"
	if [ -f "$NATIVE_SO" ]; then
		cp "$NATIVE_SO" "$PUBLISH_DIR/libCalcManager.so"
	else
		echo "ERROR: No se encontró libCalcManager.so en $PUBLISH_DIR ni en $NATIVE_SO" >&2
		exit 1
	fi
fi

mkdir -p "$DIST_DIR"

# Stage common payload
STAGE="$WORK_DIR/stage"
mkdir -p \
	"$STAGE/opt/$PKG_NAME" \
	"$STAGE/usr/bin" \
	"$STAGE/usr/share/applications" \
	"$STAGE/usr/share/icons/hicolor/16x16/apps" \
	"$STAGE/usr/share/icons/hicolor/24x24/apps" \
	"$STAGE/usr/share/icons/hicolor/32x32/apps" \
	"$STAGE/usr/share/icons/hicolor/48x48/apps" \
	"$STAGE/usr/share/icons/hicolor/256x256/apps"

cp -a "$PUBLISH_DIR/." "$STAGE/opt/$PKG_NAME/"
chmod 0755 "$STAGE/opt/$PKG_NAME/Calculator.Skia.Gtk" "$STAGE/opt/$PKG_NAME/libCalcManager.so"
echo "${VERSION}-${RELEASE}" > "$STAGE/opt/$PKG_NAME/VERSION"

cat > "$STAGE/usr/bin/$PKG_NAME" <<'EOF'
#!/usr/bin/env bash
exec /opt/uno-calculator/Calculator.Skia.Gtk "$@"
EOF
chmod 0755 "$STAGE/usr/bin/$PKG_NAME"

install -m 0644 "$ROOT_DIR/packaging/$PKG_NAME.desktop" "$STAGE/usr/share/applications/$PKG_NAME.desktop"

ASSETS="$ROOT_DIR/src/Calculator.UWP/Assets"
install -m 0644 "$ASSETS/Square44x44Logo.targetsize-16.png"  "$STAGE/usr/share/icons/hicolor/16x16/apps/$PKG_NAME.png"
install -m 0644 "$ASSETS/Square44x44Logo.targetsize-24.png"  "$STAGE/usr/share/icons/hicolor/24x24/apps/$PKG_NAME.png"
install -m 0644 "$ASSETS/Square44x44Logo.targetsize-32.png"  "$STAGE/usr/share/icons/hicolor/32x32/apps/$PKG_NAME.png"
install -m 0644 "$ASSETS/Square44x44Logo.targetsize-48.png"  "$STAGE/usr/share/icons/hicolor/48x48/apps/$PKG_NAME.png"
install -m 0644 "$ASSETS/Square44x44Logo.targetsize-256.png" "$STAGE/usr/share/icons/hicolor/256x256/apps/$PKG_NAME.png"

# --- DEB ---
if command -v dpkg-deb >/dev/null 2>&1; then
	echo "==> Generando paquete DEB..."
	DEB_ROOT="$WORK_DIR/deb"
	mkdir -p "$DEB_ROOT/DEBIAN" "$DEB_ROOT/usr/share/doc/$PKG_NAME"
	cp -a "$STAGE/." "$DEB_ROOT/"
	install -m 0644 "$ROOT_DIR/LICENSE" "$DEB_ROOT/usr/share/doc/$PKG_NAME/copyright"

	INSTALLED_SIZE=$(du --apparent-size -sk "$DEB_ROOT/opt" "$DEB_ROOT/usr" | awk '{s+=$1} END {print s}')
	cat > "$DEB_ROOT/DEBIAN/control" <<EOF
Package: $PKG_NAME
Version: ${VERSION}-${RELEASE}
Section: utils
Priority: optional
Architecture: $DEB_ARCH
Installed-Size: $INSTALLED_SIZE
Maintainer: cpm2608 <cpm2608@users.noreply.github.com>
Homepage: https://github.com/cpm2608/calculator
Depends: libgtk-3-0, libglib2.0-0, libfontconfig1, libfreetype6, libicu78 | libicu77 | libicu76 | libicu75 | libicu74 | libicu72 | libicu70 | libicu67, libssl3, zlib1g, libc6, libgcc-s1, libstdc++6
Recommends: pkexec | policykit-1
Description: Uno Calculator for Linux with period (.) and comma (,) fix
 Linux fork of unoplatform/calculator packaged exclusively as DEB and RPM.
 Fixes decimal separator input for both period (.) and comma (,) keys across
 main keyboard and numpad layouts (unoplatform/calculator#645).
EOF

	cat > "$DEB_ROOT/DEBIAN/postinst" <<'EOF'
#!/bin/sh
set -e
if command -v update-desktop-database >/dev/null 2>&1; then
	update-desktop-database -q /usr/share/applications || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
	gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi
EOF
	chmod 0755 "$DEB_ROOT/DEBIAN/postinst"

	cat > "$DEB_ROOT/DEBIAN/postrm" <<'EOF'
#!/bin/sh
set -e
if command -v update-desktop-database >/dev/null 2>&1; then
	update-desktop-database -q /usr/share/applications || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
	gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi
EOF
	chmod 0755 "$DEB_ROOT/DEBIAN/postrm"

	DEB_OUT="$DIST_DIR/${PKG_NAME}_${VERSION}-${RELEASE}_${DEB_ARCH}.deb"
	dpkg-deb --build --root-owner-group "$DEB_ROOT" "$DEB_OUT"
	echo "DEB creado: $DEB_OUT"
else
	echo "AVISO: dpkg-deb no está disponible; omitiendo DEB."
fi

# --- RPM ---
if command -v rpmbuild >/dev/null 2>&1; then
	echo "==> Generando paquete RPM..."
	RPM_TOP="$WORK_DIR/rpmbuild"
	mkdir -p "$RPM_TOP"/{BUILD,BUILDROOT,RPMS,SOURCES,SPECS,SRPMS}

	cat > "$RPM_TOP/SPECS/$PKG_NAME.spec" <<EOF
%global _build_id_links none
%global debug_package %{nil}
%define __os_install_post %{nil}
%define _binary_payload w2.xzdio

Name:           $PKG_NAME
Version:        $VERSION
Release:        $RELEASE
Summary:        Uno Calculator for Linux with period (.) and comma (,) decimal fix
License:        MIT
URL:            https://github.com/cpm2608/calculator
AutoReqProv:    no
Requires:       gtk3, glib2, fontconfig, freetype, libicu, openssl-libs, (zlib or zlib-ng-compat), glibc, libgcc, libstdc++, libbrotli, libpng, expat
Recommends:     polkit

%description
Linux fork of unoplatform/calculator packaged exclusively as DEB and RPM.
Fixes decimal separator input for both period (.) and comma (,) keys across
main keyboard and numpad layouts (unoplatform/calculator#645).

%install
rm -rf %{buildroot}
mkdir -p %{buildroot}
cp -a "$STAGE/." %{buildroot}/
mkdir -p %{buildroot}/usr/share/licenses/$PKG_NAME
install -m 0644 "$ROOT_DIR/LICENSE" %{buildroot}/usr/share/licenses/$PKG_NAME/LICENSE

%post
if command -v update-desktop-database >/dev/null 2>&1; then
	update-desktop-database -q /usr/share/applications || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
	gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi

%postun
if command -v update-desktop-database >/dev/null 2>&1; then
	update-desktop-database -q /usr/share/applications || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
	gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi

%files
/opt/$PKG_NAME
/usr/bin/$PKG_NAME
/usr/share/applications/$PKG_NAME.desktop
/usr/share/icons/hicolor/*/apps/$PKG_NAME.png
%license /usr/share/licenses/$PKG_NAME/LICENSE
EOF

	rpmbuild -bb --define "_topdir $RPM_TOP" --target "$RPM_ARCH" "$RPM_TOP/SPECS/$PKG_NAME.spec"
	find "$RPM_TOP/RPMS" -name "*.rpm" -exec cp {} "$DIST_DIR/" \;
	echo "RPM creado en: $DIST_DIR/"
else
	echo "AVISO: rpmbuild no está disponible; omitiendo RPM."
fi

ls -lh "$DIST_DIR/"
