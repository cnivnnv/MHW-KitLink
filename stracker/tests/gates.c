int puts(const char*);
int printf(const char*,...);
#include <stdint.h>
#include <string.h>
#include <stdlib.h>
#define CHECK(cond) do{if(!(cond)){printf("FAIL line %d: %s\n",__LINE__,#cond);return 1;}}while(0)
#if __has_include("../native/loadout.h")
#include "../native/loadout.h"
static unsigned char user[0x26cc00], before[0x26cc00];
static struct ticket tx;
static int current=1;
static int still(void){return current;}
static int checks;
static int fail_after_write(void){return ++checks<3;}
static int other_owns_slot(void){
    if(++checks==3){
        unsigned char *s=user+SETS;
        memcpy(s+12,"Another",8);
        put(s,ITEMS,77);
        put(s,JEWELS,10);
    }
    return 1;
}
static int changed_equipment_at_commit(void){
    if(++checks==2)put(user+BOX+4*ROW,36,999);
    return 1;
}
static int lost_character(void){return ++checks==3?-1:1;}
int test_entry(void){
    struct world w={.hub=301,.quest=-1,.state=1,.category=0,.village=1,.slot=0,.player=33,.data=(uintptr_t)user,.mr=25};
    struct gate g={0};
    CHECK(!observe(&g,w,5)); CHECK(!observe(&g,w,1199)); CHECK(observe(&g,w,1505));
    struct world bad=w;
    bad.quest=1;CHECK(!observe(&g,bad,1510));CHECK(!observe(&g,w,1515));
    bad=w;bad.hub=101;CHECK(!allowed(bad));
    bad=w;bad.category=1;CHECK(!allowed(bad));
    bad=w;bad.state=2;CHECK(!allowed(bad));
    bad=w;bad.village=0;CHECK(!allowed(bad));
    bad=w;bad.slot=3;CHECK(!allowed(bad));
    bad=w;bad.player=0;CHECK(!allowed(bad));
    bad=w;bad.data=0;CHECK(!allowed(bad));
    CHECK(observe(&g,w,3215));w.slot=1;CHECK(!observe(&g,w,3225));CHECK(observe(&g,w,4925));
    for(int i=0;i<224;i++){
        unsigned char *r=user+0x10cbe8+i*688;
        put(r,8,i);
        memset(r+268,255,164);memset(r+624,255,24);
    }
    for(int i=0;i<2500;i++)put(user+0x41068+i*152,24,-1);
    unsigned char *s=user+0x10cbe8;
    unsigned char *wp=user+0x41068+4*152;
    put(wp,8,4);put(wp,24,1);put(wp,32,3);put(wp,36,241);
    struct plan p={0};memset(p.eq,255,sizeof p.eq);memset(p.gems,255,sizeof p.gems);
    memset(p.parts,255,sizeof p.parts);memset(p.layers,255,sizeof p.layers);p.destination=0;p.eq[0]=4;
    p.eq[7]=1;CHECK(!valid_plan(&p,user));
    put(user+TOOLS+ROW,24,3);CHECK(!valid_plan(&p,user));
    put(user+TOOLS+ROW,36,1);CHECK(valid_plan(&p,user));p.eq[7]=-1;
    p.gems[0]=404;CHECK(!valid_plan(&p,user));p.gems[0]=-1;
    p.parts[0]=16;put(wp,32,12);CHECK(!valid_plan(&p,user));p.parts[0]=-1;put(wp,32,3);
    put(s+223*STRIDE,8,3);memcpy(before,user,sizeof user);
    CHECK(stage(&tx,&g,user,5000) && valid_plan(&p,user));
    p.destination=3;CHECK(!valid_plan(&p,user));p.destination=223;CHECK(!valid_plan(&p,user));
    p.destination=0;CHECK(apply(&tx,&g,user,5001,&p,still));
    CHECK(!memcmp(s+STRIDE,before+SETS+STRIDE,END-SETS-STRIDE));
    memcpy(user,before,sizeof user);s[3*STRIDE+12]=1;
    CHECK(!stage(&tx,&g,user,5000) && !valid_plan(&p,user));s[3*STRIDE+12]=0;
    put(s+223*STRIDE,8,223);
    for(int id=-1;id<=SLOTS;id+=SLOTS+1){
        put(s,8,id);CHECK(stage(&tx,&g,user,5000) && !valid_plan(&p,user));
        p.destination=1;CHECK(valid_plan(&p,user));p.destination=0;
        put(s,JEWELS,0);CHECK(!stage(&tx,&g,user,5000) && !valid_plan(&p,user));put(s,JEWELS,-1);
    }
    // A permutation is safe. Never use the stored ID as a physical address.
    put(s,8,223);put(s+223*STRIDE,8,0);
    memcpy(before,user,sizeof user);
    CHECK(stage(&tx,&g,user,5000) && valid_plan(&p,user));
    CHECK(apply(&tx,&g,user,5001,&p,still));
    CHECK(get(s,8)==223 && get(s,ITEMS)==4 && !memcmp(s+12,"KitLink-001",11));
    CHECK(!memcmp(s+STRIDE,before+SETS+STRIDE,END-SETS-STRIDE));
    memcpy(user,before,sizeof user);
    CHECK(stage(&tx,&g,user,5000));
    put(s,8,0);put(s+223*STRIDE,8,223);
    memcpy(before,user,sizeof user);
    CHECK(!apply(&tx,&g,user,5001,&p,still) && !memcmp(user,before,sizeof user));
    CHECK(stage(&tx,&g,user,5000));
    memcpy(before,user,sizeof user);
    put(user,0xa8,4);
    CHECK(!apply(&tx,&g,user,5001,&p,still));put(user,0xa8,0);
    CHECK(stage(&tx,&g,user,5000));put(user,0xe92e8+48,155);
    CHECK(!apply(&tx,&g,user,5001,&p,still));put(user,0xe92e8+48,0);
    CHECK(stage(&tx,&g,user,5000));
    p.eq[0]=2500;
    CHECK(!apply(&tx,&g,user,5001,&p,still)); CHECK(!memcmp(user,before,sizeof user));
    p.eq[0]=4;p.eq[1]=4;CHECK(stage(&tx,&g,user,5010));CHECK(!apply(&tx,&g,user,5011,&p,still));p.eq[1]=-1;
    CHECK(stage(&tx,&g,user,5020));CHECK(!apply(&tx,&g,user,20000,&p,still));CHECK(!memcmp(user,before,sizeof user));
    CHECK(stage(&tx,&g,user,20010));current=0;CHECK(!apply(&tx,&g,user,20011,&p,still));current=1;
    CHECK(stage(&tx,&g,user,20020));put(wp,36,242);CHECK(!apply(&tx,&g,user,20021,&p,still));put(wp,36,241);
    CHECK(!memcmp(user,before,sizeof user));CHECK(stage(&tx,&g,user,20030));
    bad=w;bad.category=1;CHECK(!observe(&g,bad,20032));CHECK(!apply(&tx,&g,user,20035,&p,still));
    CHECK(!observe(&g,w,20040)); CHECK(observe(&g,w,22000));CHECK(!apply(&tx,&g,user,22001,&p,still));
    CHECK(!memcmp(user,before,sizeof user));CHECK(stage(&tx,&g,user,22005));
    CHECK(!apply(&tx,&g,user,22006,&p,fail_after_write));CHECK(checks==3 && !memcmp(user,before,sizeof user));
    checks=0;CHECK(stage(&tx,&g,user,22005));CHECK(!apply(&tx,&g,user,22006,&p,other_owns_slot));
    CHECK(checks==3 && !strcmp((char*)s+12,"Another") && get(s,ITEMS)==77 && get(s,JEWELS)==10);
    memcpy(user,before,sizeof user);
    checks=0;CHECK(stage(&tx,&g,user,22005));CHECK(!apply(&tx,&g,user,22006,&p,changed_equipment_at_commit));
    CHECK(get(s,ITEMS)==-1 && get(user+BOX+4*ROW,36)==999);
    memcpy(user,before,sizeof user);
    checks=0;CHECK(stage(&tx,&g,user,22005));CHECK(!apply(&tx,&g,user,22006,&p,lost_character));
    CHECK(checks==3 && get(s,ITEMS)==4 && !tx.valid);
    memcpy(user,before,sizeof user);
    CHECK(stage(&tx,&g,user,22006));CHECK(apply(&tx,&g,user,22006,&p,still));CHECK(!strcmp((char*)s+12,"KitLink-001"));CHECK(get(s,268)==4);
    CHECK(!apply(&tx,&g,user,22007,&p,still));CHECK(stage(&tx,&g,user,22008));
    CHECK(!apply(&tx,&g,user,22009,&p,still));p.destination=1;CHECK(stage(&tx,&g,user,22010));
    CHECK(!apply(&tx,&g,user,22011,&p,still));
    for(unsigned i=0;i<sizeof user;i++)if(user[i]!=before[i]){
        int off=(int)i-0x10cbe8;CHECK((12<=off&&off<28)||(268<=off&&off<432)||(624<=off&&off<644));
    }
    // Appearance must never be populated from the previous local role by default.
    memcpy(user,before,sizeof user);p.destination=0;p.layers[0]=145;
    CHECK(stage(&tx,&g,user,22100));
    CHECK(!apply(&tx,&g,user,22101,&p,still));
    CHECK(!memcmp(user,before,sizeof user));
    p.include_layers=1;p.armor[0]=31;p.overlay[0]=63;
    for(int k=2;k<8;k++)p.armor[k]=p.overlay[k]=(int)0xff443322u;
    p.overlay[1]=1;CHECK(!valid_plan(&p,user));p.overlay[1]=0;
    p.armor[0]=64;CHECK(!valid_plan(&p,user));p.armor[0]=31;
    // Non-empty hidden settings must never be overwritten even in an apparently blank row.
    put(s,648,1);CHECK(!valid_plan(&p,user));put(s,648,0);
    CHECK(stage(&tx,&g,user,22103));
    checks=0;CHECK(!apply(&tx,&g,user,22104,&p,fail_after_write));
    CHECK(!memcmp(user,before,sizeof user));
    CHECK(stage(&tx,&g,user,22105));CHECK(apply(&tx,&g,user,22106,&p,still));
    CHECK(get(s,624)==145 && get(s,592)==31 && get(s,648)==63);
    CHECK(!memcmp(s+600,p.armor+2,24) && !memcmp(s+656,p.overlay+2,24));
    CHECK(!memcmp(user,before,SETS) && !memcmp(s+680,before+SETS+680,END-SETS-680));
    CHECK(get(s,644)==-1);
    puts("PASS no layer leakage / local armor and layered pigments / interruption rollback / hidden appearance guard");
    puts("PASS hub / quest / slot / stale / wrong slot / gear changed / replay / duplicate / write boundaries / late gear change / lost character / concurrent preset preserved");
    return 0;
}
#else
int test_entry(void){CHECK(0 && "Stracker loadout gate missing");}
#endif
