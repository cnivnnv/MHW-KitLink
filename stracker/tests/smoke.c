#include "../native/channel.h"
int printf(const char*,...);
int puts(const char*);
static struct child c;
static struct session locked;
static int closed;
static BOOL CALLBACK close_own_panel(HWND hwnd,LPARAM pid){
    DWORD actual=0;GetWindowThreadProcessId(hwnd,&actual);
    if(actual==(DWORD)pid && IsWindowVisible(hwnd) && !GetWindow(hwnd,GW_OWNER)){
        closed=PostMessageW(hwnd,WM_CLOSE,0,0);
        return FALSE;
    }
    return TRUE;
}
static int no_access(void){return 0;}
int test_entry(void){
    static wchar_t dir[1024],exe[1024];
    if(!GetCurrentDirectoryW(900,dir) || !join(exe,1024,dir,L"\\KitLink.Panel.exe"))return 1;
    if(!start(&c,dir,exe))return 2;
    int polls=0,unexpected=0;
    for(int i=0;i<500 && WaitForSingleObject(c.process,25)==WAIT_TIMEOUT;i++){
        struct query q;
        int r=receive(&c,&q);
        if(r<0)break;
        if(r){
            if(q.op!=1){unexpected++;break;}
            observe(&locked.g,(struct world){.slot=-1},GetTickCount64());
            if(!reply(&c,&locked,&q,execute(&locked,&q,GetTickCount64(),no_access)))break;
            polls++;
        }
        if(polls>=3 && !closed)EnumWindows(close_own_panel,c.pid);
    }
    if(!closed)EnumWindows(close_own_panel,c.pid);
    DWORD code=99;
    if(WaitForSingleObject(c.process,3500)==WAIT_OBJECT_0)GetExitCodeProcess(c.process,&code);
    printf("panel exit=%lu polls=%d closed=%d registration requests=%d\n",code,polls,closed,unexpected);
    finish(&c);
    if(code || !closed || polls<3 || unexpected)return 3;
    puts("PASS packaged panel started, locked, closed. No game or save connected.");
    return 0;
}
