using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.GameData.Characters;

namespace BeyondTheWalls;

public sealed partial class ModEntry
{
    private sealed record Villager(Person Profile,IContentPack Owner,Companion? Member,Point Home,string Label)
    {
        public NPC? Actor;
        public Point? WalkStart;
        public string Sprite => Member?.Data.Sprite ?? "visitor";
        public string Portrait => Member==null?"portrait":Sprite+"-portrait";
        public string Name => Profile.Name;
    }

    private readonly Dictionary<string,Villager> people=new();

    private void LoadPeople()
    {
        if (resident==null) return;
        foreach (var owner in companions.Values.Select(m=>m.Owner).Prepend(resident).Distinct())
        {
            if (!owner.HasFile("people.json")) continue;
            try
            {
                var batch=new List<Villager>();
                foreach (var profile in owner.ReadJsonFile<Person[]>("people.json")!)
                {
                    profile.Validate();
                    var member=companions.GetValueOrDefault(profile.Role);
                    if (member==null ? owner!=resident || profile.Role!=ResidentId || schedule.HighResolution : member.Owner!=owner)
                        throw new InvalidDataException("Unknown role "+profile.Role);
                    if (people.ContainsKey(profile.Role) || people.Values.Concat(batch).Any(p=>
                        p.Profile.Role==profile.Role || p.Name.Equals(profile.Name,StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidDataException("Duplicate villager "+profile.Id);
                    batch.Add(new(profile,owner,member,member?.Tile??new Point(schedule.MorningX,12),member?.Text("name")??ResidentName));
                }
                foreach (var entry in batch) people.Add(entry.Profile.Role,entry);
            }
            catch (Exception ex)
            {
                Monitor.Log($"Social profiles disabled for {owner.Manifest.UniqueID}: {ex.Message}",LogLevel.Warn);
            }
        }
        if (people.Count==0) return;
        Helper.GameContent.InvalidateCache("Data/Characters");
        Helper.GameContent.InvalidateCache("Data/NPCGiftTastes");
    }

    private void PeopleAssets(object? sender,AssetRequestedEventArgs e)
    {
        if (people.Count==0) return;
        var key=e.NameWithoutLocale;
        if (key.IsEquivalentTo(EggDay) && PlayingSolo)
            e.Edit(asset=>AddFestivalGuests(asset.AsDictionary<string,string>().Data));
        if (key.IsEquivalentTo("Data/Characters"))
            e.Edit(asset=>{
                var data=asset.AsDictionary<string,CharacterData>().Data;
                foreach (var p in people.Values)
                {
                    data[p.Name]=new CharacterData {
                        DisplayName=p.Label, Gender=p.Profile.Female?Gender.Female:Gender.Male,
                        Age=NpcAge.Teen, CanBeRomanced=false, CanReceiveGifts=true, Breather=false,
                        BirthSeason=(Season)p.Profile.Season, BirthDay=p.Profile.Day,
                        Calendar=CalendarBehavior.HiddenUntilMet, SocialTab=SocialTabBehavior.HiddenUntilMet,
                        SpawnIfMissing=false, IntroductionsQuest=false, PerfectionScore=false,
                        CanVisitIsland="FALSE", WinterStarParticipant="FALSE", ItemDeliveryQuests="FALSE",
                        EndSlideShow=EndSlideShowBehavior.Hidden, FlowerDanceCanDance=false,
                        Home=new() { new CharacterHomeData { Id="Camp",Location=Camp,Tile=p.Home,Direction="down" } }
                    };
                }
            });
        else if (key.IsEquivalentTo("Data/NPCGiftTastes"))
            e.Edit(asset=>{
                var tastes=asset.AsDictionary<string,string>().Data;
                foreach (var p in people.Values)
                    tastes[p.Name]=p.Profile.GiftData(T("npc.like"),T("npc.dislike"),T("npc.hate"),T("npc.neutral"));
            });
        else if (key.StartsWith("Characters/") || key.StartsWith("Portraits/"))
        {
            foreach (var p in people.Values)
            {
                bool portrait=key.IsEquivalentTo("Portraits/"+p.Name);
                if (portrait || key.IsEquivalentTo("Characters/"+p.Name))
                    e.LoadFrom(()=>p.Owner.ModContent.Load<Texture2D>("assets/"+(portrait?p.Portrait:p.Sprite)+".png"),AssetLoadPriority.Exclusive);
                else if (key.IsEquivalentTo("Characters/Dialogue/"+p.Name))
                    e.LoadFrom(()=>new Dictionary<string,string>{{"Introduction",p.Profile.Chat},{"Mon",p.Profile.Chat}},AssetLoadPriority.Exclusive);
                else if (key.IsEquivalentTo("Characters/schedules/"+p.Name))
                    e.LoadFrom(()=>new Dictionary<string,string>(),AssetLoadPriority.Exclusive);
            }
        }
    }

    private bool Native(NPC actor) => people.Values.Any(p=>p.Actor==actor);

    // Vanilla owns friendships. The current day's instances are rebuilt after each save.
    private void EndPeople()
    {
        foreach (var p in people.Values)
        {
            if (p.Actor is NPC actor) actor.currentLocation?.characters.Remove(actor);
            p.Actor=null;
            p.WalkStart=null;
        }
    }

    private void SyncPeople()
    {
        if (!PlayingSolo || state==null || calendar==null || gatheringActors.Count!=0) return;
        foreach (var p in people.Values)
        {
            var guest=p.Member?.Data;
            if (!p.Profile.Known(state,ResidentId,guest)) continue;
            if (p.Actor==null)
            {
                Game1.AddCharacterIfNecessary(p.Name,true);
                var npc=Game1.getCharacterFromName(p.Name);
                if (npc==null) { Monitor.LogOnce("Could not place "+p.Name,LogLevel.Warn); continue; }
                npc.farmerPassesThrough=true;
                npc.AllowDynamicAppearance=false;
                npc.displayName=p.Label;
                npc.ignoreScheduleToday=true;
                p.Actor=npc;
                if (!Game1.player.friendshipData.ContainsKey(p.Name)) Game1.player.friendshipData.Add(p.Name,new Friendship());
            }
            bool present=guest==null?state.Present(Progress.Courier,Today) && state.Present(ResidentId,Today)
                : !Festival(Today) && calendar.Present(guest,Today) && guest.Present(Game1.timeOfDay);
            var actor=p.Actor;
            if (VisitValley(p,guest==null?present:calendar.Present(guest,Today))) continue;
            if (actor.IsInvisible && present)
            {
                actor.faceDirection(2);
                actor.Sprite.CurrentFrame=0;
            }
            actor.IsInvisible=!present;
            if (guest==null)
            {
                if (visitor!=null && visitor!=actor) RemoveCourier();
                if (visitor!=actor || !present) actor.Position=present?new Vector2(TargetX(),12)*64:new Vector2(-512,-512);
                visitor=present && Game1.currentLocation.Name==Camp?actor:null;
            }
            else
            {
                actor.Position=present?p.Home.ToVector2()*64:new Vector2(-512,-512);
                p.Member!.Actor=present && Game1.currentLocation.Name==Camp?actor:null;
            }
        }
    }

    private void SocialAction(NPC actor,Action talk)
    {
        var person=people.Values.FirstOrDefault(p=>p.Actor==actor);
        if (person==null) { talk(); return; }
        var who=Game1.player;
        void Chat()
        {
            actor.grantConversationFriendship(who);
            string flag=ModManifest.UniqueID+"/hearts/"+person.Profile.Id;
            if (who.getFriendshipHeartLevelForNPC(actor.Name)<2 || who.modData.ContainsKey(flag))
            { talk(); return; }
            void Play(int index)
            {
                if (index==person.Profile.Heart.Length)
                {
                    who.modData[flag]="2";
                    return;
                }
                Game1.DrawDialogue(new Dialogue(actor,null,person.Profile.Heart[index]));
                pending=()=>Play(index+1);
            }
            Game1.currentLocation.createQuestionDialogue(T("npc.story"),new[] {
                new Response("Chat",T("npc.talk")),new Response("Story",T("npc.listen"))
            },(_,choice)=>pending=()=>{ if (choice=="Story") Play(0); else if (choice=="Chat") talk(); },actor);
        }
        FaceFarmer(actor);
        actor.Portrait=person.Member?.Faces[0]??ResidentTexture("portrait");
        var item=who.ActiveObject;
        if (item==null || item.questItem.Value || !item.canBeGivenAsGift() || !actor.CanReceiveGifts()) { Chat(); return; }
        // Carrying a request item must never silently turn a delivery into a gift.
        Game1.currentLocation.createQuestionDialogue(person.Label+"　"+item.DisplayName,new[] {
            new Response("Chat",T("npc.talk")),new Response("Gift",T("npc.give")),new Response("Later",T("later"))
        },(_,choice)=>pending=()=>{
            if (choice=="Chat") Chat();
            else if (choice=="Gift" && who.ActiveObject==item && item.Stack>0 && !item.questItem.Value
                && actor.currentLocation==Game1.currentLocation && !actor.IsInvisible && actor.CanReceiveGifts())
                actor.tryToReceiveActiveObject(who,false);
        },actor);
    }
}
