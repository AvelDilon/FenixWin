"""Minimal user package. Development and verification files stay in the project."""
from pathlib import Path
import hashlib,json,zipfile
ROOT=Path(__file__).resolve().parent
files={
 "Fenix52.exe":ROOT/"dist-x64/Fenix52.exe",
 "Fenix52.config":ROOT/"Fenix52.config",
 "ftd2xx.dll":ROOT/"dist-x64/ftd2xx.dll",
 "drivers/CDM2123620_Setup.exe":ROOT/"dist-x64/drivers/CDM2123620_Setup.exe",
 "Fenix52.pdf":ROOT/"output/pdf/Fenix52.pdf",
}
payload={name:path.read_bytes() for name,path in files.items()}
assert "2.3.0.0".encode("utf-16le") in payload["Fenix52.exe"],"Build the current executable first"
assert json.loads((ROOT/"output/pdf/guide-build.json").read_text(encoding="utf-8"))["version"]=="2.3.0","Regenerate the guide first"
assert hashlib.sha256(payload["ftd2xx.dll"]).hexdigest()=="52260f7751fbc545573ca29e4c27bfe005a97a98e9a7e5c28b77735568d6c5d5"
notice=(ROOT/"resources/FTDI-notice.txt").read_bytes()
assert notice in payload["Fenix52.exe"], "Original FTDI notice must remain embedded in the executable"
assert (ROOT/"profiles/B5252S-92.json").read_bytes() in payload["Fenix52.exe"], "Exact maintained byte profile must remain embedded"
target=ROOT/"Fenix52-2.3.0-win10-x64.zip"
with zipfile.ZipFile(target,"w",compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
 for name,data in payload.items():z.writestr(name,data)
with zipfile.ZipFile(target) as z:
 assert z.testzip() is None and set(z.namelist())==set(files)
 for name,data in payload.items():assert z.read(name)==data
result=dict(file=target.name,size=target.stat().st_size,sha256=hashlib.sha256(target.read_bytes()).hexdigest(),
 files={name:dict(size=len(data),sha256=hashlib.sha256(data).hexdigest()) for name,data in payload.items()},verified=True)
out=ROOT/"verification/v230";out.mkdir(exist_ok=True)
(out/"package.json").write_text(json.dumps(result,indent=2),encoding="utf-8")
print(json.dumps(result))
