"""Back up authored project files before independent staging. Never copy Library or modify the original AmongUs project."""
import pathlib,zipfile,hashlib,json,shutil,datetime
ROOT=pathlib.Path(__file__).resolve().parents[1]
WORK=ROOT.parent/'.depot-work'
WORK.mkdir(exist_ok=True)
lock=WORK/'active.json'
if lock.exists():raise RuntimeError('Depot staging already exists. Review active.json before proceeding.')
stamp=datetime.datetime.now().strftime('%Y%m%d-%H%M%S')
backup=ROOT.parent/f'ChitoseBusMap-before-Depot-{stamp}.zip'
files=[p for p in ROOT.rglob('*') if p.is_file() and not set(p.relative_to(ROOT).parts)&{'Library','Temp','Logs','UserSettings','Backups','.deps','.git'}]
manifest={str(p.relative_to(ROOT)).replace('\\','/'):hashlib.sha256(p.read_bytes()).hexdigest() for p in files}
with zipfile.ZipFile(backup,'w',zipfile.ZIP_DEFLATED) as z:
    for p in files:z.write(p,p.relative_to(ROOT))
source=pathlib.Path(r'C:/Users/UNIyu/Documents/大学/ゲームプログラミング及び演習/UnityProjects/AmongUsRecreation/Assets/SkeldPrototype/Scripts')
original={str(p.relative_to(source)).replace('\\','/'):hashlib.sha256(p.read_bytes()).hexdigest() for p in source.rglob('*.cs')}
lock.write_text(json.dumps(dict(backup=str(backup),project=str(ROOT),sourceScripts=str(source),sourceHashes=original,hashes=manifest),ensure_ascii=False,indent=2),encoding='utf-8')
stage=WORK/'UnityCheck';stage.mkdir()
for name in ['Assets','Packages','ProjectSettings']:shutil.copytree(ROOT/name,stage/name)
print(json.dumps(dict(backup=str(backup),staging=str(stage),files=len(files),sourceScripts=len(original)),ensure_ascii=True))
