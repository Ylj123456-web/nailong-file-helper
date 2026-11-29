"""Package a built release with source allowlists and SHA-256 download checksums."""
from pathlib import Path
import hashlib,re,shutil,zipfile
root=Path(__file__).resolve().parents[1]
version='.'.join(re.search(r'AssemblyVersion\("([\d.]+)"\)',(root/'src/Version.cs').read_text(encoding='utf-8-sig')).group(1).split('.')[:3])
prefix='Nailong-File-Helper-'+version
release=root/'release';release.mkdir(exist_ok=True)
app=root/'dist/DragonFileHelper.exe';setup=root/'dist/DragonFileHelper-Setup.exe'
assert app.is_file() and setup.is_file(),'Run build.ps1 first'
shutil.copyfile(setup,release/(prefix+'-Setup.exe'))
folders={'src','assets','tools','tests','docs','.github'}
files={'README.md','LICENSE','CHANGELOG.md','CONTRIBUTING.md','requirements-dev.txt','build.ps1','test.ps1','install-local.ps1','.gitignore','.gitattributes'}
def public_files():
    for path in sorted(root.rglob('*')):
        if not path.is_file():continue
        rel=path.relative_to(root)
        if rel.parts[0] not in folders and str(rel) not in files:continue
        if any(p in ('__pycache__','vendor') for p in rel.parts):continue
        if path.suffix in ('.pyc','.exe','.zip','.lnk'):continue
        yield path,rel
with zipfile.ZipFile(release/(prefix+'-Source.zip'),'w',zipfile.ZIP_DEFLATED,compresslevel=6) as archive:
    for path,rel in public_files():archive.write(path,str(Path('nailong-file-helper-'+version)/rel))
with zipfile.ZipFile(release/(prefix+'-Windows.zip'),'w',zipfile.ZIP_DEFLATED,compresslevel=6) as archive:
    archive.write(app,app.name)
    for name in ('README.md','LICENSE','CHANGELOG.md'):archive.write(root/name,name)
    archive.write(root/'assets/NOTICE.md','assets/NOTICE.md')
    for path in (root/'docs').rglob('*'):
        if path.is_file():archive.write(path,str(path.relative_to(root)))
artifacts=sorted(release.glob(prefix+'*'))
if (release/'demo.mp4').exists():artifacts.append(release/'demo.mp4')
(release/'SHA256SUMS.txt').write_text(''.join(hashlib.sha256(p.read_bytes()).hexdigest()+'  '+p.name+'\n' for p in artifacts),encoding='utf-8')
for path in artifacts+[release/'SHA256SUMS.txt']:print(path.name,path.stat().st_size)
