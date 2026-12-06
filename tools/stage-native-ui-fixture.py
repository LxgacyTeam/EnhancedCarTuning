"""Stage just the native garage prefab's asset dependencies for the Unity checks."""
from pathlib import Path
import json,re,shutil,sys
root=Path(__file__).resolve().parents[1]
source=Path(sys.argv[1]) if len(sys.argv)>1 else Path('C:/Users/yapastornapas/Documents/UnityProject/Assets')
target=root/'PlateVerificationProject/Assets/NativeFixture'
assets={}
scripts={}
for meta in source.rglob('*.meta'):
    match=re.search(r'^guid: (\w+)',meta.read_text(errors='replace'),re.M)
    if match:
        path=meta.with_suffix('');assets[match[1]]=path
        if path.suffix=='.cs':scripts[match[1]]=path.stem
seen=set()
def stage(path):
    if path in seen or not path.is_file():return
    seen.add(path)
    if path.suffix in ('.cs','.dll'):return
    dest=target/path.relative_to(source);dest.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(path,dest)
    meta=Path(str(path)+'.meta')
    if meta.is_file():shutil.copy2(meta,str(dest)+'.meta')
    if path.suffix in ('.prefab','.mat','.asset','.controller'):
        for guid in re.findall(r'guid: (\w+)',path.read_text(errors='replace')):
            if guid in assets:stage(assets[guid])
stage(source/'GameObject/CarGarageUI.prefab')
(target/'scripts.json').write_text(json.dumps(scripts),encoding='utf-8')
print('Staged',len(seen),'native UI dependencies')
