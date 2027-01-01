using System.Numerics;

namespace BeyondTheWalls;

// Same units as the playable yard design. One tile is 16 px; Z is height above the ground.
internal readonly record struct TrainingDeck(float X,float Y,float Height,float Span)
{
    public Vector3 Ring(int side) => new(X+(side==0?-Span:Span),Y,Height+45);
    public bool Over(Vector3 p) => MathF.Abs(p.X-X)<=28 && MathF.Abs(p.Y-Y)<=11;
}

internal readonly record struct FlightInput(float X,float Y,bool Boost=false,bool Brake=false);

// A demonstration only operates the same two hooks as the player.
internal sealed class TrainingDemo
{
    private int wait=42,ready;
    private bool descending;

    public bool Step(TrainingFlight f)
    {
        if (wait>0) { wait--; return true; }
        if (f.Complete) return false;
        if (descending)
        {
            if (!f.Active) return false;
            if (f.OnDeck) { descending=false; wait=42; }
        }
        else if (!f.Linked)
        {
            f.Hook(0,f.Stage*2);
            f.Hook(1,f.Stage*2+1);
        }
        else if (!f.ReleaseNow) ready=0;
        else if (++ready>=32)
        {
            f.Release(0);
            f.Release(1);
            ready=0;
            descending=true;
        }
        return true;
    }
}

internal sealed class TrainingFlight
{
    public const string Location="Timi0v0_BTW_Training";
    public static readonly TrainingDeck[] Decks={new(240,110,16,46),new(363,189,24,41),new(117,189,24,41)};
    public static Vector3 Ring(int index) => Decks[index/2].Ring(index%2);
    public static int Aim(float x,float y)
    {
        for (int i=0;i<Decks.Length*2;i++)
        {
            var a=Ring(i);
            if (Vector2.DistanceSquared(new(a.X,a.Y-a.Z),new(x,y))<=16*16) return i;
        }
        return -1;
    }

    private struct Body
    {
        public Vector3 Position,Velocity;
        public bool Ground;
    }

    private Body body;
    public Vector3 Position => body.Position;
    public Vector3 Landing { get; private set; }
    public int Stage { get; private set; }
    public float Gas { get; private set; }=100;
    public bool Burning { get; private set; }
    public bool ReleaseNow { get; private set; }
    public int Left { get; private set; }=-1;
    public int Right { get; private set; }=-1;
    public bool Linked => Left>=0 || Right>=0;
    public bool Active => Linked || Position.Z>0;
    public bool OnDeck => body.Ground && Position.Z>0;
    public bool Complete => Stage==Decks.Length;

    public TrainingFlight(float x,float y) => Stand(x,y);
    public void Stand(float x,float y)
    {
        body=new Body { Position=new(x,y,0),Ground=true };
        ReleaseNow=Burning=false;
        Landing=Position;
    }

    public bool Hook(int side,int ring)
    {
        if (side is not (0 or 1) || ring<0 || ring>=Decks.Length*2 || ring==(side==0?Right:Left)) return false;
        if (side==0) Left=ring;
        else Right=ring;
        return true;
    }

    public void Release(int side)
    {
        if (side==0) Left=-1;
        else Right=-1;
    }

    // SMAPI ticks at 60 Hz. Use two fixed steps so the predictor and actual descent agree.
    public void Tick(FlightInput input)
    {
        for (int step=0;step<2;step++)
        {
            Burning=Linked && input.Boost && !input.Brake && Gas>0;
            if (Burning) Gas=Math.Max(0,Gas-32*Dt);
            else if (!Linked && body.Ground) Gas=Math.Min(100,Gas+38*Dt);
            if (!Active) continue;
            int deck=Integrate(ref body,Left,Right,input,Burning);
            if (!Linked && deck==Stage) Stage++;
        }
        var prediction=body;
        for (int i=0;i<240 && !prediction.Ground;i++)
            Integrate(ref prediction,-1,-1,default,false);
        Landing=prediction.Position;
        ReleaseNow=false;
        if (Linked && !Complete)
        {
            var d=Decks[Stage];
            ReleaseNow=d.Over(Position) && Position.Z>d.Height && Landing.Z==d.Height
                && Math.Abs(Landing.X-d.X)<20 && Math.Abs(Landing.Y-d.Y)<7
                && Math.Abs(body.Velocity.X)<43 && Math.Abs(body.Velocity.Y)<22;
        }
    }

    private const float Dt=1f/120;
    private static Vector3 Pull(Body b,int ring,bool boost)
    {
        if (ring<0) return Vector3.Zero;
        var delta=Ring(ring)-b.Position-new Vector3(0,0,6);
        float length=Math.Max(1,delta.Length());
        var direction=delta/length;
        float tension=Math.Clamp((length-29)*13-Vector3.Dot(direction,b.Velocity)*3.4f,0,530);
        return direction*(tension+(boost?210:0));
    }

    private static int Integrate(ref Body b,int left,int right,FlightInput input,bool boost)
    {
        int count=(left>=0?1:0)+(right>=0?1:0);
        var force=Pull(b,left,boost)+Pull(b,right,boost);
        var direction=new Vector2(input.X,input.Y);
        if (direction.LengthSquared()>1) direction=Vector2.Normalize(direction);
        bool walking=count==0 && b.Ground;
        float drag=input.Brake || walking?11:count==2?3.3f:count==1?1.25f:.65f;
        var v=new Vector2(b.Velocity.X,b.Velocity.Y);
        v+=(direction*(walking?610:count>0?195:120)+new Vector2(force.X,force.Y)-v*drag)*Dt;
        v/=Math.Max(1,v.Length()/(boost?218:154));
        float vz=count>0 && b.Ground?56:b.Velocity.Z;
        vz=Math.Clamp(vz+(force.Z-150-vz*(count>0?3.5f:input.Brake?5:.65f))*Dt,-132,124);
        b.Velocity=new Vector3(v,vz);
        float previous=b.Position.Z;
        b.Position+=b.Velocity*Dt;
        ref var p=ref b.Position;
        if (p.X<55 || p.X>425) { p.X=Math.Clamp(p.X,55,425); b.Velocity.X=0; }
        if (p.Y<90 || p.Y>235) { p.Y=Math.Clamp(p.Y,90,235); b.Velocity.Y=0; }
        if (p.Z>p.Y-30) { p.Z=p.Y-30; b.Velocity.Z=Math.Min(0,b.Velocity.Z); }
        // Catch a deck only from above. Walking below it must not count as a landing.
        int deck=-1;
        for (int i=0;i<Decks.Length;i++)
        {
            var d=Decks[i];
            if (!d.Over(p) || previous<d.Height || p.Z>d.Height) continue;
            deck=i;
            break;
        }
        b.Ground=deck>=0 || p.Z<=0;
        if (b.Ground)
        {
            p.Z=deck<0?0:Decks[deck].Height;
            b.Velocity.Z=0;
        }
        return deck;
    }
}
