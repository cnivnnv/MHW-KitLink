#pragma once
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <wchar.h>
#include "loadout.h"

enum { MAGIC = 0x344c4b53 };
struct query {uint32_t magic,op,epoch,serial;struct plan plan;};
struct answer {uint32_t magic;int32_t ok,slot,mr;uint32_t epoch,serial;};
_Static_assert(sizeof(struct query)==272 && sizeof(struct answer)==24,"protocol");
struct session {struct gate g;struct ticket tx;uint32_t serial;struct outfit worn;};
struct child {HANDLE in,out,process; DWORD pid;};

static int join(wchar_t *dest,size_t cap,const wchar_t *a,const wchar_t *b){
    size_t x=wcslen(a),y=wcslen(b);
    if(x+y>=cap)return 0;
    memcpy(dest,a,x*2);memcpy(dest+x,b,(y+1)*2);return 1;
}
static void finish(struct child *c){
    if(c->in)CloseHandle(c->in);
    if(c->out)CloseHandle(c->out);
    if(c->process)CloseHandle(c->process);
    memset(c,0,sizeof *c);
}
static void argument(wchar_t *s,HANDLE h){
    uintptr_t n=(uintptr_t)h;
    *s++=L' ';
    for(int b=60;b>=0;b-=4)*s++=L"0123456789ABCDEF"[(n>>b)&15];
    *s=0;
}
// The two pipes are anonymous. Inherit only the child's read/write ends, never Steam or game handles.
static int start(struct child *c,const wchar_t *dir,const wchar_t *exe){
    STARTUPINFOEXW si={0};PROCESS_INFORMATION pi={0};SIZE_T size=0;
    SECURITY_ATTRIBUTES sa={sizeof(sa),NULL,TRUE};
    HANDLE both[2]={NULL,NULL};int ok=0,initialized=0;
    wchar_t command[96]=L"KitLink.Panel.exe --bridge";
    si.StartupInfo.cb=sizeof si;
    if(!CreatePipe(&both[0],&c->out,&sa,0) || !CreatePipe(&c->in,&both[1],&sa,0)
        || !SetHandleInformation(c->in,HANDLE_FLAG_INHERIT,0) || !SetHandleInformation(c->out,HANDLE_FLAG_INHERIT,0))goto end;
    InitializeProcThreadAttributeList(NULL,1,0,&size);
    if(!size)goto end;
    si.lpAttributeList=HeapAlloc(GetProcessHeap(),0,size);
    if(!si.lpAttributeList || !InitializeProcThreadAttributeList(si.lpAttributeList,1,0,&size))goto end;
    initialized=1;
    if(!UpdateProcThreadAttribute(si.lpAttributeList,0,PROC_THREAD_ATTRIBUTE_HANDLE_LIST,both,sizeof both,NULL,NULL))goto end;
    argument(command+wcslen(command),both[0]);argument(command+wcslen(command),both[1]);
    if(!CreateProcessW(exe,command,NULL,NULL,TRUE,EXTENDED_STARTUPINFO_PRESENT,NULL,dir,&si.StartupInfo,&pi))goto end;
    CloseHandle(pi.hThread);c->process=pi.hProcess;c->pid=pi.dwProcessId;
    AllowSetForegroundWindow(pi.dwProcessId);ok=1;
end:
    if(initialized)DeleteProcThreadAttributeList(si.lpAttributeList);
    if(si.lpAttributeList)HeapFree(GetProcessHeap(),0,si.lpAttributeList);
    if(both[0])CloseHandle(both[0]);
    if(both[1])CloseHandle(both[1]);
    if(!ok)finish(c);
    return ok;
}
static int receive(struct child *c,struct query *q){
    DWORD available=0,got=0;
    if(!PeekNamedPipe(c->in,NULL,0,NULL,&available,NULL))return -1;
    if(available>=4 && available<sizeof *q){
        uint32_t magic=0;
        if(!PeekNamedPipe(c->in,&magic,4,&got,NULL,NULL) || got!=4 || magic!=MAGIC)return -1;
    }
    if(available<sizeof *q)return 0;
    if(!ReadFile(c->in,q,sizeof *q,&got,NULL) || got!=sizeof *q || q->magic!=MAGIC || q->op<1 || q->op>4)return -1;
    return 1;
}
static int execute(struct session *s,const struct query *q,uint64_t now,int (*current)(void)){
    if(q->magic!=MAGIC || !s->g.ready || (q->op!=1 && q->epoch!=s->g.epoch) || current()!=1){
        s->tx.valid=0;return 0;
    }
    unsigned char *base=(unsigned char*)s->g.last.data;
    if(q->op==1)return 1;
    if(q->op==4){
        s->tx.valid=0;
        struct outfit again;
        return worn_once(base,&s->worn) && current()==1 && worn_once(base,&again) &&
            !memcmp(&again,&s->worn,sizeof again) && current()==1;
    }
    if(q->op==2){
        if(!++s->serial)s->serial=1;
        if(!stage(&s->tx,&s->g,base,now) || !worn_once(s->tx.snapshot,&s->worn) || current()!=1){s->tx.valid=0;return 0;}
        return 1;
    }
    if(q->op!=3 || !s->serial || q->serial!=s->serial){s->tx.valid=0;return 0;}
    return apply(&s->tx,&s->g,base,now,&q->plan,current);
}
static int send_bytes(HANDLE pipe,const void *data,DWORD len){
    DWORD wrote=0;
    return WriteFile(pipe,data,len,&wrote,NULL) && wrote==len;
}
static int reply(struct child *c,struct session *s,const struct query *q,int ok){
    struct world w=s->g.last;
    struct answer a={MAGIC,ok,w.slot,w.mr,s->g.epoch,s->serial};
    if(!send_bytes(c->out,&a,sizeof a))return 0;
    if(!ok || (q->op!=4 && q->op!=2))return 1;
    if(!send_bytes(c->out,&s->worn,sizeof s->worn))return 0;
    if(q->op==4)return 1;
    // Only the fields required by NativeSet.Validate. Mask pointers, names, colors, all appearance IDs and unused ranges. Send occupancy only.
    static unsigned char rows[GEAR*ROW],sets[SLOTS*STRIDE];
    for(int i=0;i<GEAR;i++){
        unsigned char *to=rows+i*ROW,*from=s->tx.snapshot+BOX+i*ROW;
        memcpy(to+8,from+8,4);memcpy(to+24,from+24,4);memcpy(to+32,from+32,12);
        memcpy(to+48,from+48,44);memcpy(to+104,from+104,7);
        memcpy(to+122,from+122,12);memcpy(to+138,from+138,10);
    }
    for(int i=0;i<SLOTS;i++){
        unsigned char *to=sets+i*STRIDE,*from=s->tx.snapshot+SETS+i*STRIDE;
        memcpy(to+8,from+8,4);to[12]=!!from[12];memcpy(to+ITEMS,from+ITEMS,MODS+20-ITEMS);
        memset(to+LAYERS,255,20);
        if(get(from,DYES) || get(from,DYES+4) || get(from,LAYER_DYES) || get(from,LAYER_DYES+4) ||
            memcmp(from+LAYERS,to+LAYERS,20))to[12]=1;
    }
    // All saved mantles can contribute gems, including those currently in the box.
    static int32_t tools[TOOL_COUNT][6];
    for(int i=0;i<TOOL_COUNT;i++){
        const unsigned char *from=s->tx.snapshot+TOOLS+i*ROW;
        tools[i][0]=get(from,24);tools[i][1]=get(from,36);tools[i][2]=get(from,40);
        for(int j=0;j<3;j++)tools[i][3+j]=get(from,48+4*j);
    }
    int result=send_bytes(c->out,rows,sizeof rows) && send_bytes(c->out,sets,sizeof sets)
        && send_bytes(c->out,tools,sizeof tools);
    SecureZeroMemory(tools,sizeof tools);
    SecureZeroMemory(rows,sizeof rows);SecureZeroMemory(sets,sizeof sets);
    return result;
}
