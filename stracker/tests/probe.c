int puts(const char*);
int printf(const char*,...);
#define CHECK(x) do{if(!(x)){printf("FAIL %d: %s\n",__LINE__,#x);return 1;}}while(0)
#if __has_include("../native/plugin.c")
#include "../native/plugin.c"
static unsigned char image[0x51c4400],*data,ud[0xb0],area[0xd330],quest[0x60],player[0x90];
static int result;
static DWORD WINAPI request(void *unused){
    (void)unused;
    struct query q={MAGIC,2,session.g.epoch,0,{0}};
    q.op=4;
    if(!dispatch(&q) || session.tx.valid)result=4;
    if(get(session.worn.piece[0],8)!=4 || get(session.worn.piece[0],36)!=241)result=6;
    put(data+BOX+4*ROW,48,155);
    if(!dispatch(&q) || get(session.worn.piece[0],48)!=155)result=7;
    put(data+BOX+4*ROW,48,-1);
    put(data,0xA8,2500);
    if(dispatch(&q))result=5;
    put(data,0xA8,4);q.op=2;
    if(!dispatch(&q)){printf("stage error=%lu completed=%d valid=%d\n",GetLastError(),completed,current());result=1;}
    q.op=3;q.serial=session.serial;
    memset(q.plan.eq,255,sizeof q.plan.eq);memset(q.plan.gems,255,sizeof q.plan.gems);
    memset(q.plan.parts,255,sizeof q.plan.parts);memset(q.plan.layers,255,sizeof q.plan.layers);q.plan.destination=0;q.plan.eq[0]=4;
    if(!dispatch(&q) || dispatch(&q)){printf("apply error=%lu completed=%d\n",GetLastError(),completed);result=2;}
    put(quest,0x54,1);q.op=2;
    if(dispatch(&q))result=3;
    PostMessageW(window,WM_CLOSE,0,0);return 0;
}
static LRESULT CALLBACK testproc(HWND w,UINT msg,WPARAM a,LPARAM b){
    if(msg==WM_DESTROY){PostQuitMessage(0);return 0;}
    return DefWindowProcW(w,msg,a,b);
}
static void pointer(unsigned char *to,int off,void *p){memcpy(to+off,&p,8);}
int test_entry(void){
    CHECK(GetCurrentDirectoryW(900,gameDir));
    CHECK(join(path,1280,gameDir,L"\\KitLink.Stracker.dll"));
    HMODULE library=LoadLibraryW(path);
    CHECK(library!=NULL);
    CHECK(join(panelDir,1024,gameDir,L"\\app"));
    CHECK(verify_panel());release_panel();
    CHECK(!matches(L"KitLink.Stracker.dll",gameHash,NULL));
    CHECK(keycode("F1",2)==VK_F1 && keycode("F12",3)==VK_F12 && keycode("F13",3)==VK_F9);
    CHECK(keycode("F8",2)==VK_F8 && keycode("F01",3)==VK_F9 && keycode("",0)==VK_F9);
    imageBase=(uintptr_t)image;
    data=HeapAlloc(GetProcessHeap(),HEAP_ZERO_MEMORY,0x26cc00);
    CHECK(data);
    CHECK(!allowed(read_world()));
    pointer(image,0x5013950,ud);pointer(image,0x51c42b8,area);pointer(image,0x500ed30,quest);pointer(image,0x500cda0,player);
    pointer(ud,0xa8,data);pointer(player,0x80,player);
    put(data,0xd4,47);put(quest,0x38,1);put(quest,0x4c,-1);put(area,0xd328,301);area[0xd2ea]=1;
    struct world w=read_world();CHECK(allowed(w) && w.data==(uintptr_t)data && w.mr==47);
    data[0x2691a0]=1;CHECK(!allowed(read_world()));data[0x2691a0]=0;
    CHECK(!observe(&session.g,w,5) && observe(&session.g,w,5000));
    for(int i=0;i<SLOTS;i++){put(data+SETS+i*STRIDE,8,i);memset(data+SETS+i*STRIDE+ITEMS,255,164);memset(data+SETS+i*STRIDE+624,255,24);}
    for(int i=0;i<GEAR;i++)put(data+BOX+i*ROW,24,-1);
    unsigned char *wp=data+BOX+4*ROW;
    put(wp,8,4);put(wp,24,1);put(wp,32,3);put(wp,36,241);
    memset(data+0xa8,255,36);put(data,0xa8,4);memset(wp+48,255,32);
    WNDCLASSW cls={0};cls.lpfnWndProc=testproc;cls.hInstance=GetModuleHandleW(NULL);cls.lpszClassName=L"KitLink.Test.Hidden";
    CHECK(RegisterClassW(&cls));
    window=CreateWindowExW(0,cls.lpszClassName,L"test",0,0,0,0,0,HWND_MESSAGE,NULL,cls.hInstance,NULL);
    CHECK(window);message=RegisterWindowMessageW(L"KitLink.Test.Command");CHECK(message);
    HANDLE thread=CreateThread(NULL,0,request,NULL,0,NULL);CHECK(thread);
    MSG m;
    while(GetMessageW(&m,NULL,0,0)>0)DispatchMessageW(&m);
    CHECK(WaitForSingleObject(thread,5000)==WAIT_OBJECT_0);CloseHandle(thread);
    printf("result %d valid %d field %d\n",result,writable((uintptr_t)data,END),get(data+SETS,ITEMS));
    CHECK(!result && !strcmp((char*)data+SETS+12,"KitLink-001") && get(data+SETS,ITEMS)==4);
    CHECK(!allowed(read_world()));
    puts("PASS manifest / key / synthetic game / window thread / replay / accepted quest");
    FreeLibrary(library);
    HeapFree(GetProcessHeap(),0,data);
    return 0;
}
#else
int test_entry(void){CHECK(0 && "missing game entry");}
#endif
