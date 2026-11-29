from pathlib import Path
import sys, json
import cv2
from PIL import Image, ImageDraw

source = sys.argv[1]
out = Path(__file__).resolve().parents[1] / 'reference-analysis'
out.mkdir(exist_ok=True)
cap = cv2.VideoCapture(source)
fps = cap.get(cv2.CAP_PROP_FPS)
count = int(cap.get(cv2.CAP_PROP_FRAME_COUNT))
info = dict(fps=fps, frames=count, duration=count/fps, width=cap.get(3), height=cap.get(4))
print(json.dumps(info))
(out/'metadata.json').write_text(json.dumps(info, indent=2))
step = max(1, int(fps))
frames = []
for index in range(0,count,step):
    cap.set(cv2.CAP_PROP_POS_FRAMES,index)
    ok, bgr = cap.read()
    if not ok: continue
    im = Image.fromarray(cv2.cvtColor(bgr,cv2.COLOR_BGR2RGB))
    im.save(out / ('frame-%06d.png'%index))
    im.thumbnail((320,240))
    tile = Image.new('RGB',(340,270),'#eeeeee')
    tile.paste(im,((340-im.width)//2,22))
    ImageDraw.Draw(tile).text((8,4),'%.2fs / frame %d'%(index/fps,index),fill='black')
    frames.append(tile)
for start in range(0,len(frames),24):
    batch=frames[start:start+24]
    sheet=Image.new('RGB',(340*4,270*((len(batch)+3)//4)), 'white')
    for i,tile in enumerate(batch): sheet.paste(tile,((i%4)*340,(i//4)*270))
    sheet.save(out/('contact-%02d.jpg'%(start//24)))
cap.release()
