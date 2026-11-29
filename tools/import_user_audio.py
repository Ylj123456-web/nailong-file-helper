"""Import six user-selected recordings in attachment order; no synthesis."""
from pathlib import Path
import hashlib,json,subprocess,sys,wave
import numpy as np
root=Path(__file__).resolve().parents[1]
source=Path(sys.argv[1]); ffmpeg=sys.argv[2]
out=root/'assets/reference'; archive=root/'asset-sources/user-audio';archive.mkdir(parents=True,exist_ok=True)
mapping={'laugh':'11月30日(4).mp3','burp_added':'11月30日(5).mp3','return':'11月30日(1).mp3','depart':'11月30日(2).mp3','ask':'11月30日.mp3','steps':'11月30日(6).mp3'}
meta=json.loads((out/'provenance.json').read_text('utf-8'))
def read(path):
    with wave.open(str(path),'rb') as w:return np.frombuffer(w.readframes(w.getnframes()),dtype='<i2').copy()
def write(path,data):
    with wave.open(str(path),'wb') as w:w.setparams((1,2,44100,0,'NONE','not compressed'));w.writeframes(np.clip(data,-32768,32767).astype('<i2').tobytes())
for cue,name in mapping.items():
    target=archive/(cue+'.wav')
    subprocess.run([ffmpeg,'-hide_banner','-loglevel','error','-i',str(source/name),'-vn','-ac','1','-ar','44100','-y',str(target)],check=True)
    data=read(target);duration=len(data)/44100
    if cue=='burp_added':
        # Keep the entire existing burp-period soundtrack and add the new burp.
        original=archive/'burp-original.wav'
        if not original.exists():original.write_bytes((out/'burp.wav').read_bytes())
        base=read(original);mixed=np.zeros(max(len(base),len(data)),np.float64)
        mixed[:len(base)]+=base.astype(float);mixed[:len(data)]+=data.astype(float)
        peak=np.max(np.abs(mixed));gain=min(1,32000/max(1,peak));mixed*=gain
        write(out/'burp.wav',mixed);cue='burp';duration=len(mixed)/44100
        processing='Existing burp-period chewing soundtrack plus user burp at offset 0; common gain %.6f'%gain
    else:write(out/(cue+'.wav'),data);processing='Decoded full MP3 to mono 44100Hz PCM; original pitch and speed'
    pcm=read(out/(cue+'.wav'))
    meta['audio'][cue]={'source_file':name,'source_sha256':hashlib.sha256((source/name).read_bytes()).hexdigest(),'duration':duration,'pcm_sha256':hashlib.sha256(pcm.tobytes()).hexdigest(),'processing':processing}
    (out/(cue+'-duration.txt')).write_text(str(round(duration*1000)))
    print(cue,name,'%.3fs'%duration,processing,flush=True)
(out/'provenance.json').write_text(json.dumps(meta,indent=2,ensure_ascii=False),encoding='utf-8')
