"""Lossless PCM cuts from the user's clip; no speech generation or pitch changes."""
import sys, subprocess, wave, json
import numpy as np
from pathlib import Path
root=Path(__file__).resolve().parents[1]
source=Path(sys.argv[1]); ffmpeg=sys.argv[2]
pcm=root/'reference-analysis'/'original.wav'
subprocess.run([ffmpeg,'-hide_banner','-loglevel','error','-i',str(source),'-vn','-ac','1','-ar','44100','-y',str(pcm)],check=True)
out=root/'assets'/'reference'
cuts={'ask':(5.95,7.30),'eat':(8.80,9.15),'chew':(9.00,10.00),'burp':(10.00,11.55),'laugh':(2.30,5.02),'steps':(.90,1.70)}
gains={'chew':8.0,'steps':3.0}
with wave.open(str(pcm),'rb') as audio:
    params=audio.getparams()
    for cue,(start,end) in cuts.items():
        audio.setpos(round(start*params.framerate))
        frames=audio.readframes(round((end-start)*params.framerate))
        if cue in gains:
            frames=np.clip(np.frombuffer(frames,dtype='<i2').astype(np.float64)*gains[cue],-32768,32767).astype('<i2').tobytes()
        with wave.open(str(out/(cue+'.wav')),'wb') as target:
            target.setparams(params);target.writeframes(frames)
        print(cue,len(frames)/(params.framerate*params.sampwidth),flush=True)
provenance=json.loads((out/'provenance.json').read_text('utf-8'))
provenance['audio']={k:{'source_in':v[0],'source_out':v[1],'gain':gains.get(k,1.0),'processing':'Source PCM crop, original pitch and speed; fixed gain where stated'} for k,v in cuts.items()}
(out/'provenance.json').write_text(json.dumps(provenance,indent=2),encoding='utf-8')
