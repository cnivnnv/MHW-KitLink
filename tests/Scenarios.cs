using KitLink;
using static KitLink.Book;
using static KitLink.Layout;

static class Scenarios
{
    static Gear Item(int index, int category, int id, int level=0, int bug=-1){
        byte[] tuning=new byte[Gear.TuningSize];
        Array.Fill(tuning,(byte)0xff,19,12);
        return new(index,new Key(category,id),level,Blank(3),[bug,-1,-1,-1,-1],tuning);
    }
    public static Hunter Fresh(){
        var h=new Hunter{Rank=50};Array.Fill(h.Empty,true);
        h.GearBox.Add(4,Item(4,9,241));h.GearBox.Add(2,Item(2,0,527,3));
        h.GearBox.Add(30,Item(30,1,527,4));
        h.Current=h.FromCurrent([4,2,30,-1,-1,-1,-1,-1,-1,-1]);return h;
    }
    public static void Test(){
        var duplicates=Fresh();
        duplicates.Sets[7]=duplicates.Current;duplicates.Empty[7]=false;
        var before=Build.Export(duplicates,duplicates.Current);
        duplicates.GearBox[1]=Item(1,9,241);
        duplicates.GearBox[40]=Item(40,0,527,19);
        duplicates.Current=duplicates.FromCurrent([1,40,30,-1,-1,-1,-1,-1,-1,-1]);
        var reused=Match.Resolve(duplicates,before);
        Require(reused.Existing==7 && reused.Selected.Same(duplicates.Sets[7]!),"identical gear in a different box slot duplicated a preset");
        var extra=Build.Export(duplicates,duplicates.Current);
        extra.Jewels[5]=10;duplicates.Add(10);
        Require(Match.Resolve(duplicates,extra).Existing==-1,"jewel positions were ignored");
        foreach(int off in new[]{0,13,19,31,40}){
            duplicates.GearBox[4].Tuning[off]^=1;
            Require(Match.Resolve(duplicates,before).Existing==-1,"weapon tuning was ignored");
            duplicates.GearBox[4].Tuning[off]^=1;
        }
        var from=Fresh();
        var aside=Fresh();
        aside.Tools.Add(4,Item(4,21,4,1));
        aside.Tools[4].Jewels[0]=10;aside.Add(10);
        aside.Current=aside.FromCurrent([4,2,30,-1,-1,-1,-1,4,-1,-1]);
        var photo=Enumerable.Repeat(Key.Empty,10).ToArray();
        photo[1]=aside.GearBox[2].Key;
        var required=Blank(27);required[5]=10;
        var partial=Match.Resolve(aside,Build.Picture(photo,required,0));
        Require(partial.Selected.Jewels[21]==10 && partial.Selected.Jewels[5]==-1,"unspecified slots reserve decorations");
        var multiple=Fresh();
        multiple.GearBox[10]=Item(10,16,244,bug:-1);
        multiple.GearBox[15]=Item(15,16,244,bug:27);
        multiple.GearBox[27]=Item(27,22,65,bug:3);
        var stick=Enumerable.Repeat(Key.Empty,10).ToArray();stick[0]=multiple.GearBox[10].Key;
        var choice=Match.Resolve(multiple,Build.Picture(stick,Blank(27),0));
        Require(choice.Selected.Indices[0]==15 && choice.Selected.Indices[9]==27,"valid linked insect must win");
        from.GearBox[2].Jewels[0]=155;from.GearBox[2].Jewels[1]=155;
        from.GearBox[2].Jewels[2]=10;
        from.Tools[1]=Item(1,21,1,1);
        from.Tools[1].Jewels[0]=10;
        from.Current=from.FromCurrent([4,2,30,-1,-1,-1,-1,1,-1,-1]);
        Build share=Build.Decode(Build.Export(from,from.Current).Encode());
        var receiver=Fresh();
        receiver.GearBox.Remove(2);receiver.GearBox.Remove(30);
        receiver.GearBox[30]=Item(30,0,527,0); // same head in a different local slot
        receiver.GearBox[6]=Item(6,1,530,50); // head and torso cannot be confused
        receiver.GearBox[2]=Item(2,0,530,50);
        receiver.Tools[1]=Item(1,21,1);
        receiver.Current=receiver.FromCurrent([4,30,6,-1,-1,-1,-1,-1,-1,-1]);
        receiver.Add(155,1);receiver.Add(10,2);
        var p=Match.Resolve(receiver,share);
        Require(p.Selected.Indices[1]==30 && p.Selected.Indices[2]==-1,"armor type or level mismatch");
        Require(p.Selected.Jewels[3]==155 && p.Selected.Jewels[4]==-1 && p.Selected.Jewels[5]==10,"count or jewel slot mismatch");
        Require(p.Selected.Indices[7]==1 && p.Selected.Jewels[21]==-1,"unupgraded mantle should remain ungemmed");
        Require(p.Issues.Any(x=>x.Position==2) && p.Issues.Any(x=>x.Position==7),"missing details");
        receiver.GearBox[51]=Item(51,0,527,19);
        Require(Match.Resolve(receiver,share).Selected.Indices[1]==51,"duplicate or upgrade identity");
        receiver.GearBox[4].Tuning[13]=1;
        receiver.GearBox[17]=Item(17,9,241);
        Require(Match.Resolve(receiver,share).Selected.Indices[0]==17,"weapon augments");
        receiver.GearBox.Remove(17);
        Require(Match.Resolve(receiver,share).Issues.Any(x=>x.Position==0),"missing augment warning");
        from.GearBox[5]=Item(5,16,244,bug:9);from.GearBox[9]=Item(9,22,65,bug:3);
        from.Current=from.FromCurrent([5,2,30,-1,-1,-1,-1,-1,-1,9]);
        var bug=Build.Decode(Build.Export(from,from.Current).Encode());
        receiver.GearBox[3]=Item(3,16,244,bug:12);receiver.GearBox[12]=Item(12,22,65,bug:1);
        var noBug=Match.Resolve(receiver,bug);
        Require(noBug.Selected.Indices[0]==4 && noBug.Issues.Any(x=>x.Position==9),"wrong bug element");
        receiver.GearBox[70]=Item(70,22,65,bug:3);
        var named=Enumerable.Repeat(Key.Empty,10).ToArray();
        named[0]=new Key(16,244);named[9]=new Key(22,65);
        var refBug=Build.Decode(Build.Picture(named,Blank(27),0).Encode());
        Require(Match.Resolve(receiver,refBug).Selected.Indices[9]==12,"prefer the linked matching kinsect");
        named[9]=new Key(22,192);
        var unknown=Build.Picture(named,Blank(27),0);
        var kept=Match.Resolve(receiver,unknown);
        Require(kept.Selected.Indices[0]==4 && kept.Missing.Contains(named[9]),"missing insect keeps local weapon");
        receiver.GearBox[115]=Item(115,22,192,bug:4);
        var found=Match.Resolve(receiver,unknown);
        Require(found.Selected.Indices[9]==115 && found.Selected.Parts[0]==115,"use local kinsect index");
        named[0]=new Key(9,241);
        try{Build.Picture(named,Blank(27),0);throw new Exception("non-glaive kinsect accepted");}catch(InvalidDataException){}
        var ok=Match.Resolve(receiver,bug);
        Require(ok.Selected.Indices[0]==3 && ok.Selected.Indices[9]==70 && ok.Selected.Parts[0]==70,"foreign bug index");
        var bytes=Frame.Create(receiver);NativeSet.Commit(bytes,receiver,ok);Require(Frame.Read(bytes,receiver,ok.Destination).Same(ok.Selected),"registered layout");
        from.GearBox[5]=Item(5,18,226) with{Parts=[0,0,0,3,6]};
        from.Current=from.FromCurrent([5,2,30,-1,-1,-1,-1,-1,-1,-1]);
        var gun=Build.Decode(Build.Export(from,from.Current).Encode());
        receiver.GearBox[6]=Item(6,18,226);
        var fallback=Match.Resolve(receiver,gun);
        Require(fallback.Selected.Parts.SequenceEqual(receiver.GearBox[6].Parts) && fallback.Issues.Any(i=>i.Detail.Contains("弩枪")),"unsupported gun config");
        receiver.Sets[5]=fallback.Selected with{Parts=[..gun.Mods]};
        Require(Match.Resolve(receiver,gun).Selected.Parts.SequenceEqual(gun.Mods),"locally witnessed bowgun parts");
        Console.WriteLine("independent inventory tests PASS");
    }
}
