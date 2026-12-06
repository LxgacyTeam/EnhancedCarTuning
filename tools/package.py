"""Package the built Windows plugin and the complete source checkout."""
from pathlib import Path
import subprocess,zipfile,hashlib,json,shutil,xml.etree.ElementTree as ET

root=Path(__file__).resolve().parents[1]
version=ET.parse(root/'src/EnhancedCarTuning/EnhancedCarTuning.csproj').findtext('.//Version')
output=root.parent/'output'/'EnhancedCarTuning'
output.mkdir(parents=True,exist_ok=True)
dist=root/'dist'
if not (dist/'BepInEx/plugins/EnhancedCarTuning/EnhancedCarTuning.dll').is_file():
    raise SystemExit('Run Build-Plates.ps1 first.')
checks=root/'verification/checks.txt'
if checks.is_file():
    count=len(checks.read_text(encoding='utf-8-sig').splitlines())
    log=root/'PlateVerificationProject/verification.log'
    if (root/'verification/failure.txt').exists() or f'ECT_PLATE_TESTS_OK checks={count}' not in log.read_text(encoding='utf-8-sig',errors='replace'):
        raise SystemExit('The latest Unity verification did not finish successfully.')
    report=(f'EnhancedCarTuning {version} — проверка сборки\n'
            f'Unity 2019.1.8f1, игровые DLL MadOut2 9.4. Пройдено проверок: {count}.\n'
            'Проверки выполнялись в отдельном Unity-проекте с предоставленным prefab гаража.\n'
            'Игровые DLL для тестов копировались и переименовывались; установленная игра не изменялась.\n'
            'Ручная проверка в запущенной игре, сетевая сессия и визуальная проверка всех моделей не выполнялись.\n\n'
            +checks.read_text(encoding='utf-8-sig'))
    (dist/'VERIFICATION.txt').write_text(report,encoding='utf-8-sig')
    (dist/'previews').mkdir(exist_ok=True)
    for name in ('plate-front.png','native-plates-ui.png','native-flags-ui.png'):
        shutil.copy2(root/'verification'/name,dist/'previews'/name)
install=output/f'EnhancedCarTuning-{version}-Windows.zip'
with zipfile.ZipFile(install,'w',zipfile.ZIP_DEFLATED,compresslevel=9) as archive:
    for path in sorted(dist.rglob('*')):
        if path.is_file():archive.write(path,path.relative_to(dist))
files=subprocess.check_output(['git','-C',str(root),'ls-files','-co','--exclude-standard','-z']).decode('utf-8').split('\0')
source=output/f'EnhancedCarTuning-{version}-source.zip'
with zipfile.ZipFile(source,'w',zipfile.ZIP_DEFLATED,compresslevel=6) as archive:
    for name in sorted(set(files)):
        path=root/name
        if name and path.is_file():archive.write(path,'EnhancedCarTuning/'+name)
report={path.name:{'bytes':path.stat().st_size,'sha256':hashlib.sha256(path.read_bytes()).hexdigest()} for path in (install,source)}
(output/'SHA256.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report,indent=2))
