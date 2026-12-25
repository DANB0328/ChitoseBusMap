"""Install tested additive depot assets; refuse concurrent edits to files this installer must change."""
import pathlib,json,hashlib,shutil,re,datetime
ROOT=pathlib.Path(__file__).resolve().parents[1];WORK=ROOT.parent/'.depot-work';STAGE=WORK/'UnityCheck'
state=json.loads((WORK/'active.json').read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
for name in ['Packages/manifest.json','ProjectSettings/EditorBuildSettings.asset']:
    if sha(ROOT/name)!=state['hashes'][name]:raise RuntimeError('Concurrent changes: '+name)
destination=ROOT/'Assets/ChitoseDepot'
if destination.exists():raise RuntimeError('Depot assets already exist; refusing overwrite')
for name in ['Tests/depot-play-verification.txt','Tests/depot-editor-verification.txt']:
    if not (STAGE/name).read_text(encoding='utf-8').startswith('PASS'):raise RuntimeError('Verification incomplete: '+name)
if 'CHITOSE_DEPOT_PLAY_TESTS_OK' not in (STAGE/'unity-depot-play.log').read_text(encoding='utf-8'):raise RuntimeError('Play test incomplete')
shutil.copytree(STAGE/'Assets/ChitoseDepot',destination)
shutil.copy2(STAGE/'Assets/ChitoseDepot.meta',ROOT/'Assets/ChitoseDepot.meta')
manifest=ROOT/'Packages/manifest.json';data=json.loads(manifest.read_text(encoding='utf-8-sig'));data['dependencies']['com.unity.modules.physics2d']='1.0.0';manifest.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
lock=ROOT/'Packages/packages-lock.json'
if lock.exists():
    current=json.loads(lock.read_text(encoding='utf-8-sig'));staged=json.loads((STAGE/'Packages/packages-lock.json').read_text(encoding='utf-8-sig'))
    current['dependencies']['com.unity.modules.physics2d']=staged['dependencies']['com.unity.modules.physics2d'];lock.write_text(json.dumps(current,indent=2)+'\n',encoding='utf-8')
settings=ROOT/'ProjectSettings/EditorBuildSettings.asset';text=settings.read_text(encoding='utf-8-sig');guid=re.search(r'^guid: (\w+)',(destination/'Scenes/Depot.unity.meta').read_text(),re.M)[1]
entry=f'  - enabled: 1\n    path: Assets/ChitoseDepot/Scenes/Depot.unity\n    guid: {guid}\n'
if 'Assets/ChitoseDepot/Scenes/Depot.unity' not in text:
    if '  m_Scenes:\n' not in text:raise RuntimeError('Unsupported Build Settings layout')
    text=text.replace('  m_Scenes:\n','  m_Scenes:\n'+entry,1)
settings.write_text(text,encoding='utf-8')
for p in (STAGE/'Tests').glob('depot-*'):shutil.copy2(p,ROOT/'Tests'/p.name)
for p in (STAGE/'Screenshots').glob('0[6-9]-depot-*.png'):shutil.copy2(p,ROOT/'Screenshots'/p.name)
for name in ['unity-depot-build.log','unity-depot-play.log']:shutil.copy2(STAGE/name,ROOT/name)
source=pathlib.Path(state['sourceScripts']);changed_source=[n for n,h in state['sourceHashes'].items() if sha(source/n)!=h]
protected=[n for n in state['hashes'] if n.startswith(('Assets/ChitoseMap/','Data/')) or n.startswith('ProjectSettings/') and n!='ProjectSettings/EditorBuildSettings.asset']
changed_protected=[n for n in protected if not (ROOT/n).exists() or sha(ROOT/n)!=state['hashes'][n]]
reused={}
for name in ['CrewmateMotor.cs','CameraFollow2D.cs']:
    reused[name]=(source/'Player'/name).read_text(encoding='utf-8-sig').replace('namespace SkeldPrototype','namespace ChitoseDepot.Reused')==(destination/'Scripts/Reused'/name).read_text(encoding='utf-8-sig')
report=dict(result='PASS' if not changed_source and not changed_protected and all(reused.values()) else 'FAIL',installed_utc=datetime.datetime.now(datetime.timezone.utc).isoformat(),backup=state['backup'],protectedFiles=len(protected),changedProtectedFiles=changed_protected,originalAmongUsScriptsChecked=len(state['sourceHashes']),changedOriginalScripts=changed_source,reusedMethodBodiesUnchanged=reused,newAssetFiles=sum(1 for p in destination.rglob('*') if p.is_file()))
(ROOT/'Tests/depot-install-verification.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(report,ensure_ascii=True,indent=2))
if report['result']!='PASS':raise RuntimeError('Post-install preservation check failed')
