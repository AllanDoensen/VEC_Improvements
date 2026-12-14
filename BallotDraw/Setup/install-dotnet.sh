#!/usr/bin/env bash
# Install the .NET SDK on Ubuntu, so the C# code in this repository can be run.
#
# Usage:   ./BallotDraw/Setup/install-dotnet.sh [version]
# Example: ./BallotDraw/Setup/install-dotnet.sh        (installs .NET 10, the default)
#          ./BallotDraw/Setup/install-dotnet.sh 8.0    (installs .NET 8 instead)
#
# Installs from Ubuntu's own package repositories. Needs sudo.
# See BallotDraw/Setup/ReadMe.md for details.

set -euo pipefail

SDK_VERSION="${1:-10.0}"
PACKAGE="dotnet-sdk-${SDK_VERSION}"

# Use sudo unless already running as root.
if [ "$(id -u)" -eq 0 ]; then
    SUDO=""
else
    SUDO="sudo"
fi

# This script only supports Ubuntu.
if [ ! -r /etc/os-release ] || ! grep -q '^ID=ubuntu' /etc/os-release; then
    echo "Error: this script is for Ubuntu. For other systems, see" >&2
    echo "https://learn.microsoft.com/dotnet/core/install/linux" >&2
    exit 1
fi

. /etc/os-release
echo "System: ${PRETTY_NAME}"

# Stop early if this SDK version is already installed.
INSTALLED_SDKS="$(command -v dotnet >/dev/null 2>&1 && dotnet --list-sdks || true)"
if grep -q "^${SDK_VERSION}\." <<<"${INSTALLED_SDKS}"; then
    echo ".NET SDK ${SDK_VERSION} is already installed:"
    dotnet --list-sdks
    exit 0
fi

echo "Updating package lists..."
$SUDO apt-get update

if ! apt-cache show "${PACKAGE}" >/dev/null 2>&1; then
    echo "Error: package ${PACKAGE} isn't available for ${PRETTY_NAME}." >&2
    echo "Try another version (for example 8.0), or see" >&2
    echo "https://learn.microsoft.com/dotnet/core/install/linux-ubuntu" >&2
    exit 1
fi

echo "Installing ${PACKAGE}..."
$SUDO apt-get install -y "${PACKAGE}"

echo
echo "Installed. SDKs now available:"
dotnet --list-sdks
