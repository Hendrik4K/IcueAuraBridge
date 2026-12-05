# Picks the distinct states out of the recorded setup runs and copies them to shots/run-<lang>/, plus a manifest.
import sys, json, os, glob, shutil
from PIL import Image, ImageChops, ImageStat
rec, runs = sys.argv[1], {'de': sys.argv[2], 'en': sys.argv[3]}
manifest = {}
for lang, pid in runs.items():
    out = os.path.join('shots', 'run-' + lang); shutil.rmtree(out, ignore_errors=True); os.makedirs(out)
    files = sorted(glob.glob(os.path.join(rec, '*_%s.png' % pid)))
    kept, prev = [], None
    for f in files:
        im = Image.open(f).convert('RGB')
        if ImageStat.Stat(im.convert('L')).mean[0] > 70: continue          # half-drawn window
        if prev is not None and prev.size == im.size:
            if ImageStat.Stat(ImageChops.difference(prev, im).convert('L')).mean[0] < 0.12: continue
        ms = int(os.path.basename(f).split('_')[0])
        name = '%02d.png' % len(kept); im.save(os.path.join(out, name))
        kept.append({'file': os.path.join(out, name).replace(chr(92), '/'), 'ms': ms, 'w': im.size[0], 'h': im.size[1]})
        prev = im
    t0 = kept[0]['ms']
    for k in kept: k['ms'] -= t0
    manifest[lang] = kept
    print(lang, len(kept), 'states', [(k['ms'], k['w'], k['h']) for k in kept])
open('shots/manifest.js', 'w').write('window.RUNS = ' + json.dumps(manifest) + ';\n')
ico = Image.open('../obj/IcueAuraBridge.ico'); ico.size = max(ico.ico.sizes()); ico.convert('RGBA').save('shots/app-icon.png')
