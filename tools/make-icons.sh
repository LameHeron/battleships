#!/bin/sh
# Makes the icon files from assets/source/app-icon/icon.svg. Runs on macOS and needs librsvg and Python.
set -eu
cd "$(dirname "$0")/.."
source=assets/source/app-icon/icon.svg
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

for size in 16 32 48 256; do
    rsvg-convert -w $size -h $size $source -o "$work/$size.png"
done
cp "$work/256.png" assets/content/branding/icon.png

# Windows: a header, one entry per size, then the PNG files themselves.
python3 -I - "$work" assets/source/app-icon/icon.ico <<'PY'
import struct, sys
sizes = [16, 32, 48, 256]
images = [open(f"{sys.argv[1]}/{size}.png", "rb").read() for size in sizes]
offset = 6 + 16 * len(sizes)
with open(sys.argv[2], "wb") as ico:
    ico.write(struct.pack("<HHH", 0, 1, len(sizes)))
    for size, image in zip(sizes, images):
        ico.write(struct.pack("<BBBBHHII", size % 256, size % 256, 0, 0, 1, 32, len(image), offset))
        offset += len(image)
    for image in images:
        ico.write(image)
PY

# macOS: icons there leave a margin around the tile.
set="$work/icon.iconset"
mkdir "$set"
for size in 16 32 128 256 512; do
    for scale in 1 2; do
        pixels=$((size * scale))
        tile=$((pixels * 824 / 1024))
        margin=$(((pixels - tile) / 2))
        name=$([ $scale = 1 ] && echo "${size}x$size" || echo "${size}x$size@2x")
        rsvg-convert -w $tile -h $tile --page-width $pixels --page-height $pixels \
            --left $margin --top $margin $source -o "$set/icon_$name.png"
    done
done
iconutil -c icns "$set" -o assets/source/app-icon/icon.icns
