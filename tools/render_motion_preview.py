"""Compose captured application layers, not screenshots of the user's desktop."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import json,sys,wave,subprocess
import numpy as np
root=Path(__file__).resolve().parents[1]
source=root/'motion-preview'
left,top,right,bottom,home_x,home_y=map(int,(source/'viewport.txt').read_text().split())
x0=max(left,home_x-220);y0=max(top,home_y-70)
x1=right
pet_height=Image.open(source/'0000-pet.png').height
y1=min(bottom,home_y+max(350,pet_height+75))
scale=min(1,1100/(x1-x0))
width=round((x1-x0)*scale);height=round((y1-y0)*scale)+44
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',18)
labels={'locating':'记住原照片位置 · 照片不搬动','walking':'慢慢走向原照片 · 第六段脚步声','confirm':'指着原处的照片 · 第五段询问','eat':'确认后才把原照片吞进去','chew':'鼓腮咀嚼 · 保留咀嚼声','burp':'保留底音 · 叠加第二段打嗝','laugh':'打嗝后再笑 · 第一段录音','crouch':'笑完马上播放第四段 · 蓄势开跑','runout':'跑出屏幕 · 第四段录音','offscreen':'离屏等待 · 静音','runin':'跑回来 · 快到原位播放第三段','arrived':'回到原位 · 第三段录音完整播完','idle':'奶龙原停留位置'}
rows=[line.split('\t') for line in (source/'frames.tsv').read_text('utf-8-sig').splitlines()]
# Include the confirmation card even when it extends left of the home position.
x0=max(left,min([x0]+[int(row[10])-20 for row in rows if row[9]=='1']))
scale=min(1,1100/(x1-x0))
width=round((x1-x0)*scale);width+=width%2
height=round((y1-y0)*scale)+44
frames=[];durations=[]
for i,row in enumerate(rows):
    identifier,time,x,y,visible,phase,token,tx,ty,bubble,bx,by=row[:12]
    canvas=Image.new('RGBA',(width,height),'#24383d')
    draw=ImageDraw.Draw(canvas)
    draw.text((12,10),labels.get(phase,phase),font=font,fill='#fff1c7')
    draw.line((width-2,44,width-2,height),fill='#96a99a',width=2)
    def paste(filename,px,py):
        im=Image.open(source/(identifier+filename)).convert('RGBA')
        im=im.resize((max(1,round(im.width*scale)),max(1,round(im.height*scale))),Image.Resampling.LANCZOS)
        canvas.alpha_composite(im,(round((int(px)-x0)*scale),44+round((int(py)-y0)*scale)))
    if len(row)>12 and row[12]=='1':paste('-original.png',row[13],row[14])
    if visible=='1':paste('-pet.png',x,y)
    if token=='1':paste('-token.png',tx,ty)
    if bubble=='1':paste('-bubble.png',bx,by)
    frames.append(canvas.convert('RGB'))
    duration=int(rows[i+1][1])-int(time) if i+1<len(rows) else 900
    durations.append(max(10,duration))
frames[0].save(root/'motion-preview.gif',save_all=True,append_images=frames[1:],duration=durations,loop=0,optimize=True)
for wanted in ('walking','confirm','eat','chew','burp','laugh','runout','runin'):
    for row,frame in zip(rows,frames):
        if row[5]==wanted:
            frame.save(root/(wanted+'-preview.png'));break
print(json.dumps({'frames':len(frames),'duration':sum(durations)/1000,'size':[width,height]}))
if len(sys.argv)>1:
    import cv2
    fps=30;video_height=height+(height%2)
    silent=source/'preview-silent.avi'
    writer=cv2.VideoWriter(str(silent),cv2.VideoWriter_fourcc(*'MJPG'),fps,(width,video_height))
    elapsed=0;written=0
    for frame,duration in zip(frames,durations):
        elapsed+=duration/1000
        pixels=np.array(frame)
        if video_height!=height:pixels=np.pad(pixels,((0,1),(0,0),(0,0)),mode='edge')
        while written/fps<elapsed:
            writer.write(cv2.cvtColor(pixels,cv2.COLOR_RGB2BGR));written+=1
    writer.release()
    rate=44100;mix=np.zeros(round(written/fps*rate),np.float64)
    cues=[line.split('\t') for line in (source/'cues.tsv').read_text('utf-8-sig').splitlines()]
    for i,(timestamp,cue,loop_flag) in enumerate(cues):
        if cue=='stop':continue
        start=int(timestamp);end=int(cues[i+1][0]) if i+1<len(cues) else len(mix)/rate*1000
        loop=loop_flag=='1'
        with wave.open(str(root/'assets'/'reference'/(cue+'.wav')),'rb') as audio:
            samples=np.frombuffer(audio.readframes(audio.getnframes()),dtype='<i2').astype(float)
        count=min(len(mix)-round(start/1000*rate),round((end-start)/1000*rate))
        if loop:samples=np.resize(samples,count)
        else:samples=samples[:count]
        offset=round(start/1000*rate);mix[offset:offset+len(samples)]+=samples
    audio_path=source/'preview-audio.wav'
    with wave.open(str(audio_path),'wb') as audio:
        audio.setparams((1,2,rate,0,'NONE','not compressed'));audio.writeframes(np.clip(mix,-32768,32767).astype('<i2').tobytes())
    encoders=subprocess.run([sys.argv[1],'-hide_banner','-encoders'],capture_output=True,text=True,check=True).stdout
    encoder='libx264' if 'libx264' in encoders else 'h264_mf'
    subprocess.run([sys.argv[1],'-hide_banner','-loglevel','error','-i',str(silent),'-i',str(audio_path),'-c:v',encoder,'-pix_fmt','yuv420p','-c:a','aac','-b:a','128k','-movflags','+faststart','-y',str(root/'motion-preview.mp4')],check=True)
