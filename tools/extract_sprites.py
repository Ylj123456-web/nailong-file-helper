"""Extract the supplied reference's actual character pixels; no generated artwork."""
from pathlib import Path
import sys, json, hashlib
import cv2
import numpy as np
from PIL import Image, ImageDraw

source = Path(sys.argv[1])
root = Path(__file__).resolve().parents[1]
out = root/'assets'/'reference'
out.mkdir(parents=True, exist_ok=True)
debug = root/'reference-analysis'
cap = cv2.VideoCapture(str(source))
fps = cap.get(cv2.CAP_PROP_FPS)

def isolate(t):
    cap.set(cv2.CAP_PROP_POS_MSEC, t*1000)
    ok, frame = cap.read()
    if not ok: raise RuntimeError('Cannot decode %.3f'%t)
    # Exclude the monitor's desktop icons and the filmed desk.
    if t < 5.6: roi=(60,440,380,900)
    elif t < 7.35: roi=(50,430,430,900)
    elif t < 8.35: roi=(440,450,720,900)
    elif t < 9.65: roi=(45,500,610,935)
    elif t < 15.85: roi=(45,480,390,935)
    elif t < 16.35: roi=(85,500,430,900)
    else: roi=(160,460,665,900)
    x0,y0,x1,y1=roi
    crop=frame[y0:y1,x0:x1].copy()
    hsv=cv2.cvtColor(crop,cv2.COLOR_BGR2HSV)
    yellow=cv2.inRange(hsv,np.array([8,70,40]),np.array([40,255,255]))
    yellow=cv2.morphologyEx(yellow,cv2.MORPH_CLOSE,np.ones((5,5),np.uint8))
    contours,_=cv2.findContours(yellow,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE)
    candidates=[c for c in contours if cv2.contourArea(c)>600]
    if not candidates: raise RuntimeError('Missing character at %.3f'%t)
    contour=max(candidates,key=cv2.contourArea)
    mask=np.zeros(yellow.shape,np.uint8)
    cv2.drawContours(mask,[contour],-1,255,cv2.FILLED)
    # Brown toes are darker and less saturated than the body. Include their
    # connected warm pixels without admitting the green desktop wallpaper.
    bx,by,bw,bh=cv2.boundingRect(contour)
    warm=cv2.inRange(hsv,np.array([0,30,20]),np.array([45,255,255]))
    foot_zone=np.zeros_like(mask)
    cv2.rectangle(foot_zone,(max(0,bx-20),int(by+bh*.65)),(min(mask.shape[1]-1,bx+bw+20),min(mask.shape[0]-1,by+bh+30)),255,-1)
    warm=cv2.bitwise_and(warm,foot_zone)
    joined=cv2.bitwise_or(mask,warm)
    joined=cv2.morphologyEx(joined,cv2.MORPH_CLOSE,np.ones((3,3),np.uint8))
    components,_=cv2.findContours(joined,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE)
    contour=max(components,key=cv2.contourArea)
    mask[:]=0
    cv2.drawContours(mask,[contour],-1,255,cv2.FILLED)
    # Refine the source silhouette; preserve the eyes, belly, mouth and hands.
    body_seed=mask.copy()
    hull=cv2.convexHull(contour)
    cv2.drawContours(mask,[hull],-1,255,cv2.FILLED)
    expanded=cv2.dilate(mask,np.ones((9,9),np.uint8))
    inner=body_seed
    gc=np.where(expanded>0,cv2.GC_PR_BGD,cv2.GC_BGD).astype(np.uint8)
    gc[mask>0]=cv2.GC_PR_FGD
    gc[inner>0]=cv2.GC_FGD
    bx,by,bw,bh=cv2.boundingRect(contour)
    belly=np.zeros_like(mask)
    cv2.ellipse(belly,(int(bx+bw*.5),int(by+bh*.58)),(int(bw*.4),int(bh*.24)),0,0,360,255,-1)
    pale=((hsv[:,:,0]<10)|(hsv[:,:,0]>170))&(hsv[:,:,2]>115)&(hsv[:,:,1]<170)&(mask>0)&(belly>0)
    gc[pale]=cv2.GC_FGD
    cv2.grabCut(crop,gc,None,np.zeros((1,65)),np.zeros((1,65)),2,cv2.GC_INIT_WITH_MASK)
    alpha=np.where((gc==cv2.GC_FGD)|(gc==cv2.GC_PR_FGD),255,0).astype(np.uint8)
    contours,_=cv2.findContours(alpha,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE)
    keep=np.zeros_like(alpha)
    cv2.drawContours(keep,[max(contours,key=cv2.contourArea)],-1,255,cv2.FILLED)
    # Keep small gaps connected to the silhouette, and remove isolated pixels.
    # Fully opaque internal pixels retain the light belly and dark eyes/hands.
    alpha=keep
    # The filmed swallow overlaps a pink taskbar label. Remove those pixels,
    # keeping only the character component; never bake the label into the pet.
    row=np.indices(alpha.shape)[0]
    alpha[(hsv[:,:,0]>100)&(hsv[:,:,1]>60)&(row>by+bh*.72)]=0
    alpha[(hsv[:,:,0]>45)&(hsv[:,:,0]<160)&(row>by+bh*.55)]=0
    n,labels,stats,_=cv2.connectedComponentsWithStats(alpha)
    if n>1:
        component=1+np.argmax(stats[1:,cv2.CC_STAT_AREA])
        alpha=np.where(labels==component,255,0).astype(np.uint8)
    ys,xs=np.where(alpha>0)
    x,y,w,h=cv2.boundingRect(np.column_stack((xs,ys)).astype(np.int32))
    rgba=cv2.cvtColor(crop,cv2.COLOR_BGR2RGBA)
    rgba[:,:,3]=alpha
    return Image.fromarray(rgba[y:y+h,x:x+w]), (x+x0,y+y0,w,h)

sequences={
    'idle': (1.80,1.95,20),
    'point': (5.50,5.85,20),
    'mouth': (13.65,13.95,20),
    'eat': (8.80,9.15,20),
    'laugh': (2.30,5.02,20),
    'oops': (1.80,1.95,20),
    'crouch': (15.40,15.75,20),
    'run': (15.85,16.10,20),
    'walk': (.90,1.70,20),
    'chew': (9.55,10.40,20),
    'burp': (11.30,13.45,30),
}
W,H=224,272
provenance={"source_file":source.name,"source_sha256":hashlib.sha256(source.read_bytes()).hexdigest(),"source_fps":fps,"artwork":"Actual filmed pixels extracted from user-supplied video; not official master assets or generated artwork.","cell_width":W,"cell_height":H,"columns":5,"sequences":{}}
selected=set(sys.argv[2:])
if selected and (out/'provenance.json').exists():
    previous=json.loads((out/'provenance.json').read_text('utf-8'))
    if previous['source_sha256']!=provenance['source_sha256']: raise RuntimeError('Source changed; regenerate all states')
    provenance=previous
for mood,(start,end,rate) in sequences.items():
    if selected and mood not in selected: continue
    frames=[]; boxes=[]
    times=np.arange(start,end,1/rate)
    for t in times:
        im,box=isolate(float(t)); frames.append(im);boxes.append(box)
    # One scale per clip keeps the original motion, rather than stretching each frame.
    scale=min(244/max(im.height for im in frames),(W-16)/max(im.width for im in frames))
    cells=[]
    for i,im in enumerate(frames):
        im=im.resize((round(im.width*scale),round(im.height*scale)),Image.Resampling.LANCZOS)
        cell=Image.new('RGBA',(W,H))
        cell.alpha_composite(im,((W-im.width)//2,H-10-im.height))
        if mood=='chew':
            # Requested cheek inflation is a local deformation of source pixels,
            # rather than a claim that the missing master animation was recovered.
            pixels=np.array(cell)
            gx,gy=np.meshgrid(np.arange(W,dtype=np.float32),np.arange(H,dtype=np.float32))
            map_x=gx.copy(); map_y=gy.copy()
            strength=.13+.12*np.sin(i/rate*np.pi*4)**2
            for cx in (W*.37,W*.61):
                cy=H*.22
                weight=np.exp(-((gx-cx)/(W*.10))**2-((gy-cy)/(H*.075))**2)
                map_x-=(gx-cx)*strength*weight;map_y-=(gy-cy)*strength*weight
            cell=Image.fromarray(cv2.remap(pixels,map_x,map_y,cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT))
        cells.append(np.array(cell))
    # The camera compression and binary frame masks used to make a crawling
    # outline. Motion-compensate neighbouring masks, trim contaminated outer
    # pixels, and feather the matte inward. Do not add an outline or drop shadow.
    refined=[]
    grid_x,grid_y=np.meshgrid(np.arange(W,dtype=np.float32),np.arange(H,dtype=np.float32))
    for i,cell in enumerate(cells):
        gray=cv2.cvtColor(cell[:,:,:3],cv2.COLOR_RGB2GRAY)
        alpha=cell[:,:,3].astype(np.float32)
        total=alpha*.6; weight=.6
        for j in (i-1,i+1):
            if j<0 or j>=len(cells): continue
            neighbour=cells[j]
            flow=cv2.calcOpticalFlowFarneback(gray,cv2.cvtColor(neighbour[:,:,:3],cv2.COLOR_RGB2GRAY),None,.5,3,15,3,5,1.2,0)
            warped=cv2.remap(neighbour[:,:,3].astype(np.float32),grid_x+flow[:,:,0],grid_y+flow[:,:,1],cv2.INTER_LINEAR,borderMode=cv2.BORDER_CONSTANT)
            total+=warped*.2;weight+=.2
        solid=((total/weight)>145).astype(np.uint8)
        distance=cv2.distanceTransform(solid,cv2.DIST_L2,5)
        soft=np.clip((distance-.8)/1.5,0,1)*255
        cell[:,:,3]=np.minimum(alpha,soft).astype(np.uint8)
        cell[cell[:,:,3]==0,:3]=0
        refined.append(Image.fromarray(cell))
    # Idle is a clean original pose. It must not loop compression/mask noise.
    if mood in ('idle','oops'): refined=refined[:1]; boxes=boxes[:1]
    atlas=Image.new('RGBA',(W*5,H*((len(refined)+4)//5)))
    previews=[]
    for i,cell in enumerate(refined):
        atlas.alpha_composite(cell,((i%5)*W,(i//5)*H))
        if i%max(1,len(refined)//8)==0:
            bg=Image.new('RGBA',(W,H),'#303e43'); bg.alpha_composite(cell)
            previews.append(bg.convert('RGB'))
    atlas.save(out/(mood+'.png'))
    (out/(mood+'.txt')).write_text('%d %d %d %d %d'%(W,H,5,len(refined),rate))
    sheet=Image.new('RGB',(W*len(previews),H),'#303e43')
    for i,im in enumerate(previews): sheet.paste(im,(i*W,0))
    sheet.save(debug/(mood+'-extracted.jpg'))
    provenance['sequences'][mood]={'source_in':start,'source_out':end,'fps':rate,'count':len(refined),'source_bounds':boxes,'matte_processing':'motion-compensated alpha stabilization; inward feather, no border','derived_effect':'local cheek inflation from source pixels' if mood=='chew' else None}
    print(mood,len(refined),flush=True)
(out/'provenance.json').write_text(json.dumps(provenance,indent=2),encoding='utf-8')
cap.release()
