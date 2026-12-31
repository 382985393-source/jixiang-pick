from pathlib import Path
import subprocess as sp, sys
root=Path(__file__).resolve().parents[1]
folder=Path(sys.argv[1]) if len(sys.argv)>1 else Path('delivery')
work=root/'qa'/'fixtures'
work.mkdir(parents=True,exist_ok=True)
(work/'page.html').write_text("<link rel='stylesheet' href='a.css'><textarea>Test</textarea>",encoding='utf8')
(work/'a.css').write_text("textarea{color:#aaa;background:white}",encoding='utf8')
for exe in ['即象小挑.exe','JiXiangPick.exe']:
    def check(code,args,data=None):
        r=sp.run([root/folder/exe,*args],cwd=work,timeout=15,capture_output=True,input=data,creationflags=sp.CREATE_NO_WINDOW)
        assert code==r.returncode and r.stdout and not r.stderr,(code,args,r.returncode,r.stderr[:20])
        print(exe,' '.join(args),r.returncode)
        return r.stdout
    assert b'2.1.1' in check(0,['--help'])
    report=check(1,['--check','page.html','a.css'])
    brief=check(1,['--assistant','--check','page.html','a.css'])
    assert b'CONTRAST' in report and b'CONTRAST' in brief and b'#aaa' not in brief and b'2.32:1' in report and b'2.32:1' not in brief
    check(0,['--stdin'],b"<style>p{overflow:hidden;height:8px;min-height:100px}</style><p>A</p>")
    check(1,['--stdin'],b"p{color:#aaa;background:#fff}")
    check(2,['--stdin'],b" ")
    check(2,['--stdin'],b"x"*200001)
    check(2,['--check','absent.html'])
