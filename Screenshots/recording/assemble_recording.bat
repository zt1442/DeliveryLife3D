@echo off
rem Assemble Delivery Life 3D gameplay recording (requires ffmpeg)
cd /d %~dp0
ffmpeg -y -framerate 12 -i frame_%%04d.jpg -c:v libx264 -pix_fmt yuv420p -r 30 gameplay_recording.mp4
