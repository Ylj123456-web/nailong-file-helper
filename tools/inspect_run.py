import sys,cv2
from PIL import Image,ImageDraw
from pathlib import Path
cap=cv2.VideoCapture(sys.argv[1])
times=[14.8+i*.2 for i in range(18)]
sheet=Image.new('RGB',(240*6,450*3),'#eeeeee')
out=Path('reference-analysis')
for i,t in enumerate(times):
    cap.set(cv2.CAP_PROP_POS_MSEC,t*1000)
    ok,frame=cap.read()
    if not ok: continue
    im=Image.fromarray(cv2.cvtColor(frame,cv2.COLOR_BGR2RGB))
    im.save(out/('run-%.2f.png'%t))
    im.thumbnail((240,426))
    x,y=(i%6)*240,(i//6)*450
    sheet.paste(im,(x,y+22));ImageDraw.Draw(sheet).text((x+8,y+4),'%.2fs'%t,fill='black')
sheet.save(out/'run-contact.jpg')
