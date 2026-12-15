RUN JUMP PRINCE - AUDIO
==================

AshfallTheme.wav is the looping background music for the game. It is already
assigned to the AudioManager in Assets/Scenes/Main.unity, so the game plays
music the moment you press Play, and the track keeps looping every time the
player falls and respawns.

USING YOUR OWN TRACK
--------------------
1. Drag an .mp3, .ogg or .wav file into this folder.
2. In the Hierarchy, select the "AudioManager" object.
3. Expand it and select its "MusicSource" child.
4. Drag your clip into the AudioSource "Audio Clip" field, and make sure
   "Loop" is ticked.
5. (Optional) Also drag it into the AudioManager's "Music Clip" field, which
   is the field the AudioManager script reads when it calls StartMusic().

No code changes are required for any of this.

TIPS
----
* Keep music under a couple of minutes; it loops seamlessly either way.
* Compressed formats (ogg / mp3) keep the build small. WAV is uncompressed
  but gapless.
* The importer is configured automatically by
  Assets/Editor/PlatformerArtImporter.cs: decompressed on load, preloaded,
  and forced to mono, which is what makes the loop seamless.
