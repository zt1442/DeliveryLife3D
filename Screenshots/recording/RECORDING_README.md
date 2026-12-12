# Gameplay recording

- Frames: 104 JPGs at 12 fps (960x540)
- Route: road (A* lane graph), 52 m, player -> restaurant
- Assemble: `sh assemble_recording.sh` (or the .bat on Windows)
- Equivalent ffmpeg command:
  ffmpeg -y -framerate 12 -i frame_%04d.jpg -c:v libx264 -pix_fmt yuv420p -r 30 gameplay_recording.mp4
- Note: Edit-mode scripted drive: player pose follows the GPS route polyline; physics/courier animation are not simulated. For true gameplay footage use the PlayMode recorder.
