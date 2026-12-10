#!/bin/sh
# Antigravity supplies the session JSON on stdin. Publish only its quota object.
set -eu
umask 077
dir="$HOME/Library/Application Support/TokenViewer"
mkdir -p "$dir"
tmp=$(mktemp "$dir/.antigravity-status.XXXXXX")
trap 'rm -f "$tmp"' EXIT
if ! /usr/bin/plutil -extract quota json -expect dictionary -o "$tmp" - 2>/dev/null; then
    exit 0
fi
mv -f "$tmp" "$dir/antigravity-status.json"
