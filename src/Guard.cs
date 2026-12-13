namespace KitLink;

// Gate changes invalidate pending operations, even if a player quickly returns to the same hub.
internal sealed class Guard
{
    int location=-1;
    long since;
    volatile bool blocked;
    volatile bool ready;
    public bool Ready=>ready && !blocked;
    public static bool Hub(int map)=>map is 301 or 302 or 303 or 305 or 306;
    public void Transition(bool inQuest){
        blocked=inQuest;ready=false;Interlocked.Exchange(ref location,-1);
    }
    public bool Observe(int map,int? quest,bool player,long now){
        bool was=Ready;
        if(!Hub(map)||quest!=-1||!player||blocked){
            ready=false;location=-1;
        }else if(location!=map){
            location=map;since=now;ready=false;
        }else if(now-since>=1200)ready=true;
        return was && !Ready;
    }
    public void Check(int map,int? quest,bool player){
        Book.Require(Ready && map==location && Hub(map) && quest==-1 && player,"仅可在未接任务、读图完成的据点登记。请返回据点重新读取。");
    }
}
