# Turns the filmed setup window (capture.ps1) into the frames the GIF plays, at a fixed frame rate.
# Input:  shots/cap-<lang>/welcome/<ms>.png  (--page welcome, one still)
#         shots/cap-<lang>/check/<ms>.png    (--page check: the rows tick one by one, then "Next >" lights up)
#         shots/cap-<lang>/choose/<ms>.png   (--page choose, one still: quick setup with "Here's what will happen:")
#         shots/cap-<lang>/run/<ms>.png      (--page run: the install steps, then "Up and running.")
# Output: shots/frames-<lang>/... and shots/win.js (file lists, size, position of the blue button in the corner)
import glob, json, os
from PIL import Image, ImageChops, ImageStat

HERE = os.path.dirname(os.path.abspath(__file__))
FPS = 12

def load(folder):
    fs = sorted(glob.glob(os.path.join(folder, '*.png')), key=lambda f: int(os.path.basename(f)[:-4]))
    return [(int(os.path.basename(f)[:-4]), Image.open(f).convert('RGB')) for f in fs]

def diff(a, b):
    return ImageStat.Stat(ImageChops.difference(a, b).convert('L')).mean[0]

def count(im, box, test):
    x0, y0, x1, y1 = box
    px = im.load()
    return sum(1 for x in range(x0, x1, 2) for y in range(y0, y1, 2) if test(px[x, y]))

blue = lambda p: p[2] > 220 and p[1] > 160 and p[0] < 130          # the accent button (dark theme)
colourful = lambda p: max(p) - min(p) > 120                          # the big logo in the picture column

def button(im, box):
    """Centre of the blue button inside box."""
    x0, y0, x1, y1 = box
    px = im.load()
    pts = [(x, y) for x in range(x0, x1) for y in range(y0, y1) if blue(px[x, y])]
    xs, ys = [p[0] for p in pts], [p[1] for p in pts]
    return [(min(xs) + max(xs)) // 2, (min(ys) + max(ys)) // 2]

def sample(frames, t0, t1):
    """One frame per 1/FPS second between t0 and t1 (ms), the nearest recorded one."""
    out, t = [], t0
    while t <= t1:
        out.append(min(frames, key=lambda f: abs(f[0] - t))[1]); t += 1000.0 / FPS
    return out

win = {}
for lang in ('de', 'en'):
    cap = os.path.join(HERE, 'shots', 'cap-' + lang)
    check, run = load(os.path.join(cap, 'check')), load(os.path.join(cap, 'run'))
    welcome, choose = load(os.path.join(cap, 'welcome'))[-1][1], load(os.path.join(cap, 'choose'))[-1][1]
    W, H = check[-1][1].size

    # check page: from the first frame until it stops changing
    last = check[-1][1]
    end = next(i for i in range(len(check)) if all(diff(f, last) < 0.3 for _, f in check[i:]))
    cframes = sample(check, check[0][0], check[end][0])

    # run page: from the step list (the "One moment" page before it is skipped) to the finish page with the big logo
    first = next(i for i, (_, f) in enumerate(run) if diff(f, run[0][1]) > 0.3)
    done = next(i for i, (_, f) in enumerate(run) if count(f, (30, 220, 140, 340), colourful) > 150)
    rframes = sample(run, run[first][0], run[done - 1][0])
    dframe = run[min(len(run) - 1, done + 8)][1]

    d = os.path.join(HERE, 'shots', 'frames-' + lang); os.makedirs(d, exist_ok=True)
    files = {'w': W, 'h': H, 'fps': FPS, 'check': [], 'run': []}
    for key, frames, pre in (('check', cframes, 'c'), ('run', rframes, 'r')):
        for i, im in enumerate(frames):
            f = 'shots/frames-%s/%s%03d.png' % (lang, pre, i)
            im.save(os.path.join(HERE, f)); files[key].append(f)
    for key, im in (('welcome', welcome), ('choose', choose), ('done', dframe)):
        files[key] = 'shots/frames-%s/%s.png' % (lang, key); im.save(os.path.join(HERE, files[key]))
    corner = (W // 2, H - 70, W - 4, H - 4)
    files['next'] = button(welcome, corner)      # "Next >", "Install" and "Finish" all end in the same corner
    files['install'] = button(choose, corner)
    files['fertig'] = button(dframe, corner)
    win[lang] = files
    print(lang, len(cframes), 'check,', len(rframes), 'run frames; next', files['next'], 'install', files['install'], 'finish', files['fertig'])

with open(os.path.join(HERE, 'shots', 'win.js'), 'w', encoding='utf-8') as fh:
    fh.write('window.WIN = ' + json.dumps(win) + ';\n')
ico = Image.open(os.path.join(HERE, '..', 'setup', 'logo.ico')); ico.size = max(ico.ico.sizes())
ico.convert('RGBA').save(os.path.join(HERE, 'shots', 'app-icon.png'))
