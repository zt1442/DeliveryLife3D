# Joystick gameplay recording (SIMULATION)

Edit-mode simulation, NOT device/PlayMode footage. The real input path is driven: VirtualJoystick.ApplyVector -> InputReader.StepInput -> VehicleController.FixedUpdate; the player transform is integrated from ForwardSpeedMs/YawRateDegPerSec.

- Sequence: 0-3s stick up (pedal), 3-5s up-right, 5-7s up-left, 7-8.5s up, 8.5-10s stick down (brake/reverse)
- Frames: 120 JPGs at 12 fps, 896x504, HUD shown
- Travelled (sim): 57.0 m, final yaw 0 deg
- Assemble: ffmpeg -y -framerate 12 -i frame_%04d.jpg -c:v libx264 -pix_fmt yuv420p -r 30 gameplay_joystick_simulation.mp4
