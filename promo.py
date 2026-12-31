"""Render the Windows timer promo with Pillow and imageio-ffmpeg."""
from pathlib import Path
from math import sin, cos, pi
from functools import lru_cache
from PIL import Image, ImageDraw, ImageFont
import imageio_ffmpeg

media = Path(__file__).parent / "media"
fps = 24
seconds = 4
size = (1280, 720)
blue = "#74acff"
white = "#f5f8ff"
scenes = [
    ("ready", "時間，一眼掌握", "浮動視窗隨時置頂", "切換簡報，也看得見倒數。", (672, 9, 732, 36)),
    ("focus", "一鍵選好時長", "給自己 25 分鐘", "選好時長，按「開始」就能專心工作。", (581, 386, 762, 412)),
    ("running", "還想多講一點？", "再加 1 分鐘", "倒數中按「+1 分」，馬上延長時間。", (693, 484, 762, 522)),
    ("finish", "時間到，換下一場", "歸零時變色提醒", "數字轉為珊瑚色，並播放系統提示音。", (12, 6, 111, 37)),
    ("ready", "下一場，準時開始", "Windows 倒數計時器", "下載 CountdownTimer.exe，雙擊開啟。", None),
]
shots = {name: Image.open(media / (name + ".png")).convert("RGB") for name, *_ in scenes}

@lru_cache(None)
def font(px):
    return ImageFont.truetype("C:/Windows/Fonts/msjhbd.ttc", px)

def ease(t):
    t = min(1, max(0, t))
    return t * t * (3 - 2 * t)

background = Image.new("RGB", size, "#091120")
paint = ImageDraw.Draw(background)
for radius in range(700, 0, -2):
    strength = (1 - radius / 700) ** 1.45
    color = tuple(round(base + amount * strength) for base, amount in zip((9,17,32), (19,76,173)))
    paint.ellipse((932-radius,360-radius,932+radius,360+radius), fill=color)
for x in range(8,1280,32):
    for y in range(8,720,32):
        paint.point((x,y), fill="#364b6b")

def render(index, t):
    name, headline, benefit, detail, target = scenes[index]
    accent = "#ffb4ab" if name == "finish" else blue
    frame = background.copy()
    draw = ImageDraw.Draw(frame)
    for tick in range(120):
        angle = tick * pi / 60 - pi / 2
        length = 20 if tick % 10 == 0 else 8
        def point(radius):
            return (932 + radius*cos(angle), 360 + radius*sin(angle))
        color = accent if tick < 120*t else "#375583"
        draw.line((point(324-length), point(324)), fill=color, width=3)
    draw.arc((592,20,1272,700), -90, -90 + 360*t, fill=accent, width=3)
    draw.text((64,74), "倒數計時器   /   WINDOWS", font=font(21), fill=blue)
    for row, (label, y, px, color) in enumerate([
            (headline,231,55,white), (benefit,322,39,accent), (detail,408,23,"#c2cfe6")]):
        drift = 45 * (1-ease((t-row*.035)*5))
        draw.text((64-drift,y),label,font=font(px),fill=color)
    shot = shots[name].copy()
    if target and .2 < t < .93:
        pen = ImageDraw.Draw(shot)
        x1,y1,x2,y2 = target
        padding = 4 + round(3*sin(6*pi*t))
        pen.rounded_rectangle((x1-padding,y1-padding,x2+padding,y2+padding),9,outline=accent,width=3)
        if .35 < t < .67:
            radius = int(44*(t-.35)/.32)
            x,y = x2-14,y2-8
            pen.ellipse((x-radius,y-radius,x+radius,y+radius),outline=white,width=2)
    width = int(550+42*ease(t*4)+14*t)
    height = round(width*shot.height/shot.width)
    frame.paste(shot.resize((width,height),Image.Resampling.LANCZOS),
                (932-width//2,360-height//2+round(30*(1-ease(t*4)))))
    for number in range(len(scenes)):
        x = 64 + number*90
        draw.rounded_rectangle((x,622,x+81,627),2,fill="#2b3e5b")
        if number <= index:
            draw.rounded_rectangle((x,622,x+81*(t if number==index else 1),627),2,fill=accent)
    return frame

if __name__ == "__main__":
    writer = imageio_ffmpeg.write_frames(str(media / "countdown.mp4"), size, fps=fps,
        codec="libx264", quality=8, output_params=["-movflags", "+faststart"])
    writer.send(None)
    try:
        previous = None
        for index in range(len(scenes)):
            for frame_number in range(fps*seconds):
                frame = render(index,frame_number/(fps*seconds-1))
                if previous and frame_number < 9:
                    frame = Image.blend(previous,frame,ease(frame_number/9))
                writer.send(frame.tobytes())
            previous = frame
    finally:
        writer.close()
