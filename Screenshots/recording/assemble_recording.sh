#!/bin/sh
# Assemble Delivery Life 3D gameplay recording (requires ffmpeg)
set -e
cd "$(dirname "$0")"
ffmpeg -y -framerate 12 -i frame_%04d.jpg -c:v libx264 -pix_fmt yuv420p -r 30 gameplay_recording.mp4
echo "Wrote gameplay_recording.mp4"
