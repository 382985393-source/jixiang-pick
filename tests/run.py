from pathlib import Path
import os, subprocess as sp, sys
base=Path(__file__).resolve().parents[1]
os.chdir(base)
stage,folder=sys.argv[1:3]
env=dict(os.environ,JIXIANG_TEST_DETAILS="1",JIXIANG_ACCEPTANCE="0")
ok=True
for lang,name in [('ZH','即象小挑.exe'),('EN','JiXiangPick.exe')]:
    exe=base/folder/(f'App-{lang}.exe' if 'original' in folder else name)
    def call(*args,data=None):
        return sp.run([exe,*args],capture_output=True,input=data,env=env,timeout=50,creationflags=sp.CREATE_NO_WINDOW)
    result=call('--self-test')
    out=result.stdout+result.stderr
    for encoding in ['utf8','gb18030','mbcs']:
        try:out=out.decode(encoding);break
        except UnicodeDecodeError:pass
    if type(out)==bytes:out=out.decode('utf8','replace')
    print(stage,lang,result.returncode,len(out),out[-245:])
    Path('qa/evidence/'+stage+'-'+lang+'.txt').write_text(out+'\nExit '+str(result.returncode),encoding='utf8')
    ok &= result.returncode==0 and len(out)>100
sys.exit(0 if ok else 1)
