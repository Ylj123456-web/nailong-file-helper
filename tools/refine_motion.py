"""Conservative source-pixel cleanup and offline optical-flow in-between frames."""
from pathlib import Path
import json,shutil
import cv2,numpy as np
from PIL import Image
root=Path(__file__).resolve().parents[1];out=root/'assets/reference'
backup=root/'asset-sources/pre-1.6-sprites';backup.mkdir(parents=True,exist_ok=True)
meta=json.loads((out/'provenance.json').read_text('utf-8'))
for mood in meta['sequences']:
    for suffix in ('.png','.txt'):
        if not (backup/(mood+suffix)).exists():shutil.copyfile(out/(mood+suffix),backup/(mood+suffix))
    w,h,cols,count,fps=map(int,(backup/(mood+'.txt')).read_text().split())
    atlas=np.array(Image.open(backup/(mood+'.png')).convert('RGBA'));cells=[]
    for i in range(count):
        cell=atlas[i//cols*h:(i//cols+1)*h,i%cols*w:(i%cols+1)*w].copy()
        rgb=cell[:,:,:3];clean=cv2.bilateralFilter(rgb,5,12,3)
        sharp=np.clip(clean.astype(float)+.28*(clean.astype(float)-cv2.GaussianBlur(clean,(0,0),.8).astype(float)),0,255).astype(np.uint8)
        # Never sharpen or expand the transparent silhouette.
        cell[:,:,:3]=np.where((cell[:,:,3]>245)[:,:,None],sharp,rgb)
        cells.append(cell)
    refined=[]
    if mood in ('run','walk'):
        # The supplied run excerpt ends in a crouch, unlike its upright first
        # frame. Play source poses forward then backward instead of morphing
        # unrelated silhouettes across the seam (which creates a double head).
        if mood=='run':cells=cells+cells[-2:0:-1]
        cycle_count=len(cells)
        gx,gy=np.meshgrid(np.arange(w,dtype=np.float32),np.arange(h,dtype=np.float32))
        for i,a in enumerate(cells):
            b=cells[(i+1)%cycle_count]
            gray_a=cv2.cvtColor(a[:,:,:3],cv2.COLOR_RGB2GRAY);gray_b=cv2.cvtColor(b[:,:,:3],cv2.COLOR_RGB2GRAY)
            forward=cv2.calcOpticalFlowFarneback(gray_a,gray_b,None,.5,3,19,4,7,1.5,0)
            backward=cv2.calcOpticalFlowFarneback(gray_b,gray_a,None,.5,3,19,4,7,1.5,0)
            def premult(cell):
                p=cell.astype(np.float32);p[:,:,:3]*=p[:,:,3:4]/255;return p
            pa,pb=premult(a),premult(b)
            for part in range(3):
                if part==0:refined.append(a);continue
                t=part/3
                wa=cv2.remap(pa,gx-t*forward[:,:,0],gy-t*forward[:,:,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
                wb=cv2.remap(pb,gx-(1-t)*backward[:,:,0],gy-(1-t)*backward[:,:,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
                mixed=(1-t)*wa+t*wb;alpha=mixed[:,:,3:4]
                mixed[:,:,:3]=np.divide(mixed[:,:,:3]*255,np.maximum(alpha,1))
                mixed[alpha[:,:,0]<2]=0
                mixed[[0,-1],:]=0;mixed[:,[0,-1]]=0
                refined.append(np.clip(mixed,0,255).astype(np.uint8))
        fps*=3
    else:refined=cells
    target=Image.new('RGBA',(w*cols,h*((len(refined)+cols-1)//cols)))
    for i,cell in enumerate(refined):target.paste(Image.fromarray(cell),(i%cols*w,i//cols*h))
    target.save(out/(mood+'.png'));(out/(mood+'.txt')).write_text('%d %d %d %d %d'%(w,h,cols,len(refined),fps))
    meta['sequences'][mood]['display_processing']='Mild interior bilateral cleanup and unsharp mask; alpha unchanged'
    if mood in ('run','walk'):meta['sequences'][mood]['interpolation']='Bidirectional optical-flow intermediate frames; run uses forward/reverse source-pose cycle to avoid mismatched endpoint silhouettes'
    meta['sequences'][mood]['count']=len(refined);meta['sequences'][mood]['fps']=fps
    print(mood,len(refined),fps,flush=True)
(out/'provenance.json').write_text(json.dumps(meta,indent=2,ensure_ascii=False),encoding='utf-8')
