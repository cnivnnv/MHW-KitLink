#pragma once
#include <stdint.h>
#include <string.h>

// Build 15.23.00. Live export reads just the worn equipment, independent of registration.
// No raw pointer, account information, name or entire save is sent to the child.
enum { WORN=0xa8, BOX=0x41068, ROW=0x98, GEAR=2500, TOOLS=0xe92e8, TOOL_COUNT=128, SETS=0x10cbe8, STRIDE=0x2b0,
       SLOTS=224, END=SETS+SLOTS*STRIDE, ITEMS=268, JEWELS=304, MODS=412, DYES=592, LAYERS=624, LAYER_DYES=648 };
struct world {
    int hub, quest, state, category, village, slot, mr;
    uintptr_t player, data;
};
struct gate {
    struct world last;
    uint64_t since;
    uint32_t epoch;
    int ready;
};
struct plan {
    int32_t destination,eq[9],gems[27],parts[5],layers[5];
    int32_t armor[8],overlay[8],include_layers;
};
_Static_assert(sizeof(struct plan)==256,"wire schema");
struct ticket {
    unsigned char snapshot[END];
    uint64_t at;
    uint32_t epoch;
    int valid;
};
static int get(const unsigned char *p,int offset){
    int32_t n;memcpy(&n,p+offset,4);return n;
}
static void put(unsigned char *p,int offset,int32_t value){memcpy(p+offset,&value,4);}
struct outfit {unsigned char piece[10][ROW];};
// Read through the equipped indices, never through the selected preset. Index 9 is
// the kinsect linked to the current glaive. Mantles have a separate table.
static inline int worn_once(const unsigned char *base,struct outfit *out){
    memset(out,0,sizeof *out);
    for(int i=0;i<10;i++){
        unsigned char *to=out->piece[i];
        int ix=i<9?get(base,WORN+4*i):get(out->piece[0],32)==10?get(out->piece[0],60):-1;
        int tool=i==7 || i==8;
        put(to,8,ix);
        if(ix==-1 && i!=0 && !(i==9 && get(out->piece[0],32)==10))continue;
        if(ix<0 || ix>=(tool?TOOL_COUNT:GEAR))return 0;
        const unsigned char *r=base+(tool?TOOLS:BOX)+ix*ROW;
        int kind=get(r,32),id=get(r,36);
        if(get(r,24)!=(i==0?1:i==6?2:i==9?4:tool?3:0) || id<0 || id>=65535 ||
           (!tool && get(r,8)!=ix) || (tool && id!=ix) || (i==0 && (unsigned)kind>=14) ||
           (i>0 && i<6 && kind!=i-1))return 0;
        memcpy(to+24,r+24,4);memcpy(to+32,r+32,12);
        if(i!=6 && i!=9)memcpy(to+48,r+48,12);
        if(i==0){
            memcpy(to+60,r+60,32);
            memcpy(to+104,r+104,7);
            memcpy(to+122,r+122,12);
            memcpy(to+138,r+138,10);
        }
        if(i==9)memcpy(to+60,r+60,4);
    }
    return 1;
}
static int allowed(struct world w){
    return (w.hub==301||w.hub==302||w.hub==303||w.hub==305||w.hub==306)
        && w.village==1 && w.quest==-1 && w.category==0 && w.state==1
        && w.slot>=0 && w.slot<3 && w.mr>=0 && w.mr<10000 && w.player && w.data;
}
static int same(struct world a,struct world b){
    return a.data==b.data && a.player==b.player && a.hub==b.hub && a.slot==b.slot && a.mr==b.mr
        && a.quest==b.quest && a.state==b.state && a.category==b.category && a.village==b.village;
}
static int observe(struct gate *g,struct world w,uint64_t now){
    if(!g->epoch || !same(w,g->last)){
        g->since=now;g->last=w;
        if(!++g->epoch)g->epoch=1;
    }
    g->ready=allowed(w) && now>=g->since && now-g->since>=1200;
    return g->ready;
}
static int blank_slot(const unsigned char *s){
    if(get(s,DYES) || get(s,DYES+4) || get(s,LAYER_DYES) || get(s,LAYER_DYES+4))return 0;
    for(int j=0;j<5;j++)if(get(s,LAYERS+j*4)!=-1)return 0;
    for(int j=ITEMS;j<MODS+20;j+=4)if(get(s,j)!=-1)return 0;
    return !s[12];
}
// Storage order and ID are independent. Exclude every copy of a repeated ID.
// Only unused rows may have invalid IDs, and they are never write targets.
static __attribute__((noinline)) int safe_presets(const unsigned char *user,int destination){
    unsigned char count[SLOTS]={0};
    for(int i=0;i<SLOTS;i++){
        unsigned id=(unsigned)get(user+SETS+i*STRIDE,8);
        if(id<SLOTS)count[id]++;
    }
    for(int i=0;i<SLOTS;i++){
        const unsigned char *row=user+SETS+i*STRIDE;
        unsigned id=(unsigned)get(row,8);
        if(id<SLOTS && count[id]==1)continue;
        if(i==destination || !blank_slot(row))return 0;
        for(int j=13;j<ITEMS;j++)if(row[j])return 0;
    }
    return 1;
}
static int stage(struct ticket *t,const struct gate *g,const unsigned char *user,uint64_t now){
    t->valid=0;
    if(!g->ready || !allowed(g->last) || (uintptr_t)user!=g->last.data)return 0;
    memcpy(t->snapshot+WORN,user+WORN,36);
    memcpy(t->snapshot+TOOLS,user+TOOLS,TOOL_COUNT*ROW);
    memcpy(t->snapshot+BOX,user+BOX,GEAR*ROW);
    memcpy(t->snapshot+SETS,user+SETS,SLOTS*STRIDE);
    if(!safe_presets(t->snapshot,-1))return 0;
    t->at=now;t->epoch=g->epoch;t->valid=1;return 1;
}
static int valid_plan(const struct plan *p,const unsigned char *user){
    if((unsigned)p->destination>=SLOTS || p->eq[0]<0 || !safe_presets(user,p->destination))return 0;
    for(int i=0;i<9;i++){
        int n=p->eq[i];
        if(n < -1 || n >= (i<7?GEAR:TOOL_COUNT))return 0;
        if(n>=0 && i>=7){
            const unsigned char *r=user+TOOLS+n*ROW;
            if(get(r,24)!=3 || get(r,36)!=n)return 0;
        }
        if(n>=0 && i<7){
            const unsigned char *r=user+BOX+n*ROW;
            if(get(r,8)!=n || get(r,24)!=(i==0?1:i==6?2:0))return 0;
            if(i>0 && i<6 && get(r,32)!=i-1)return 0;
        }
        for(int j=0;j<3;j++){
            int z=p->gems[3*i+j];
            if(z < -1 || z>=404 || (z!=-1 && (n<0 || i==6)))return 0;
        }
    }
    if(p->eq[7]>=0 && p->eq[7]==p->eq[8])return 0;
    int kind=get(user+BOX+p->eq[0]*ROW,32);
    if((unsigned)kind>=14)return 0;
    if((unsigned)p->include_layers>1 || (unsigned)p->armor[0]>63 || (unsigned)p->overlay[0]>63 ||
        p->armor[1] || p->overlay[1])return 0;
    if(!p->include_layers)for(int j=0;j<8;j++)if(p->overlay[j])return 0;
    for(int i=0;i<5;i++){
        if(!p->include_layers && p->layers[i]!=-1)return 0;
        if(p->layers[i]<-1 || p->layers[i]>=4096 || p->parts[i]<-1 || p->parts[i]>=GEAR)return 0;
        if((kind==12 || kind==13) && p->parts[i]>15)return 0;
        if(kind!=12 && kind!=13 && !(kind==10 && i==0) && p->parts[i]!=-1)return 0;
    }
    if(kind==10 && (p->parts[0]<0 || get(user+BOX+p->parts[0]*ROW,24)!=4 ||
        get(user+BOX+p->parts[0]*ROW,8)!=p->parts[0]))return 0;
    for(int i=0;i<SLOTS;i++){
        const unsigned char *s=user+SETS+STRIDE*i;
        if(!memcmp(s+ITEMS,p->eq,sizeof p->eq) && !memcmp(s+JEWELS,p->gems,sizeof p->gems)
            && !memcmp(s+MODS,p->parts,sizeof p->parts))return 0;
        if(i==p->destination && !blank_slot(s))return 0;
    }
    return 1;
}
static void set_fields(unsigned char *dst,const unsigned char *src){
    memcpy(dst+12,src+12,16);
    memcpy(dst+ITEMS+4,src+ITEMS+4,MODS+20-ITEMS-4);
    memcpy(dst+DYES,src+DYES,32);
    memcpy(dst+LAYERS,src+LAYERS,20);
    memcpy(dst+LAYER_DYES,src+LAYER_DYES,32);
    put(dst,ITEMS,get(src,ITEMS));
}
static int unchanged(const struct ticket *t,const unsigned char *user){
    return !memcmp(t->snapshot+WORN,user+WORN,36) &&
        !memcmp(t->snapshot+TOOLS,user+TOOLS,TOOL_COUNT*ROW) &&
        !memcmp(t->snapshot+BOX,user+BOX,GEAR*ROW) &&
        !memcmp(t->snapshot+SETS,user+SETS,SLOTS*STRIDE);
}
// current returns 1 if allowed, 0 if locked but the same data is still valid,
// or -1 if the old pointer can no longer be used, including for rollback.
// Called only from the game window thread. A failed or interrupted request consumes the ticket.
static int apply(struct ticket *t,const struct gate *g,unsigned char *user,uint64_t now,
                 const struct plan *p,int (*current)(void)){
    if(!t->valid)return 0;
    t->valid=0;
    if(!g->ready || !allowed(g->last) || g->epoch!=t->epoch || (uintptr_t)user!=g->last.data ||
        now<t->at || now-t->at>5000 || current()!=1)return 0;
    if(!valid_plan(p,t->snapshot))return 0;
    unsigned char *s=user+SETS+STRIDE*p->destination;
    unsigned char *orig=t->snapshot+SETS+STRIDE*p->destination;
    unsigned char next[STRIDE];memcpy(next,orig,STRIDE);
    int n=p->destination+1;
    memcpy(next+12,"KitLink-000\0\0\0\0",16);
    next[20]=(unsigned char)('0'+n/100);next[21]=(unsigned char)('0'+n/10%10);next[22]=(unsigned char)('0'+n%10);
    memcpy(next+ITEMS,p->eq,sizeof p->eq);memcpy(next+JEWELS,p->gems,sizeof p->gems);
    memcpy(next+MODS,p->parts,sizeof p->parts);memcpy(next+DYES,p->armor,sizeof p->armor);
    if(p->include_layers){
        memcpy(next+LAYERS,p->layers,sizeof p->layers);
        memcpy(next+LAYER_DYES,p->overlay,sizeof p->overlay);
    }
    if(current()!=1 || !unchanged(t,user) || memcmp(s,orig,STRIDE))return 0;
    set_fields(s,next);
    int state=current();
    if(state<0 || memcmp(s,next,STRIDE))return 0;
    if(state==0){
        // Do not undo another writer's preset.
        if(!memcmp(s,next,STRIDE))set_fields(s,orig);
        return 0;
    }
    return 1;
}
