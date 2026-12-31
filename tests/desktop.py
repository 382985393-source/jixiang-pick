import ctypes as c,ctypes.wintypes as w, sys,subprocess,uuid
from pathlib import Path
class Startup(c.Structure):
    _fields_=[('cb',w.DWORD),('reserved',w.LPWSTR),('desk',w.LPWSTR),('title',w.LPWSTR),('n',w.DWORD*8),('show',w.WORD),('zero',w.WORD),('rest',w.LPVOID),('h',w.HANDLE*3)]
class Process(c.Structure):
    _fields_=[('proc',w.HANDLE),('thread',w.HANDLE),('pid',w.DWORD),('tid',w.DWORD)]
u,k=c.WinDLL('user32',use_last_error=True),c.WinDLL('kernel32',use_last_error=True)
u.CreateDesktopW.restype=w.HANDLE
def run(lang,exe):
    name="UiTest"+uuid.uuid4().hex
    desk=u.CreateDesktopW(name,None,None,0,0x1ff,None)
    if not desk:raise c.WinError(c.get_last_error())
    si=Startup(cb=c.sizeof(Startup),desk=name)
    pi=Process()
    out=Path('qa/evidence')/(sys.argv[1]+'-'+lang+'.log')
    cmd=c.create_unicode_buffer(subprocess.list2cmdline([str(Path('qa/AuditUI.exe').resolve()),str(Path(sys.argv[3] if len(sys.argv)>3 else 'delivery')/exe),sys.argv[2],name,str(out)]))
    try:
        if not k.CreateProcessW(None,cmd,None,None,False,0x08000000,None,None,c.byref(si),c.byref(pi)):raise c.WinError(c.get_last_error())
        handle=w.HANDLE(pi.proc)
        if k.WaitForSingleObject(handle,82000)!=0:k.TerminateProcess(handle,5);k.WaitForSingleObject(handle,2500)
        code=w.DWORD()
        k.GetExitCodeProcess(handle,c.byref(code))
        s=out.read_text(encoding='utf8') if out.exists() else 'Desktop did not initialize'
        out.write_text(s+'\nExit '+str(code.value),encoding='utf8')
        print(lang,code.value,s[:520],s[-315:],flush=True)
        return code.value
    finally:
        for h in [pi.proc,pi.thread]:
            if h:k.CloseHandle(w.HANDLE(h))
        u.CloseDesktop(w.HANDLE(desk))
if __name__=='__main__':sys.exit(run('ZH','即象小挑.exe') | run('EN','JiXiangPick.exe'))
