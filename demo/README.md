# Setup demo GIF

Source of `docs/setup-demo-de.gif` and `docs/setup-demo-en.gif`. The scene is plain HTML/SVG (`scene.html`); `timeline.js` places every element for a time `t`, so each frame can be rendered on its own.

1. **Film the setup window** (only needed when the setup window changes). `build.ps1` first, then in Windows PowerShell 5, for `de` and `en` (the GIF shows the dark theme):
   ```
   .\capture.ps1 -Exe ..\bin\IcueAuraBridge-Setup.exe -A "--page welcome --theme dark --lang de" -Out shots\cap-de\welcome -Seconds 2
   .\capture.ps1 -Exe ..\bin\IcueAuraBridge-Setup.exe -A "--page check --theme dark --lang de" -Out shots\cap-de\check -Seconds 7
   .\capture.ps1 -Exe ..\bin\IcueAuraBridge-Setup.exe -A "--page choose --theme dark --lang de" -Out shots\cap-de\choose -Seconds 2
   .\capture.ps1 -Exe ..\bin\IcueAuraBridge-Setup.exe -A "--page run --theme dark --lang de" -Out shots\cap-de\run -Seconds 14
   ```
   `capture.ps1` films the window with `PrintWindow` about 20 times a second, so it doesn't have to be in front. `--page run` plays the install steps with the same texts as a real run but changes nothing on the PC; it ends on "Up and running.".
2. **Pick the frames:** `python prep.py` writes `shots/frames-<lang>/` (12 per second: the welcome page, the check page from the first line until it is finished, the setup type page, the install steps up to "Up and running.") and `shots/win.js` with the positions of the blue buttons for the cursor.
3. **Render:** `node cap.mjs <frames-folder> 12 auto 0 de` (Node 22+, Microsoft Edge). `TIMES=1.5,9.8 node cap.mjs …` renders single moments.
4. **Encode** (ffmpeg):
   ```
   ffmpeg -framerate 12 -i <frames>/f%04d.png -vf "scale=1120:-1:flags=lanczos,palettegen=max_colors=96:stats_mode=diff" pal.png
   ffmpeg -framerate 12 -i <frames>/f%04d.png -i pal.png -lavfi "[0]scale=1120:-1:flags=lanczos[x];[x][1]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" -loop 0 ../docs/setup-demo-de.gif
   ```

`shots/cap-*` and `shots/frames-*` are not in git; steps 1 and 2 recreate them.

The browser in the scene shows the README's download button (`docs/badges/`); the cursor clicks it. Lighting: pump and RAM run the colour cycle, mainboard and graphics card blink red. During the setup everything blinks red, goes dark just before "Up and running.", then all parts (and the cursor) run the same cycle. No vendor logos, only stylised parts.
