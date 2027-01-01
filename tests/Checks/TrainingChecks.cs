using System.Numerics;
using System.Xml.Linq;
using BeyondTheWalls;

internal static class TrainingChecks
{
    public static void Run(Action<bool,string> check)
    {
        const string path="content/Base/assets/";
        var map=XDocument.Load(path+"Training.tmx").Root!;
        check((int)map.Attribute("width")! == 30 && (int)map.Attribute("height")! == 18 &&
            map.Elements("tileset").All(s=>File.Exists(path+s.Element("image")!.Attribute("source")!.Value)),
            "yard map and textures");
        var walls=map.Elements("layer").Single(l=>l.Attribute("name")!.Value=="Buildings")
            .Element("data")!.Value.Split(',').Select(int.Parse).ToArray();
        bool Free(int x,int y) => walls[y*30+x]==0;
        check(Free(15,14) && Free(15,15) && Free(15,16) && !Free(15,17),"south exit behind spawn");
        for(int i=0;i<6;i++)
        {
            var a=TrainingFlight.Ring(i);
            check(TrainingFlight.Aim(a.X,a.Y-a.Z)==i && !Free((int)a.X/16,(int)a.Y/16),"ring and solid footing "+i);
        }
        var f=new TrainingFlight(248,232);
        check(TrainingFlight.Aim(0,0)==-1 && !f.Hook(0,6) && !f.Hook(1,-1),"reject invalid hooks");
        check(f.Hook(0,0) && !f.Hook(1,0),"independent rings required");
        for(int i=0;i<240;i++) f.Tick(new(1,0,true));
        check(f.Gas==0 && !f.Burning && f.Linked && f.Position.Z>0,"empty tank retains cable");
        f.Release(0);
        for(int i=0;i<300;i++) f.Tick(default);
        check(!f.Linked && f.Gas==100,"automatic refill after landing");
        foreach (var delay in new[]{0,3,6,9,12,18,30,45})
        {
            f=new TrainingFlight(248,232);
            for(int i=0;i<3;i++)
            {
                check(f.Hook(0,i*2) && f.Hook(1,i*2+1),"attach pair");
                for(int j=0;j<360 && !f.ReleaseNow;j++) f.Tick(default);
                check(f.ReleaseNow && f.Stage==i,"wait for predicted touchdown");
                for(int j=0;j<delay;j++) f.Tick(default);
                var prediction=f.Landing;
                f.Release(0);
                f.Release(1);
                for(int j=0;j<120 && !f.OnDeck;j++) f.Tick(default);
                check(f.OnDeck && f.Stage==i+1 && Vector3.Distance(prediction,f.Position)<1.5f,
                    "platform "+i+" prediction, release delay "+delay);
            }
            check(f.Complete && f.Gas==100,"complete without boost");
        }
        f=new TrainingFlight(240,110);
        for(int i=0;i<60;i++) f.Tick(default);
        check(f.Stage==0 && !f.OnDeck,"walking underneath is not a landing");
        f.Hook(0,2); f.Hook(1,3);
        for(int i=0;i<180;i++) f.Tick(default);
        f.Release(0); f.Release(1);
        for(int i=0;i<80;i++) f.Tick(default);
        check(f.Stage==0 && f.OnDeck,"out of order landing does not skip north");
        for(int i=0;i<80;i++) f.Tick(new(0,1));
        check(!f.Active,"walking off a platform hands back control");
        f=new TrainingFlight(248,236);
        var demo=new TrainingDemo();
        int ticks=0;
        while (ticks++<1200 && demo.Step(f)) f.Tick(default);
        check(ticks<1200 && f.OnDeck && f.Complete && !f.Linked && f.Gas==100,
            "demo flies all three legs and exits on its own");
    }
}
