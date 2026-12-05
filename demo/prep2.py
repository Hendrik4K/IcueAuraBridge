# Builds the setup window images for the GIF, all in one fixed size (562 x 823), so the window never jumps:
#   check0..check6  check page while the checks run (rows tick one by one), check7 = finished check page
#   runNN           the recorded install steps, padded at the bottom
#   done            "Up and running.": text at the top, buttons moved to the bottom
# Input: shots/check-LANG.png and the run frames listed in shots/manifest.js (from prep.py).
import json, os
from PIL import Image, ImageStat

HERE = os.path.dirname(os.path.abspath(__file__))
W, H = 562, 823
ROWS = [183, 235, 287, 339, 391, 443]            # icon centres of the six check rows (same on the run page)
BG = (16, 17, 19)

man = open(os.path.join(HERE, 'shots', 'manifest.js'), encoding='utf-8').read()
RUNS = json.loads(man[man.index('{'):man.rindex('}') + 1])
out = {}

def base(src):
    """Empty window in the final size: every row is the plain background row of a run frame (keeps the side borders)."""
    im = Image.new('RGB', (W, H))
    y0 = min(640, src.height - 6)                                   # a blank row below the content
    row = src.crop((0, y0, W, y0 + 1))
    for y in range(H): im.paste(row, (0, y))
    return im

def finish(im, src):
    im.paste(src.crop((0, 0, W, 26)), (0, 0))                      # title bar
    im.paste(src.crop((0, src.height - 2, W, src.height)), (0, H - 2))   # bottom edge
    return im

for lang, run in RUNS.items():
    d = os.path.join(HERE, 'shots', 'win-' + lang); os.makedirs(d, exist_ok=True)
    done_i = next(i for i, r in enumerate(run) if r['h'] < run[0]['h'])
    def yellow(im, cy): return any(im.getpixel((x, y))[0] > 200 and im.getpixel((x, y))[2] < 90 for x in range(26, 52) for y in range(cy - 11, cy + 11))
    frames = [Image.open(os.path.join(HERE, r['file'])).convert('RGB') for r in run[:done_i]]
    first = next(im for im in frames if yellow(im, ROWS[1]))          # row 2 busy, row 3 still pending
    icon = lambda cy: first.crop((24, cy - 13, 54, cy + 13))
    busy, pending = icon(ROWS[1]), icon(ROWS[2])                    

    chk = Image.open(os.path.join(HERE, 'shots', 'check-' + lang + '.png')).convert('RGB')
    full = finish(base(first), first); full.paste(chk.crop((2, 26, W - 2, H - 2)), (2, 26)); finish(full, first)
    files = {'check': [], 'run': [], 'done': None}
    for n in range(7):                                             # n rows ticked; row n is busy
        im = full.copy()
        for i, cy in enumerate(ROWS):
            if i >= n:
                im.paste(busy if i == n else pending, (24, cy - 13))
                im.paste(BG, (56, cy + 9, W - 6, cy + 27))          # detail line appears with the tick
        im.paste(BG, (6, 468, W - 6, H - 6))                       # "Here's what will happen" and the buttons come last
        f = 'shots/win-%s/check%d.png' % (lang, n); im.save(os.path.join(HERE, f)); files['check'].append(f)
    f = 'shots/win-%s/check7.png' % lang; full.save(os.path.join(HERE, f)); files['check'].append(f)

    good = [r for r in run[:done_i] if ImageStat.Stat(Image.open(os.path.join(HERE, r['file'])).convert('L').crop((20, 130, 540, 640))).mean[0] > 12]   # skip half-drawn frames
    for i, r in enumerate(good):
        src = Image.open(os.path.join(HERE, r['file'])).convert('RGB')
        im = base(src); im.paste(src.crop((0, 0, W, src.height - 2)), (0, 0)); finish(im, src)
        f = 'shots/win-%s/run%02d.png' % (lang, i); im.save(os.path.join(HERE, f)); files['run'].append(f)

    src = Image.open(os.path.join(HERE, run[done_i]['file'])).convert('RGB')
    cut = 368                                                      # between the text and the button row
    im = base(src); im.paste(src.crop((0, 0, W, cut)), (0, 0))
    im.paste(src.crop((0, cut, W, src.height - 2)), (0, H - 2 - (src.height - 2 - cut))); finish(im, src)
    f = 'shots/win-%s/done.png' % lang; im.save(os.path.join(HERE, f)); files['done'] = f
    files['doneShift'] = H - src.height                            # how far the buttons moved down
    out[lang] = files

with open(os.path.join(HERE, 'shots', 'win.js'), 'w', encoding='utf-8') as fh:
    fh.write('window.WIN = ' + json.dumps(out) + ';\n')
print({k: (len(v['check']), len(v['run'])) for k, v in out.items()})
