import sys,cv2
from PIL import Image,ImageDraw
c=cv2.VideoCapture(sys.argv[1])
ts=[5.5,5.9,6.3,6.7,7.1,7.5,7.9,8.3]
o=Image.new('RGB',(1440,1280))
for i,t in enumerate(ts):
    c.set(cv2.CAP_PROP_POS_MSEC,t*1000)
    ok,b=c.read()
    im=Image.fromarray(cv2.cvtColor(b,cv2.COLOR_BGR2RGB)).resize((360,640))
    o.paste(im,((i%4)*360,(i//4)*640))
    ImageDraw.Draw(o).text(((i%4)*360+5,(i//4)*640+5),str(t),fill='red')
o.save('reference-analysis/ask-timing.jpg')
