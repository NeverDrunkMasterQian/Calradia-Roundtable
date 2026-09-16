"""
为 Bannerlord Steam 创意工坊封面准备
源: 桌面 卡拉狄亚圆桌会议封面图.png
目标: 1280x720 JPG <1MB，工坊封面标准
"""
from pathlib import Path
from PIL import Image
import sys

SRC = Path(r"C:\Users\muggi\Desktop\卡拉狄亚圆桌会议封面图.png")
DST_DIR = Path(r"D:\工作文件\05_游戏\国家战略评议会MOD\release")

T_W, T_H = 1280, 720
MAX = 1024 * 1024

def log(s):
    print(s, flush=True)

img = Image.open(SRC)
sw, sh = img.size
log(f"src: {sw}x{sh} mode={img.mode} size={SRC.stat().st_size}")

if img.mode in ("RGBA", "LA", "P"):
    bg = Image.new("RGB", img.size, (12, 10, 8))
    bg.paste(img.convert("RGBA"), mask=img.convert("RGBA").split()[-1])
    img = bg
elif img.mode != "RGB":
    img = img.convert("RGB")

def save_under(im, p, mx=MAX):
    p = Path(str(p).replace(".png", ".jpg"))
    lo, hi = 40, 95
    while lo < hi:
        mid = (lo + hi + 1) // 2
        im.save(p, "JPEG", quality=mid, optimize=True, progressive=True)
        if p.stat().st_size <= mx:
            lo = mid
        else:
            hi = mid - 1
    log(f"  -> {p.name} q={lo} {p.stat().st_size}B ({p.stat().st_size/1024:.0f}KB)")

DST_DIR.mkdir(parents=True, exist_ok=True)

log("[A] centered (refined)")
ca = Image.new("RGB", (T_W, T_H), (10, 8, 6))
# 原图 2047x1088 几乎是 16:9，撑满封面宽度 ~1280 高度 ~680
rw = T_W
rh = int(sh * rw / sw)
resized = img.resize((rw, rh), Image.LANCZOS)
# 垂直居中
ca.paste(resized, ((T_W - rw) // 2, (T_H - rh) // 2))
save_under(ca, DST_DIR / "WorkshopCover_centered.png")

log("[A2] full-bleed 16x9")
ca2 = img.resize((T_W, T_H), Image.LANCZOS)
save_under(ca2, DST_DIR / "WorkshopCover_fullbleed.png")

log("[B] stretched")
cb = img.resize((T_W, T_H), Image.LANCZOS)
save_under(cb, DST_DIR / "WorkshopCover_stretched.png")

log("[C] banner")
cc = Image.new("RGB", (T_W, T_H), (28, 22, 18))
rc = img.resize((T_W, int(sh * T_W / sw)), Image.LANCZOS)
cc.paste(rc, (0, (T_H - rc.height) // 2))
save_under(cc, DST_DIR / "WorkshopCover_banner.png")

log(f"Done -> {DST_DIR}")
