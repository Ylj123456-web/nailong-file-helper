import sys
from pathlib import Path
from PIL import Image

root=Path(__file__).resolve().parents[1]/'assets'/'reference'
w,h,columns,count,fps=map(int,(root/'point.txt').read_text().split())
with Image.open(root/'point.png') as atlas:
    pose=atlas.crop((0,0,w,h)).convert('RGBA')
pose=pose.crop(pose.getbbox())
pose.thumbnail((240,240),Image.Resampling.LANCZOS)
im=Image.new('RGBA',(256,256))
im.alpha_composite(pose,((256-pose.width)//2,(256-pose.height)//2))
im.save(sys.argv[1],sizes=[(16,16),(32,32),(48,48),(128,128),(256,256)])
