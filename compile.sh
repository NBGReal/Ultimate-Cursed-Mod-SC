#!/bin/bash
# Builds UCM.scmod.
# - Detects your distro and offers to install the .NET 10 SDK if it's missing.
# - Refuses to run on immutable distros outside a container (use distrobox, see message below).
set -u
cd "$(dirname "$0")"

NEED_MAJOR=10
OS_RELEASE=${OS_RELEASE:-/etc/os-release}

die() { echo "ERROR: $*" >&2; exit 1; }
ask() { local a; read -r -p "$1 [y/N] " a; case $a in [Yy]*) return 0;; *) return 1;; esac; }

# Pick up an SDK installed earlier by the dotnet-install fallback below.
if [ -x "$HOME/.dotnet/dotnet" ]; then
    export DOTNET_ROOT="$HOME/.dotnet"
    export PATH="$HOME/.dotnet:$PATH"
fi

ID=""; ID_LIKE=""; VARIANT_ID=""; PRETTY_NAME="this system"
# shellcheck disable=SC1090
[ -r "$OS_RELEASE" ] && . "$OS_RELEASE"

in_container() {
    [ "${UCM_ASSUME_CONTAINER:-0}" = 1 ] || [ -n "${CONTAINER_ID:-}" ] \
        || [ -f /run/.containerenv ] || [ -f /.dockerenv ]
}

is_immutable() {
    [ -e "${OSTREE_FILE:-/run/ostree-booted}" ] && return 0   # Silverblue, Kinoite, Bazzite, Bluefin, CoreOS...
    case " $ID $ID_LIKE " in
        *" nixos "*|*" steamos "*|*" vanilla "*|*" opensuse-microos "*|*" opensuse-aeon "*|*" opensuse-kalpa "*|*" flatcar "*) return 0 ;;
    esac
    case "$VARIANT_ID" in
        *silverblue*|*kinoite*|*sericea*|*onyx*|*coreos*|*iot*|*atomic*|*microos*|*aeon*|*kalpa*|*immutable*) return 0 ;;
    esac
    command -v transactional-update >/dev/null 2>&1 && return 0
    return 1
}

family() {
    case " $ID $ID_LIKE " in
        *" arch "*) echo arch ;;
        *" debian "*|*" ubuntu "*) echo debian ;;
        *" fedora "*|*" rhel "*|*" centos "*) echo fedora ;;
        *" suse "*|*" opensuse "*) echo suse ;;
        *) echo unknown ;;
    esac
}

have_sdk() {
    command -v dotnet >/dev/null 2>&1 && dotnet --list-sdks 2>/dev/null | grep -q "^${NEED_MAJOR}\."
}

if [ "${UCM_DETECT_ONLY:-0}" = 1 ]; then
    echo "family=$(family) container=$(in_container && echo yes || echo no) immutable=$(is_immutable && echo yes || echo no)"
    exit 0
fi

# ---- immutable distro check ----
if ! in_container && is_immutable; then
    cat >&2 <<MSG
ERROR: $PRETTY_NAME looks like an immutable distro, so this script won't install
the .NET SDK on the host. Build inside a distrobox container instead:

    distrobox create --name scmod --image archlinux:latest    # fedora:latest, ubuntu:24.04 etc. also work
    distrobox enter scmod
    cd "$PWD"
    ./compile.sh

Your home folder is shared with the container, so the project is already there.
distrobox is often preinstalled on Universal Blue images (Bazzite, Bluefin, Aurora);
on other immutable distros install it with the tools your distro provides.
MSG
    exit 1
fi

# ---- dependencies ----
SUDO=""
install_with_script() {
    echo "Using Microsoft's official dotnet-install script (installs to ~/.dotnet, no root needed)."
    local tmp; tmp=$(mktemp)
    if command -v curl >/dev/null 2>&1; then
        curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$tmp" || die "Download failed."
    elif command -v wget >/dev/null 2>&1; then
        wget -qO "$tmp" https://dot.net/v1/dotnet-install.sh || die "Download failed."
    else
        die "Need curl or wget to download the installer."
    fi
    bash "$tmp" --channel "${NEED_MAJOR}.0" --install-dir "$HOME/.dotnet" || die "dotnet-install failed."
    rm -f "$tmp"
    export DOTNET_ROOT="$HOME/.dotnet"
    export PATH="$HOME/.dotnet:$PATH"
}

install_deps() {
    if [ "$(id -u)" -ne 0 ]; then
        command -v sudo >/dev/null 2>&1 && SUDO="sudo"
    fi
    local fam; fam=$(family)
    echo "Detected: $PRETTY_NAME (family: $fam)"
    case $fam in
        arch)
            [ "$(id -u)" -ne 0 ] && [ -z "$SUDO" ] && die "Need root or sudo to run pacman."
            $SUDO pacman -S --needed dotnet-sdk-${NEED_MAJOR}.0 || die "pacman failed."
            ;;
        debian)
            [ "$(id -u)" -ne 0 ] && [ -z "$SUDO" ] && die "Need root or sudo to run apt."
            $SUDO apt-get update
            if apt-cache show dotnet-sdk-${NEED_MAJOR}.0 >/dev/null 2>&1; then
                $SUDO apt-get install -y dotnet-sdk-${NEED_MAJOR}.0 || die "apt failed."
            else
                echo "dotnet-sdk-${NEED_MAJOR}.0 isn't in your configured repositories."
                install_with_script
            fi
            ;;
        fedora)
            [ "$(id -u)" -ne 0 ] && [ -z "$SUDO" ] && die "Need root or sudo to run dnf."
            if dnf info dotnet-sdk-${NEED_MAJOR}.0 >/dev/null 2>&1; then
                $SUDO dnf install -y dotnet-sdk-${NEED_MAJOR}.0 || die "dnf failed."
            else
                echo "dotnet-sdk-${NEED_MAJOR}.0 isn't in your configured repositories."
                install_with_script
            fi
            ;;
        suse)
            [ "$(id -u)" -ne 0 ] && [ -z "$SUDO" ] && die "Need root or sudo to run zypper."
            if zypper --non-interactive info dotnet-sdk-${NEED_MAJOR}.0 >/dev/null 2>&1; then
                $SUDO zypper --non-interactive install dotnet-sdk-${NEED_MAJOR}.0 || die "zypper failed."
            else
                echo "dotnet-sdk-${NEED_MAJOR}.0 isn't in your configured repositories."
                install_with_script
            fi
            ;;
        *)
            echo "Unrecognised distro, so no package manager install is available."
            install_with_script
            ;;
    esac
}

if ! have_sdk; then
    echo ".NET ${NEED_MAJOR} SDK not found."
    if ask "Install it now? (uses sudo where needed)"; then
        install_deps
        have_sdk || die "Install finished but the .NET ${NEED_MAJOR} SDK still isn't found. Open a new terminal and retry, or see https://dotnet.microsoft.com/download/dotnet/${NEED_MAJOR}.0. If dotnet complains about ICU, install your distro's libicu package."
    else
        die "The .NET ${NEED_MAJOR} SDK is required. See https://dotnet.microsoft.com/download/dotnet/${NEED_MAJOR}.0"
    fi
fi

# ---- build ----
[ -f UCM.csproj ] || die "UCM.csproj not found next to compile.sh."
dotnet build UCM.csproj -c Release || die "Build failed, see the errors above."
cp bin/Release/UCM.scmod ./UCM.scmod || die "Built, but couldn't find bin/Release/UCM.scmod."
echo "Built ./UCM.scmod"
