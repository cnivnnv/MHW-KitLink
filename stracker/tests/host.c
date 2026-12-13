int puts(const char*);
int printf(const char*,...);
#define CHECK(x) do{if(!(x)){printf("FAIL %d: %s\n",__LINE__,#x);return 1;}}while(0)
#if __has_include("../native/channel.h")
#include "../native/channel.h"
static unsigned char fake[0x26cc00];
static int still(void){return 1;}
static struct session test;
static struct child c;
int test_entry(void){
    struct world w={301,-1,1,0,1,0,47,111,(uintptr_t)fake};
    wchar_t testfolder[1024];
    int integration=GetEnvironmentVariableW(L"KITLINK_ISOLATED",testfolder,1024)>0;
    if(integration){
        DWORD read=0;
        CHECK(ReadFile(GetStdHandle(STD_INPUT_HANDLE),&w.mr,4,&read,NULL) && read==4);
        for(DWORD i=0;i<END;i+=read)
            CHECK(ReadFile(GetStdHandle(STD_INPUT_HANDLE),fake+i,END-i,&read,NULL) && read);
    }
    observe(&test.g,w,100);
    CHECK(observe(&test.g,w,1400));
    if(!integration){
    memset(fake+0xa8,255,36);put(fake,0xa8,4);
    for(int i=0;i<SLOTS;i++){put(fake+SETS+i*STRIDE,8,i);memset(fake+SETS+i*STRIDE+ITEMS,255,164);memset(fake+SETS+i*STRIDE+624,255,24);}
    for(int i=0;i<GEAR;i++)put(fake+BOX+i*ROW,24,-1);
    unsigned char *wp=fake+BOX+4*ROW;
    put(wp,8,4);put(wp,24,1);put(wp,32,3);put(wp,36,241);
    memset(wp+48,255,32);
    memset(wp+122,255,12);
    unsigned char *tool=fake+TOOLS+ROW;
    put(tool,24,3);put(tool,36,1);put(tool,40,1);memset(tool+48,255,12);
    }
    static wchar_t dir[1024],exe[1024];
    CHECK(GetCurrentDirectoryW(980,dir)>0);
    CHECK(join(exe,1024,dir,L"\\KitLink.Panel.exe"));
    CHECK(start(&c,dir,exe));
    int n=0,ok=0;
    for(int i=0;i<1000 && WaitForSingleObject(c.process,10)==WAIT_TIMEOUT;i++){
        struct query q;
        int r=receive(&c,&q);
        if(r<0)break;
        if(!r)continue;
        n++;
        int good=execute(&test,&q,GetTickCount64(),still);
        if(q.op==3 && good)ok++;
        CHECK(reply(&c,&test,&q,good));
    }
    DWORD exit=100;
    CHECK(WaitForSingleObject(c.process,7000)==WAIT_OBJECT_0 && GetExitCodeProcess(c.process,&exit));
    finish(&c);
    printf("Host: %d requests, %d commits, panel exit=%lu\n",n,ok,exit);
    CHECK(!exit && ok==1 && n>=4 && (integration || get(fake+SETS,ITEMS)==4));
    if(integration){puts("PASS save copy / new preset / damaged origin blocked / bound backup / history / second registration blocked");return 0;}
    puts("PASS child pipe / polling / inventory and unworn mantle verification / 1 commit / replay rejected");
    return 0;
}
#else
int test_entry(void){CHECK(0 && "missing native panel bridge");}
#endif
