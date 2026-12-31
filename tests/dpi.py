"""Start each real executable on an isolated desktop, measure its native window, and close only this test instance."""
from desktop import u,k,c,w,Process,Startup,Path,sys,uuid,subprocess
import time,json
u.GetWindowDpiAwarenessContext.restype=w.HANDLE
u.SetThreadDpiAwarenessContext.restype=w.HANDLE
u.MonitorFromWindow.restype=w.HANDLE
u.SetThreadDpiAwarenessContext(w.HANDLE(-4))
shcore=c.WinDLL('shcore')
callback=c.WINFUNCTYPE(w.BOOL,w.HWND,w.LPARAM)
def probe(lang,exe):
    name='DpiProbe'+uuid.uuid4().hex
    desk=u.CreateDesktopW(name,None,None,0,0x1ff,None)
    if not desk:raise c.WinError(c.get_last_error())
    si=Startup(cb=c.sizeof(Startup),desk=name)
    pi=Process()
    path=(Path(sys.argv[1])/exe).resolve(strict=True)
    cmd=c.create_unicode_buffer(subprocess.list2cmdline([str(path)]))
    windows=[]
    @callback
    def enum(h,l):
        pid=w.DWORD()
        u.GetWindowThreadProcessId(w.HWND(h),c.byref(pid))
        if pi.pid==pid.value and u.IsWindowVisible(w.HWND(h)):
            title=c.create_unicode_buffer(100)
            u.GetWindowTextW(w.HWND(h),title,100)
            if title.value.startswith(('即象小挑 ','Jixiang UI Review ')):windows.append(w.HWND(h))
        return 1
    try:
        if not k.CreateProcessW(None,cmd,None,None,False,0x08000000,None,str(path.parent),c.byref(si),c.byref(pi)):raise c.WinError(c.get_last_error())
        stop=time.monotonic()+10
        while not windows and time.monotonic()<stop:
            if k.WaitForSingleObject(w.HANDLE(pi.proc),50)==0:break
            u.EnumDesktopWindows(w.HANDLE(desk),enum,0)
        assert windows,lang+' no interactive form'
        time.sleep(.35)
        h=windows[0]
        ctx=w.HANDLE(u.GetWindowDpiAwarenessContext(h))
        dpi=u.GetDpiForWindow(h)
        mode=next((n for n in (-1,-2,-3,-4,-5) if u.AreDpiAwarenessContextsEqual(ctx,w.HANDLE(n))),0)
        rect=w.RECT();assert u.GetClientRect(h,c.byref(rect))
        monitor=w.HANDLE(u.MonitorFromWindow(h,2))
        x=w.UINT();y=w.UINT()
        assert shcore.GetDpiForMonitor(monitor,0,c.byref(x),c.byref(y))==0
        info=(w.DWORD*10)();info[0]=40
        assert u.GetMonitorInfoW(monitor,c.byref(info))
        r=w.RECT();assert u.GetWindowRect(h,c.byref(r))
        result=dict(language=lang,context=mode,window_dpi=dpi,monitor_dpi=x.value,client=[rect.right,rect.bottom],outer=[r.right-r.left,r.bottom-r.top],work=[info[7]-info[5],info[8]-info[6]])
        print(json.dumps(result),flush=True)
        return mode==-4 and dpi==x.value and all(v<=limit+2 for v,limit in zip(result['outer'],result['work'])) and rect.right>=min(880*dpi/96,result['work'][0]-48)
    finally:
        if pi.proc:
            if windows:u.PostMessageW(windows[0],0x10,0,0)
            if k.WaitForSingleObject(w.HANDLE(pi.proc),4000)!=0:
                k.TerminateProcess(w.HANDLE(pi.proc),5);k.WaitForSingleObject(w.HANDLE(pi.proc),2000)
            for h in (pi.thread,pi.proc):k.CloseHandle(w.HANDLE(h))
        u.CloseDesktop(w.HANDLE(desk))
if __name__=='__main__':
    results=[probe('ZH','即象小挑.exe'),probe('EN','JiXiangPick.exe')]
    sys.exit(0 if all(results) else 1)
