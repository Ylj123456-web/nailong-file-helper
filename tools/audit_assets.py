import json, wave, hashlib
from pathlib import Path
from PIL import Image
import numpy as np

root=Path(__file__).resolve().parents[1]
assets=root/'assets'/'reference'
meta=json.loads((assets/'provenance.json').read_text('utf-8'))
checks=[]
for mood in meta['sequences']:
    w,h,cols,count,fps=map(int,(assets/(mood+'.txt')).read_text().split())
    im=Image.open(assets/(mood+'.png')).convert('RGBA')
    for frame in range(count):
        alpha=np.asarray(im.crop((frame%cols*w,frame//cols*h,frame%cols*w+w,frame//cols*h+h)))[:,:,3]
        assert alpha.max()==255 and alpha.min()==0,(mood,frame,'invalid alpha')
        assert not any((alpha[0,:].any(),alpha[-1,:].any(),alpha[:,0].any(),alpha[:,-1].any())),(mood,frame,'clipped canvas edge')
    checks.append('%s: %d transparent frames at %dfps'%(mood,count,fps))
with wave.open(str(root/'reference-analysis'/'original.wav'),'rb') as original:
    params=original.getparams()
    for cue,timing in meta['audio'].items():
        if 'source_file' in timing:
            with wave.open(str(assets/(cue+'.wav')),'rb') as cut:
                actual=cut.readframes(cut.getnframes())
                assert cut.getframerate()==44100 and cut.getnchannels()==1 and cut.getsampwidth()==2
                assert hashlib.sha256(actual).hexdigest()==timing['pcm_sha256'],(cue,'imported PCM changed')
                assert abs(len(actual)/88200-timing['duration'])<.001
                checks.append('%s: user-supplied PCM hash verified, %.3fs'%(cue,timing['duration']))
            continue
        original.setpos(round(timing['source_in']*params.framerate))
        expected=original.readframes(round((timing['source_out']-timing['source_in'])*params.framerate))
        gain=timing.get('gain',1.0)
        if gain!=1:expected=np.clip(np.frombuffer(expected,dtype='<i2').astype(np.float64)*gain,-32768,32767).astype('<i2').tobytes()
        with wave.open(str(assets/(cue+'.wav')),'rb') as cut:
            actual=cut.readframes(cut.getnframes())
            assert actual==expected,(cue,'samples differ from source')
            rms=float(np.sqrt(np.mean(np.frombuffer(actual,dtype=np.int16).astype(float)**2)))
            assert rms>(500 if cue in ('ask','laugh') else 20),(cue,'unexpected silence or wrong voice in/out points')
            checks.append('%s: source PCM verified, gain %.1fx, %.2fs, RMS %.1f'%(cue,gain,len(actual)/2/params.framerate,rms))
print('\n'.join(checks))
(root/'reference-analysis'/'asset-audit.txt').write_text('\n'.join(checks),encoding='utf-8')
