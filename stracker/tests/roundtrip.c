#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include "../native/loadout.h"
int printf(const char*,...);
#define CHECK(x) do{if(!(x)){printf("FAIL %d: %s\n",__LINE__,#x);return 1;}}while(0)
static int read_block(void *ptr,DWORD n){
    unsigned char *p=ptr;
    while(n){
        DWORD amount;
        if(!ReadFile(GetStdHandle(STD_INPUT_HANDLE),p,n,&amount,NULL) || !amount)return 0;
        n-=amount;p+=amount;
    }
    return 1;
}
static int still(void){return 1;}
static struct ticket tx;
static unsigned char user[END],raw[END],after[END];
int test_entry(void){
    int good=0,skipped=0,replays=0;
    for(int i=0;i<3;i++){
        struct gate g={0};
        struct world w={301,-1,1,0,1,i,50,1,(uintptr_t)user};
        observe(&g,w,0);CHECK(observe(&g,w,1300));
        CHECK(read_block(raw,END));
        // Present the current equipment, then each occupied preset as if equipped.
        for(int k=-1;k<SLOTS;k++){
            memcpy(user,raw,END);
            if(k>=0){
                const unsigned char *preset=raw+SETS+k*STRIDE;
                if(get(preset,ITEMS)<0)continue;
                memcpy(user+WORN,preset+ITEMS,36);
                for(int j=0;j<9;j++){
                    int ix=get(user,WORN+j*4);
                    if(ix<0)continue;
                    CHECK(ix<(j<7?GEAR:TOOL_COUNT));
                    unsigned char *row=user+(j<7?BOX:TOOLS)+ix*ROW;
                    memcpy(row+48,preset+JEWELS+12*j,12);
                    if(j==0)memcpy(row+60,preset+MODS,20);
                }
            }
            struct outfit now;
            DWORD sent=0;
            CHECK(worn_once(user,&now));
            CHECK(WriteFile(GetStdHandle(STD_OUTPUT_HANDLE),&now,sizeof now,&sent,NULL) && sent==sizeof now);
        }
        int count=0;CHECK(read_block(&count,4) && count>0 && count<=1350);
        for(int n=0;n<count;n++){
            int expected;
            struct plan p;
            CHECK(read_block(&expected,4) && read_block(&p,sizeof p));
            memcpy(user,raw,END);
            CHECK(stage(&tx,&g,user,1500));
            int result=apply(&tx,&g,user,1600,&p,still);
            if(result!=expected)printf("case %d / %d, expected %d, family %d\n",i,n,expected,get(user+BOX+p.eq[0]*ROW,32));
            CHECK(result==expected);
            if(!result){skipped++;CHECK(!memcmp(user,raw,END));continue;}
            good++;
            int at=SETS+STRIDE*p.destination;
            CHECK(!memcmp(user+at+ITEMS,p.eq,36) && !memcmp(user+at+JEWELS,p.gems,108) &&
                !memcmp(user+at+MODS,p.parts,20) && !memcmp(user+at+LAYERS,p.layers,20));
            CHECK(!memcmp(user+at+592,p.armor,32) && !memcmp(user+at+648,p.overlay,32));
            CHECK(!memcmp(user+at+644,raw+at+644,4));
            CHECK(!memcmp(user,raw,at+12) && !memcmp(user+at+28,raw+at+28,ITEMS-28) &&
                !memcmp(user+at+432,raw+at+432,160) && !memcmp(user+at+680,raw+at+680,END-at-680));
            CHECK(!apply(&tx,&g,user,1700,&p,still));
            // New request, new valid ticket, different empty slot, same layout.
            memcpy(after,user,END);
            for(int candidate=0;candidate<SLOTS;candidate++){
                unsigned char *to=user+SETS+candidate*STRIDE;
                if(to[12] || get(to,ITEMS)!=-1)continue;
                p.destination=candidate;
                CHECK(stage(&tx,&g,user,1800));
                CHECK(!apply(&tx,&g,user,1900,&p,still) && !memcmp(user,after,END));
                replays++;break;
            }
        }
    }
    CHECK(replays==good);
    printf("PASS fresh re-registration blocked, whole buffer unchanged: %d\n",replays);
    printf("PASS native plans on isolated fixtures: applied=%d, duplicates=%d\n",good,skipped);
    return 0;
}
