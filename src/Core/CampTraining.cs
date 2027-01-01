using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private bool trainingReady;
    private Texture2D? trainingTower,trainingSign;
    private TrainingFlight? flight;
    private sealed record Practice(TrainingFlight Flight,Vector2 Position,Vector2 Safe,int Facing,TrainingDemo Demo);
    private Practice? practice;
    private Vector2 trainingSafe;
    private SButton? leftControl,rightControl;
    private bool trainingBoost;
    private static readonly Vector2 TrainingStart=new(15,14);
    private static readonly Vector2 TrainingReturn=new(8,14);

    private void PrepareTraining()
    {
        if (!new[]{"Training.tmx","Training.png","TrainingTower.png"}.All(f=>pack.HasFile("assets/"+f)))
        {
            Monitor.Log("Training field missing. West entrance disabled.",LogLevel.Warn);
            return;
        }
        trainingReady=true;
        Helper.Events.GameLoop.GameLaunched+=(_,_)=> {
            try
            {
                trainingTower=Texture("TrainingTower");
                trainingSign=Texture("Decorations/Sign");
            }
            catch (Exception ex)
            {
                trainingReady=false;
                Monitor.Log($"Training field disabled: {ex.Message}",LogLevel.Warn);
            }
        };
    }

    private bool WalkToTraining()
    {
        if (!trainingReady || Game1.currentLocation.Name!=Camp || Game1.fadeToBlack || Game1.eventUp) return false;
        var p=Game1.player;
        if (p.TilePoint.X!=4 || p.TilePoint.Y is <12 or >14) return false;
        if (p.mount!=null)
        {
            p.setTileLocation(TrainingReturn);
            Game1.showGlobalMessage(T("flight.horse"));
            return true;
        }
        if (Game1.getLocationFromName(TrainingFlight.Location)==null)
        {
            trainingReady=false;
            p.setTileLocation(TrainingReturn);
            Game1.showGlobalMessage(FieldText("missing"));
            return true;
        }
        Game1.warpFarmer(TrainingFlight.Location,(int)TrainingStart.X,(int)TrainingStart.Y,0);
        return true;
    }

    private void BeginTraining()
    {
        practice=null;
        Game1.player.Halt();
        Game1.player.setTileLocation(TrainingStart);
        Game1.player.faceDirection(0);
        trainingSafe=Game1.player.Position;
        flight=new TrainingFlight(Game1.player.StandingPixel.X/4f,Game1.player.StandingPixel.Y/4f);
        ClearFlightInput();
    }

    private void ToggleDemo()
    {
        var p=Game1.player;
        ClearFlightInput();
        if (practice is { } saved)
        {
            practice=null;
            flight=saved.Flight;
            trainingSafe=saved.Safe;
            p.Halt();
            p.Position=saved.Position;
            p.faceDirection(saved.Facing);
        }
        else
        {
            var paused=new Practice(flight!,p.Position,trainingSafe,p.FacingDirection,new TrainingDemo());
            BeginTraining();
            practice=paused;
        }
    }

    private void ClearFlightInput()
    {
        leftControl=rightControl=null;
        trainingBoost=false;
        flight?.Release(0);
        flight?.Release(1);
    }

    private void EndTraining()
    {
        RestoreLift();
        ClearFlightInput();
        flight=null;
        practice=null;
    }

    private void ReleaseTrainingButton(SButton key)
    {
        if (flight==null) return;
        if (leftControl==key) { flight.Release(0); leftControl=null; }
        if (rightControl==key) { flight.Release(1); rightControl=null; }
        if (key==SButton.Space) trainingBoost=false;
    }

    private bool TrainingButton(SButton key,Vector2 cursor)
    {
        if (flight==null || Game1.fadeToBlack || Game1.eventUp) return false;
        if (key==SButton.F6) { ToggleDemo(); return true; }
        if (key==SButton.R) { BeginTraining(); return true; }
        if (practice!=null)
            return key is SButton.Q or SButton.E or SButton.MouseLeft or SButton.MouseRight or SButton.Space;
        if (key==SButton.Space) { trainingBoost=true; return true; }
        if (key is not (SButton.Q or SButton.E or SButton.MouseLeft or SButton.MouseRight)) return false;
        if (!flight.Active)
        {
            var farmer=Game1.player;
            if (farmer.TilePoint.Y>=15) return true;
            trainingSafe=farmer.Position;
            flight.Stand(farmer.StandingPixel.X/4f,farmer.StandingPixel.Y/4f);
        }
        int side=key is SButton.Q or SButton.MouseLeft?0:1;
        int ring=key is SButton.Q or SButton.E ? flight.Stage%TrainingFlight.Decks.Length*2+side :
            TrainingFlight.Aim(cursor.X/4,cursor.Y/4);
        if (flight.Hook(side,ring))
        {
            if (side==0) leftControl=key;
            else rightControl=key;
        }
        else Game1.showGlobalMessage(T("flight.aim"));
        return true;
    }

    private void UpdateTraining()
    {
        if (!Context.IsWorldReady || !PlayingSolo || Game1.currentLocation.Name!=TrainingFlight.Location)
        {
            EndTraining();
            return;
        }
        var p=Game1.player;
        if (!Context.IsPlayerFree || Game1.fadeToBlack || Game1.eventUp || !Game1.game1.IsActive)
        {
            if (practice!=null) ToggleDemo();
            if (flight!.Active && !flight.OnDeck)
            {
                p.Position=trainingSafe;
                flight.Stand(p.StandingPixel.X/4f,p.StandingPixel.Y/4f);
            }
            ClearFlightInput();
            return;
        }
        var f=flight!;
        if (practice!=null && !practice.Demo.Step(f))
        {
            ToggleDemo();
            return;
        }
        if (!f.Active && practice==null)
        {
            if (p.TilePoint.Y>=16 && p.TilePoint.X is 14 or 15)
            {
                Game1.warpFarmer(Camp,(int)TrainingReturn.X,(int)TrainingReturn.Y,1);
                return;
            }
            // Vanilla movement owns walking and the exit. Only take over during a flight.
            trainingSafe=p.Position;
            f.Stand(p.StandingPixel.X/4f,p.StandingPixel.Y/4f);
            f.Tick(default);
            return;
        }
        bool Down(SButton button) => Helper.Input.IsDown(button);
        float Axis(SButton a,SButton b) => (Down(a)?1:0)-(Down(b)?1:0);
        var input=practice!=null?default:new FlightInput(Axis(SButton.D,SButton.A),Axis(SButton.S,SButton.W),trainingBoost,
            Down(SButton.LeftShift)||Down(SButton.RightShift));
        int previous=f.Stage;
        var before=f.Position;
        f.Tick(input);
        p.Halt();
        var delta=f.Position-before;
        if (Math.Abs(delta.X)+Math.Abs(delta.Y)>.35f)
            p.faceDirection(Math.Abs(delta.X)>Math.Abs(delta.Y)?(delta.X>0?1:3):(delta.Y>0?2:0));
        var dest=new Vector2(MathF.Round(f.Position.X*4),MathF.Round(f.Position.Y*4));
        p.Position+=dest-p.StandingPixel.ToVector2();
        if (!f.Active)
        {
            var bounds=p.GetBoundingBox();
            var walls=Game1.currentLocation.Map.GetLayer("Buildings");
            for (int x=bounds.Left/64;x<=(bounds.Right-1)/64;x++)
                for (int y=bounds.Top/64;y<=(bounds.Bottom-1)/64;y++)
                    if (walls.Tiles[x,y]!=null)
                    {
                        p.Position=trainingSafe;
                        f.Stand(p.StandingPixel.X/4f,p.StandingPixel.Y/4f);
                        Game1.showGlobalMessage(T("flight.safe"));
                        return;
                    }
            trainingSafe=p.Position;
        }
        if (previous!=f.Stage) Game1.playSound(f.Complete?"reward":"coin");
    }
}
