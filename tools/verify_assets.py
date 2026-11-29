"""Validate bundled build assets without needing private source recordings."""
from pathlib import Path
import hashlib,json,wave
from PIL import Image
root=Path(__file__).resolve().parents[1];assets=root/'assets/reference'
manifest=json.loads((assets/'SHA256.json').read_text('utf-8'))
for name,expected in manifest.items():
    assert hashlib.sha256((assets/name).read_bytes()).hexdigest()==expected, name+' hash mismatch'
meta=json.loads((assets/'provenance.json').read_text('utf-8'))
for name in meta['sequences']:
    w,h,cols,count,fps=map(int,(assets/(name+'.txt')).read_text().split())
    with Image.open(assets/(name+'.png')) as im:
        assert im.mode=='RGBA' and im.width>=w*cols and im.height>=h*((count+cols-1)//cols),name
        assert 1<=fps<=120 and count>0,name
        for i in range(count):
            alpha=im.crop((i%cols*w,i//cols*h,i%cols*w+w,i//cols*h+h)).getchannel('A')
            assert alpha.getextrema()==(0,255),(name,i,'invalid alpha')
for name in meta['audio']:
    with wave.open(str(assets/(name+'.wav')),'rb') as audio:
        assert audio.getnchannels()==1 and audio.getsampwidth()==2 and audio.getframerate()==44100,name
        assert audio.getnframes()>0,name
print('Verified %d bundled files, %d animation states and %d audio cues.'%(len(manifest),len(meta['sequences']),len(meta['audio'])))
