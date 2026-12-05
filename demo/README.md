# Setup demo GIF

Source of `docs/setup-demo-de.gif` and `docs/setup-demo-en.gif`. The scene is plain HTML/SVG (`scene.html`); `timeline.js` places every element for a time `t`, so each frame can be rendered on its own.

1. **Record the setup** (only needed when the setup window changes). Start `rec.ps1 -Out <folder>` in Windows PowerShell 5, then run the setup once in German and once in English (`--lang en`). It only captures while the setup is the foreground window, so nothing else on the screen ends up in the frames. File names are `<ms>_<pid>.png`.
2. **Pick the states:** `python prep.py <folder> <pid-de> <pid-en>` writes `shots/run-de/`, `shots/run-en/` and `shots/manifest.js`. `shots/check-de.png` and `shots/check-en.png` are window shots of the check page.
3. **Build the window images:** `python prep2.py` makes all setup pages the same size (`shots/win-*/`, `shots/win.js`), so the window doesn't jump in the GIF.
4. **Render:** `node cap.mjs <frames-folder> 12 auto 0 de` (Node 22+, Microsoft Edge). `TIMES=1.5,9.8 node cap.mjs …` renders single moments.
5. **Encode** (ffmpeg):
   ```
   ffmpeg -framerate 12 -i <frames>/f%04d.png -vf "scale=1120:-1:flags=lanczos,palettegen=max_colors=96:stats_mode=diff" pal.png
   ffmpeg -framerate 12 -i <frames>/f%04d.png -i pal.png -lavfi "[0]scale=1120:-1:flags=lanczos[x];[x][1]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" -loop 0 ../docs/setup-demo-de.gif
   ```

Lighting in the scene: pump and RAM run the colour cycle, mainboard and graphics card blink red. During the setup everything blinks red, goes dark just before "Up and running.", then all parts (and the cursor) run the same cycle. No vendor logos, only stylised parts.
