"""render.py <fx> <out.png> [--t 0] [--size 768x432] [--bg r,g,b] [--frames n --dt x] [k=v ...]"""
import sys, numpy as np
from PIL import Image
import fx

def parse_val(s):
    if "," in s: return tuple(float(x) for x in s.split(","))
    return float(s)

def main():
    args = sys.argv[1:]
    name, out = args[0], args[1]
    t = 0.0; W, H = 768, 432; bg = (0.03, 0.03, 0.035); frames = 1; dt = 0.5
    over = {}
    i = 2
    while i < len(args):
        a = args[i]
        if a == "--t": t = float(args[i+1]); i += 2
        elif a == "--size": W, H = map(int, args[i+1].split("x")); i += 2
        elif a == "--bg": bg = tuple(float(x) for x in args[i+1].split(",")); i += 2
        elif a == "--frames": frames = int(args[i+1]); i += 2
        elif a == "--dt": dt = float(args[i+1]); i += 2
        else:
            k, v = a.split("="); over[k] = parse_val(v); i += 1
    g = fx.ALL[name]()
    additive = g.blend == "additive"
    imgs = []
    for k in range(frames):
        col, al = g.eval(W, H, t + k * dt, over)
        bgc = np.array(bg, np.float32)[None, None, :]
        if additive:
            rgb = bgc + col * al
        else:
            rgb = bgc * (1 - al) + col * al
        rgb = np.clip(rgb, 0, 1)
        rgb = np.power(rgb, 1 / 2.2) if False else rgb   # Unity default gamma pipeline: colors as-is
        img = (rgb[::-1] * 255).astype(np.uint8)        # flip: V=0 at the bottom
        imgs.append(Image.fromarray(img))
    if frames == 1:
        imgs[0].save(out)
    else:
        cols = min(frames, 3); rows = (frames + cols - 1) // cols
        sheet = Image.new("RGB", (cols * W, rows * H))
        for k, im in enumerate(imgs):
            sheet.paste(im, ((k % cols) * W, (k // cols) * H))
        sheet.save(out)
    print("saved", out, "nodes:", len(g.nodes), "props:", len(g.props))

main()
