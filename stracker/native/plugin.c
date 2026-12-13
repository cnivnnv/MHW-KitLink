#include "channel.h"
#include <bcrypt.h>

// Stand-alone Stracker plugin, Steam Windows x64 build 15539686 only.
static const char gameHash[]="c2ebbbd2c49f216d484e31a5219bed419eb1e5e7d206d02cba040a3ab79d90ea";
static const struct {const wchar_t *path;const char *hash;} files[]={
#include "manifest.h"
};
static HANDLE held[sizeof files/sizeof *files];
static wchar_t gameDir[1024],panelDir[1024],panelExe[1024],hotkey[1024],path[1280];
static uintptr_t imageBase;
static HWND window;
static UINT message;
static struct child child;
static struct session session;
static int matches(const wchar_t *file,const char *hex,HANDLE *pin){
    HANDLE h=CreateFileW(file,GENERIC_READ,FILE_SHARE_READ,NULL,OPEN_EXISTING,FILE_FLAG_SEQUENTIAL_SCAN,NULL);
    if(h==INVALID_HANDLE_VALUE)return 0;
    BCRYPT_ALG_HANDLE alg=NULL;BCRYPT_HASH_HANDLE hash=NULL;
    static unsigned char buffer[65536];unsigned char digest[32];
    int ok=0;DWORD size;
    if(BCryptOpenAlgorithmProvider(&alg,BCRYPT_SHA256_ALGORITHM,NULL,0)<0 ||
       BCryptCreateHash(alg,&hash,NULL,0,NULL,0,0)<0)goto out;
    for(;;){
        if(!ReadFile(h,buffer,sizeof buffer,&size,NULL))goto out;
        if(!size)break;
        if(BCryptHashData(hash,buffer,size,0)<0)goto out;
    }
    if(BCryptFinishHash(hash,digest,sizeof digest,0)<0)goto out;
    const char alphabet[]="0123456789abcdef";
    for(int i=0;i<32;i++)if(hex[i*2]!=alphabet[digest[i]>>4] || hex[i*2+1]!=alphabet[digest[i]&15])goto out;
    ok=1;
out:
    if(hash)BCryptDestroyHash(hash);
    if(alg)BCryptCloseAlgorithmProvider(alg,0);
    if(ok && pin)*pin=h;else CloseHandle(h);
    return ok;
}
static void release_panel(void){
    for(unsigned i=0;i<sizeof held/sizeof *held;i++)if(held[i]){CloseHandle(held[i]);held[i]=NULL;}
}
static int verify_panel(void){
    static wchar_t dir[1026];
    if(!join(dir,1026,panelDir,L"\\"))return 0;
#ifdef KITLINK_LITE
    // A private host left over from the full edition can redirect the shared-runtime app.
    static const wchar_t *const privateRuntime[]={L"hostfxr.dll",L"hostpolicy.dll",L"coreclr.dll",L"System.Private.CoreLib.dll",L"System.Windows.Forms.dll"};
    for(unsigned i=0;i<sizeof privateRuntime/sizeof *privateRuntime;i++){
        if(!join(path,1280,dir,privateRuntime[i]) || GetFileAttributesW(path)!=INVALID_FILE_ATTRIBUTES ||
           GetLastError()!=ERROR_FILE_NOT_FOUND)return 0;
    }
#endif
    for(unsigned i=0;i<sizeof files/sizeof *files;i++){
        if(!join(path,1280,dir,files[i].path) || !matches(path,files[i].hash,&held[i])){
            release_panel();return 0;
        }
    }
    return 1;
}
static int keycode(const char *k,DWORD n){
    if(n==2 && k[0]=='F' && k[1]>='1' && k[1]<='9')return VK_F1+k[1]-'1';
    if(n==3 && k[0]=='F' && k[1]=='1' && k[2]>='0' && k[2]<='2')return VK_F10+k[2]-'0';
    return VK_F9;
}
static int read_key(void){
    HANDLE h=CreateFileW(hotkey,GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_DELETE,NULL,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,NULL);
    if(h==INVALID_HANDLE_VALUE)return VK_F9;
    char value[4];DWORD n=0;
    int key=ReadFile(h,value,4,&n,NULL)?keycode(value,n):VK_F9;
    CloseHandle(h);return key;
}
static int plausible(uintptr_t a){return a>=0x10000 && a<0x7ffffff00000ULL && !(a&7);}
static int field(uintptr_t a,size_t offset,void *p,size_t len){
    SIZE_T got=0;
    return plausible(a) && ReadProcessMemory(GetCurrentProcess(),(const void*)(a+offset),p,len,&got) && got==len;
}
static int writable(uintptr_t address,size_t n){
    if(!plausible(address) || n>0x26cc00)return 0;
    for(uintptr_t i=address;i<address+n;){
        MEMORY_BASIC_INFORMATION m;
        if(!VirtualQuery((const void*)i,&m,sizeof m) || m.State!=MEM_COMMIT || m.Protect!=PAGE_READWRITE)return 0;
        uintptr_t end=(uintptr_t)m.BaseAddress+m.RegionSize;
        if(end<=i)return 0;
        i=end;
    }
    return 1;
}
static struct world read_world(void){
    struct world w={.slot=-1};uintptr_t user,slot0,area,q,player;
    unsigned char village,temporary;
#define READ(a,b,c) field((a),(b),&(c),sizeof(c))
    if(!READ(imageBase,0x5013950,user) || !READ(imageBase,0x51c42b8,area) ||
        !READ(imageBase,0x500ed30,q) || !READ(imageBase,0x500cda0,player) ||
        !READ(area,0xd328,w.hub) || !READ(area,0xd2ea,village) ||
        !READ(q,0x38,w.state) || !READ(q,0x4c,w.quest) || !READ(q,0x54,w.category) ||
        !READ(user,0xa0,w.slot) || (unsigned)w.slot>=3 || !READ(user,0xa8,slot0) || !plausible(slot0) ||
        !READ(player,0x80,w.player) || !plausible(w.player))return (struct world){.slot=-1};
    w.data=slot0+0x26cc00ULL*w.slot;w.village=village;
    if(!READ(w.data,0xd4,w.mr) || !READ(w.data,0x2691a0,temporary) || temporary)return (struct world){.slot=-1};
#undef READ
    return w;
}
static int current(void){
    struct world w=read_world();
    // Never dereference or roll back through a retired character buffer.
    const struct world *old=&session.g.last;
    if(!w.data || w.data!=old->data || w.slot!=old->slot || w.player!=old->player ||
       w.mr!=old->mr || !writable(w.data,END))return -1;
    return allowed(w) && same(*old,w);
}
// Only the owning thread of this game's own window may change a preset.
// One private synchronous message per transaction step. No detours or global input filters.
static struct query requestData;
static LONG phase;
static unsigned int sequence;
static uint64_t deadline;
static int completed;
static LRESULT CALLBACK receive_on_window(int code,WPARAM a,LPARAM b){
    if(code==HC_ACTION && b){
        const CWPSTRUCT *m=(const CWPSTRUCT*)b;
        if(m->message==message && m->hwnd==window && m->wParam==sequence &&
            InterlockedCompareExchange(&phase,2,1)==1){
            uint64_t now=GetTickCount64();
            completed=now<=deadline && execute(&session,&requestData,now,current);
            InterlockedExchange(&phase,3);
        }
    }
    return CallNextHookEx(NULL,code,a,b);
}
static int dispatch(const struct query *q){
    DWORD pid=0,id=GetWindowThreadProcessId(window,&pid);
    if(!message || !id || pid!=GetCurrentProcessId() || id==GetCurrentThreadId())return 0;
    requestData=*q;completed=0;if(!++sequence)++sequence;
    HHOOK listener=SetWindowsHookExW(WH_CALLWNDPROC,receive_on_window,NULL,id);
    if(!listener)return 0;
    deadline=GetTickCount64()+1200;
    InterlockedExchange(&phase,1);
    DWORD_PTR response=0;
    SendMessageTimeoutW(window,message,sequence,0,SMTO_ABORTIFHUNG|SMTO_BLOCK|SMTO_ERRORONEXIT,1250,&response);
    // Cancel a delayed message before removing the listener. Never leave a queued write.
    LONG done=InterlockedCompareExchange(&phase,0,1);
    UnhookWindowsHookEx(listener);
    while(done==2){Sleep(1);done=InterlockedCompareExchange(&phase,0,0);}
    int ok=done==3 && completed;
    InterlockedExchange(&phase,0);
    if(!ok)session.tx.valid=0;
    return ok;
}
static BOOL CALLBACK focus_panel(HWND hwnd,LPARAM pid){
    DWORD actual=0;GetWindowThreadProcessId(hwnd,&actual);
    if(actual==(DWORD)pid && IsWindowVisible(hwnd) && !GetWindow(hwnd,GW_OWNER)){
        ShowWindowAsync(hwnd,SW_RESTORE);SetForegroundWindow(hwnd);return FALSE;
    }
    return TRUE;
}
static int exists(const wchar_t *rel){
    return join(path,1280,gameDir,rel) && GetFileAttributesW(path)!=INVALID_FILE_ATTRIBUTES;
}
static void inform(const wchar_t *text){
    MessageBoxW(window,text,L"KitLink  /  Stracker",MB_OK|MB_ICONINFORMATION);
}
static void open_panel(int supported){
    if(child.process){EnumWindows(focus_panel,(LPARAM)child.pid);return;}
    if(!supported){inform(L"游戏版本不匹配，已停止读取和登记。可直接打开 KitLink.Panel.exe 离线预览。");return;}
    if(exists(L"\\winmm.dll") && exists(L"\\nativePC\\plugins\\CSharp\\KitLink\\KitLink.dll")){
        inform(L"检测到旧版 KitLink 和 winmm.dll。请退出游戏，停用旧版 KitLink，再启动游戏。无需删除其他模组。");return;
    }
#ifdef KITLINK_LITE
    if(!verify_panel()){inform(L"精简版文件不完整或混入了完整版。请退出游戏，用 KitLink-Check.exe 检查。");return;}
#else
    if(!verify_panel()){inform(L"面板文件缺失或版本不一致。请运行安装检查，核对 nativePC 目录层级。");return;}
#endif
    if(!start(&child,panelDir,panelExe)){
        release_panel();inform(L"面板启动失败。请检查安装路径、权限和完整性。");
    }
}
static void close_panel(void){
    finish(&child);release_panel();SecureZeroMemory(&session,sizeof session);
}
static DWORD WINAPI worker(void *arg){
    HMODULE own=(HMODULE)arg;
    DWORD size=GetModuleFileNameW(NULL,gameDir,1024);
    if(!size || size>=900)return 0;
    wchar_t *pos=wcsrchr(gameDir,L'\\');
    if(!pos || _wcsicmp(pos+1,L"MonsterHunterWorld.exe"))return 0;
    int supported=matches(gameDir,gameHash,NULL);
    *pos=0;
    static wchar_t loaded[1024];
    size=GetModuleFileNameW(own,loaded,1024);
    if(!size || size>=1024 || !join(path,1280,gameDir,L"\\nativePC\\plugins\\KitLink.Stracker.dll") ||
        _wcsicmp(path,loaded) || !join(panelDir,1024,gameDir,L"\\nativePC\\KitLink\\Stracker") ||
        !join(panelExe,1024,panelDir,L"\\KitLink.Panel.exe"))return 0;
    HMODULE pin;
    if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_PIN,(LPCWSTR)own,&pin))return 0;
    imageBase=(uintptr_t)GetModuleHandleW(NULL);
    if(supported){
        IMAGE_DOS_HEADER *dos=(void*)imageBase;
        IMAGE_NT_HEADERS64 *nt=(void*)(imageBase+dos->e_lfanew);
        supported=dos->e_magic==IMAGE_DOS_SIGNATURE && nt->Signature==IMAGE_NT_SIGNATURE &&
            nt->OptionalHeader.SizeOfImage>=0x51c42c0;
    }
    size=GetEnvironmentVariableW(L"LOCALAPPDATA",path,1024);
    if(size && size<960)join(hotkey,1024,path,L"\\MHW-KitLink\\Stracker.key");
    message=RegisterWindowMessageW(L"KitLink.Stracker.1.CommitWindow");
    int down=0,vk=read_key();uint64_t keys=0,poll=0,again=0;
    for(;;){
        uint64_t now=GetTickCount64();
        if(now>=keys){vk=read_key();keys=now+900;}
        DWORD pid=0;HWND fg=GetForegroundWindow();
        if(fg)GetWindowThreadProcessId(fg,&pid);
        int pressed=pid==GetCurrentProcessId() && (GetAsyncKeyState(vk)&0x8000);
        if(pressed && !down && now>=again && !GetWindow(fg,GW_OWNER)){
            again=now+600;window=fg;open_panel(supported);
        }
        down=pressed;
        if(child.process){
            struct query q;
            int r=WaitForSingleObject(child.process,0)==WAIT_TIMEOUT?receive(&child,&q):-1;
            if(r<0){close_panel();continue;}
            if(r || now>=poll){
                observe(&session.g,read_world(),now);
                if(!session.g.ready)session.tx.valid=0;
                poll=now+100;
            }
            if(r){
                int ok=q.op==1?session.g.ready:dispatch(&q);
                if(!reply(&child,&session,&q,ok))close_panel();
            }
        }
        Sleep(child.process?17:35);
    }
}
BOOL WINAPI DllMain(HMODULE self,DWORD reason,LPVOID reserved){
    (void)reserved;
    if(reason==DLL_PROCESS_ATTACH){
        DisableThreadLibraryCalls(self);
        HANDLE t=CreateThread(NULL,0,worker,self,0,NULL);
        if(t)CloseHandle(t);
    }
    return TRUE;
}
