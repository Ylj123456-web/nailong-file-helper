"""Retime the actual filmed burp, with derived flow frames and light breath/recoil."""
from pathlib import Path
import json,math,shutil
import cv2,numpy as np
from PIL import Image
root=Path(__file__).resolve().parents[1];out=root/'assets/reference'
backup=root/'asset-sources/burp-source';backup.mkdir(parents=True,exist_ok=True)
for ext in ('.png','.txt'):
    if not (backup/('burp'+ext)).exists():shutil.copyfile(out/('burp'+ext),backup/('burp'+ext))
w,h,cols,count,rate=map(int,(backup/'burp.txt').read_text().split())
atlas=np.array(Image.open(backup/'burp.png').convert('RGBA'))
cells=[atlas[i//cols*h:(i//cols+1)*h,i%cols*w:(i%cols+1)*w].copy() for i in range(count)]
duration=int((out/'burp-duration.txt').read_text())/1000
fps=60;total=math.ceil(duration*fps)
# Match the visible open-mouth source frame (~12.50s) to the new recording's
# main energy burst (~2.45s). Keep the actual anticipation and recovery poses.
dest=np.array([0,.50,1.50,2.28,2.45,2.72,duration])
src=np.array([0,.32,.70,1.12,1.20,1.48,(count-1)/rate])
gx,gy=np.meshgrid(np.arange(w,dtype=np.float32),np.arange(h,dtype=np.float32))
flow_cache={}
def premult(cell):
    p=cell.astype(np.float32);p[:,:,:3]*=p[:,:,3:4]/255;return p
def interpolate(index,t):
    a=cells[index];b=cells[min(count-1,index+1)]
    if index not in flow_cache:
        ga=cv2.cvtColor(a[:,:,:3],cv2.COLOR_RGB2GRAY);gb=cv2.cvtColor(b[:,:,:3],cv2.COLOR_RGB2GRAY)
        forward=cv2.calcOpticalFlowFarneback(ga,gb,None,.5,3,19,4,7,1.5,0)
        backward=cv2.calcOpticalFlowFarneback(gb,ga,None,.5,3,19,4,7,1.5,0)
        flow_cache[index]=(forward,backward)
    forward,backward=flow_cache[index]
    wa=cv2.remap(premult(a),gx-t*forward[:,:,0],gy-t*forward[:,:,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
    wb=cv2.remap(premult(b),gx-(1-t)*backward[:,:,0],gy-(1-t)*backward[:,:,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
    return (1-t)*wa+t*wb
frames=[]
for i in range(total):
    time=i/fps;position=float(np.interp(time,dest,src))*rate
    index=min(count-2,int(position));blend=min(1,position-index)
    pixels=interpolate(index,blend)
    # Feet remain anchored. This small derived breathing motion fills the
    # anticipation and recovery without freezing a single frame under audio.
    breath=math.sin(time*2*math.pi/1.4)*.0035*h
    recoil=sum(math.exp(-((time-peak)/.10)**2) for peak in (1.60,2.45))
    upper=np.clip((h*.90-gy)/(h*.65),0,1)
    belly=np.exp(-((gx-w*.50)/(w*.30))**2-((gy-h*.58)/(h*.23))**2)
    mx=gx-(gx-w*.5)*belly*(.005*math.sin(time*2*math.pi/1.4)+.012*recoil)
    my=gy+(breath+.008*h*recoil)*upper
    pixels=cv2.remap(pixels,mx,my,cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
    alpha=pixels[:,:,3:4];pixels[:,:,:3]=pixels[:,:,:3]*255/np.maximum(alpha,1)
    pixels[alpha[:,:,0]<2]=0;pixels[[0,-1],:]=0;pixels[:,[0,-1]]=0
    frames.append(Image.fromarray(np.rint(np.clip(pixels,0,255)).astype(np.uint8)))
sheet=Image.new('RGBA',(w*cols,h*math.ceil(total/cols)))
for i,frame in enumerate(frames):sheet.paste(frame,(i%cols*w,i//cols*h))
sheet.save(out/'burp.png');(out/'burp.txt').write_text('%d %d %d %d %d'%(w,h,cols,total,fps))
meta=json.loads((out/'provenance.json').read_text('utf-8'))
meta['sequences']['burp'].update({'count':total,'fps':fps,'derived_effect':'Actual filmed burp retimed with bidirectional optical flow; subtle source-pixel breath and recoil, feet anchored','time_mapping_seconds':list(zip(dest.tolist(),src.tolist()))})
(out/'provenance.json').write_text(json.dumps(meta,indent=2,ensure_ascii=False),encoding='utf-8')
preview=[]
for i in range(0,total,2):
    bg=Image.new('RGBA',(w,h),'#24383d');bg.alpha_composite(frames[i]);preview.append(bg.convert('RGB'))
preview[0].save(root/'burp-motion-preview.gif',save_all=True,append_images=preview[1:],duration=33,loop=0)
print('burp:',total,'frames,',fps,'fps,',total/fps,'seconds')
