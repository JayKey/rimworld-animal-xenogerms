#!/usr/bin/env bash
# Builds a clean copy of the mod for the Steam Workshop and switches the game between it and this folder.
#
# The game uploads the whole mod folder, so uploading straight from the repository would also publish .git,
# the build folders and the working notes. Usage:
#
#   tools/release.sh build        compile, then copy only what the game needs into the release folder
#   tools/release.sh use-release  point the game's Mods/AnimalXenogerms at the release folder (for the upload)
#   tools/release.sh use-dev      point it back at this repository
#   tools/release.sh save-id      copy About/PublishedFileId.txt, written by the first upload, back here
#
# Folders can be overridden: RELEASE_DIR (default ../animal-xenogerms-release),
# RIMWORLD_MODS (default ~/.steam/steam/steamapps/common/RimWorld/Mods).
set -euo pipefail

REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
RELEASE_DIR="${RELEASE_DIR:-$(dirname "$REPO")/animal-xenogerms-release}"
MODS="${RIMWORLD_MODS:-$HOME/.steam/steam/steamapps/common/RimWorld/Mods}"
LINK="$MODS/AnimalXenogerms"
CONTENT=(About 1.7 Defs Patches Languages Textures LoadFolders.xml LICENSE)

point_link() {
	if [ -e "$LINK" ] && [ ! -L "$LINK" ]; then
		echo "$LINK is a real folder, not a link; not touching it." >&2
		exit 1
	fi
	ln -sfn "$1" "$LINK"
	echo "$LINK -> $1"
}

case "${1:-}" in
build)
	dotnet build -c Release "$REPO/Source/AnimalXenogerms" --nologo -v quiet
	dotnet build -c Release "$REPO/Source/AnimalXenogerms.VPE" --nologo -v quiet
	# The first upload wrote the Workshop id into the release folder. Without it the next upload would create a
	# second Workshop item, so it is rescued before the folder is rebuilt.
	if [ -f "$RELEASE_DIR/About/PublishedFileId.txt" ] && [ ! -f "$REPO/About/PublishedFileId.txt" ]; then
		cp "$RELEASE_DIR/About/PublishedFileId.txt" "$REPO/About/PublishedFileId.txt"
		echo "Saved Workshop id $(cat "$REPO/About/PublishedFileId.txt") to About/PublishedFileId.txt; commit it."
	fi
	rm -rf "$RELEASE_DIR"
	mkdir -p "$RELEASE_DIR"
	for item in "${CONTENT[@]}"; do
		cp -r "$REPO/$item" "$RELEASE_DIR/"
	done
	echo "Release folder: $RELEASE_DIR ($(find "$RELEASE_DIR" -type f | wc -l) files, $(du -sh "$RELEASE_DIR" | cut -f1))"
	;;
use-release)
	[ -f "$RELEASE_DIR/About/About.xml" ] || { echo "No release folder yet; run: tools/release.sh build" >&2; exit 1; }
	point_link "$RELEASE_DIR"
	;;
use-dev)
	point_link "$REPO"
	;;
save-id)
	cp "$RELEASE_DIR/About/PublishedFileId.txt" "$REPO/About/PublishedFileId.txt"
	echo "Saved Workshop id $(cat "$REPO/About/PublishedFileId.txt") to About/PublishedFileId.txt; commit it."
	;;
*)
	sed -n '2,13p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
	exit 1
	;;
esac
