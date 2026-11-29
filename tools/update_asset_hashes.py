"""Update asset integrity records after an intentional resource change."""
from pathlib import Path
import hashlib,json
assets=Path(__file__).resolve().parents[1]/'assets/reference'
# Git stores these as LF; make Windows working copies match before hashing.
for path in assets.iterdir():
    if path.suffix in ('.txt','.json'):
        path.write_bytes(path.read_bytes().replace(b'\r\n',b'\n'))
manifest={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(assets.iterdir()) if p.is_file() and p.name!='SHA256.json'}
(assets/'SHA256.json').write_bytes((json.dumps(manifest,indent=2)+'\n').encode('utf-8'))
print('Updated %d resource checksums using repository line endings.'%len(manifest))
