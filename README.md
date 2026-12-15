# Run Jump Prince

Run Jump Prince is a 2D tower-climbing game. Chain jumps from floor to floor as the camera follows your climb. A missed landing can send you down several floors. Falling past the bottom of the tower returns you to the starting line.

## Play on Windows

[Download the standalone Windows build](https://github.com/epaulantonlimjoco20/Run-Jump-Prince/releases/download/windows-standalone/Run-Jump-Prince.exe). Run **Run-Jump-Prince.exe** on 64-bit Windows. The launcher unpacks its game files automatically. Unity Editor is not required.

## Controls

| Action | Keys |
| --- | --- |
| Move | A and D, or the left and right arrow keys |
| Jump | Space, W or the up arrow |
| Restart | R |

## Play in Unity

Open the repository in Unity Hub, load `Assets/Scenes/Main.unity` and press **Play**. The floor counter tracks your progress. The background track loops through falls and respawns. To change it, assign a looping audio clip to the scene's `AudioManager/MusicSource`.
