using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        static void TestPlay(string root)
        {
            var sequence=new[]{Response.Curious,Response.Curious,Response.Irritated,
                Response.Irritated,Response.Tantrum,Response.Scratch};
            var p=new Play();
            for (int i=0;i<5;i++)
            {
                p.Click(i*25000);
                Check(p.State==sequence[i],"Wrong reaction on click "+(i+1));
                if (i<4)
                {
                    p.Advance(1600);
                    Check(!p.Active,"Look did not end");
                }
            }
            p.Advance(600);
            p.Click(100600);
            Check(p.State==Response.Tantrum && p.Elapsed==600,"Interrupted jump");
            p.Advance(2500);
            Check(!p.Active,"Stuck in tantrum");
            p.EndSession();
            p.Click(100000+299999);
            Check(p.State==Response.Scratch,"Cooldown did not start on click five");
            p.Click(100000+300000);
            Check(p.State==Response.Curious,"Cooldown extended beyond exactly 5 minutes");

            p=new Play();
            for (int i=0;i<5;i++)
            {
                p.Click(i*30000);
                Check(p.State==sequence[i],"Exact 30 s should keep the chain");
                p.Advance(3200);
            }
            p=new Play();
            for (int i=0;i<4;i++) p.Click(i*1000);
            Check(p.State==Response.Irritated,"Fourth click");
            p.Click(33001);
            Check(p.State==Response.Curious,"30.001 s after fourth click still caused a tantrum");
            p.Click(34000);
            Check(p.State==Response.Curious,"New sequence must start with two curious looks");
            p.Click(35000);
            Check(p.State==Response.Irritated,"Third click after reset");
            p.Click(66000);
            Check(p.State==Response.Curious,"31 s gap did not reset the chain");

            var area=new Rectangle(-1920,-60,1920,1040);
            using (var clip=new Clip())
            foreach (int size in new[]{72,180,720})
            foreach (bool game in new[]{true,false})
            foreach (bool mirror in game ? new[]{true,false} : new[]{false})
            {
                clip.SetHeight(size);
                int width=clip.TravelSize.Width;
                var play=new Play();
                int now=0;
                foreach (Response expected in sequence)
                {
                    play.Click(now);
                    Check(play.State==expected,"Click sequence");
                    for(int t=0;t<3300 && play.Active;t+=50)
                    {
                        Point origin;
                        foreach (var feet in new[]{new Point(area.Left+width/2,area.Top+size),
                            new Point(area.Right-(width+1)/2,area.Bottom)})
                        {
                            Bitmap frame=clip.Act(play,game,feet,area,out origin,mirror);
                            Check(area.Contains(new Rectangle(origin,frame.Size)),play.Pose(game)+" off screen");
                            Check(frame.GetPixel(0,0).A==0,"Blocked transparent corner "+play.Pose(game));
                            Check(frame.GetPixel(feet.X-origin.X,feet.Y-origin.Y-size/2).A>210,
                                "No centered body "+play.Pose(game));
                        }
                        play.Advance(50);
                    }
                    Check(!play.Active,"Did not return to play");
                    now+=4000;
                }
            }
            Console.WriteLine("PASS 0/25/50/75/100 s, 30 vs 30.001 and 31 s gaps, 5 min, poses, transparent corners and screen edges");
            TestGameHunger(Path.Combine(root,"gaming"));
            TestPhoneHunger(Path.Combine(root,"phone-snack"),false);
            TestPhoneHunger(Path.Combine(root,"bedtime-snack"),true);
            TestPetClicks(Path.Combine(root,"click"));
        }

        static void TestPhoneHunger(string path,bool bedtime)
        {
            var bowl=TestBowl(path);
            var motion=new Motion();
            var life=new Routine(motion,new Random(13));
            var dining=new Dining(motion,life,bowl,new Random(7));
            var size=new Size(162,180);
            var area=new Rectangle(0,0,1920,1040);
            motion.Place(600,700,area,size);
            dining.Arrange(area,size,180);
            RunVisit(dining,-1);
            bowl.AddSnacks(10);
            // Run to the middle of a video or the instant just before sleep.
            for (int i=0;i<60*60000/40;i++)
            {
                life.Advance(40,180,size,area);
                if (motion.State==Activity.Phone && (bedtime ? life.Fatigue==1 :
                    motion.Elapsed>180000 && life.Pose==PhonePose.Swipe)) break;
            }
            Check(motion.State==Activity.Phone && (bedtime ? life.Fatigue==1 :
                motion.Elapsed>180000 && life.Pose==PhonePose.Swipe),"Missing phone phase");
            dining.SetInterval(10);
            Check(!dining.Advance(40,600000) && dining.Fullness==0,"Phone must use normal hunger rate");
            for (int i=0;i<130 && !dining.Active;i++)
            {
                if (!dining.Advance(40)) life.Advance(40,180,size,area);
                Check(motion.State!=Activity.Sleep,"Slept instead of eating");
            }
            Check(dining.Active && !life.Playing,"Still swiping after hunger");
            RunVisit(dining,10);
            Check(bowl.Count==0 && dining.Fullness==100,"Phone to meal");
            Check((motion.State==Activity.Sleep)==bedtime,"Wrong fatigue after meal");
            Console.WriteLine("PASS hunger interrupted phone / after meal: "+motion.State);
        }

        static void TestGameHunger(string path)
        {
            var bowl=TestBowl(path);
            var motion=new Motion();
            var life=new Routine(motion,new Random(42));
            var d=new Dining(motion,life,bowl,new Random(15));
            var bounds=new Size(162,180);
            var area=new Rectangle(0,0,1680,1024);
            motion.Place(1240,720,area,bounds);
            d.Arrange(area,bounds,180);
            RunVisit(d,-1);
            for(int i=0;i<1200 && !life.Playing;i++) life.Advance(40,180,bounds,area);
            Check(motion.State==Activity.Game,"Game not available automatically");
            d.SetInterval(10);
            d.Advance(40,300000);
            Check(Math.Abs(d.Fullness-50)<1e-8,"Game must use normal hunger rate");
            bowl.AddSnacks(10);
            for (int i=0;i<5;i++) life.Tap(i*500);
            Check(life.Interaction.State==Response.Tantrum,"Fifth tap while gaming");
            d.Advance(40,300000);
            for(int i=0;i<200 && !d.Active;i++)
            {
                if (!d.Advance(40)) life.Advance(40,180,bounds,area);
            }
            Check(d.Active && !life.Playing && !life.Interaction.Active,"Hungry pet stuck playing");
            RunVisit(d,10);
            Check(bowl.Count==0 && d.Fullness==100,"Game to meal");
            Console.WriteLine("PASS automatic game / 100% hunger / interrupted by meal after tantrum");
        }

        static void TestPetClicks(string path)
        {
            using (var pet=new PetWindow(new Preferences(Path.Combine(path,"height.txt")),SimulateRecycle))
            {
                pet.Show();
                Application.DoEvents();
                var motion=Member<Motion>(pet,"motion");
                var routine=Member<Routine>(pet,"routine");
                var play=routine.Interaction;
                var menu=Member<ContextMenuStrip>(pet,"menu");
                Unlock(pet);
                menu.Items.Find("DemoGame",true)[0].PerformClick();
                DragWindow(pet,-70,-40);
                Check(!play.Active && motion.State==Activity.Game,"Drag registered as tap");
                SendMouse(pet,0x201,1,55,50);
                SendMouse(pet,0x200,1,56,51);
                SendMouse(pet,0x202,0,56,51);
                Check(play.State==Response.Curious,"Small mouse jitter cancelled click");
                SendMouse(pet,0x203,1,55,50);
                SendMouse(pet,0x202,0,55,50);
                Check(play.State==Response.Curious && motion.State==Activity.Game,"Second click should be curious");
                DragWindow(pet,0,0);
                Check(play.State==Response.Irritated,"Third click should be angry");
                DragWindow(pet,-55,-30);
                DragWindow(pet,0,0);
                Check(play.State==Response.Irritated,"Fourth click should still be angry, drag does not count");
                DragWindow(pet,0,0);
                Check(play.State==Response.Tantrum,"No live tantrum on fifth click");
                PumpUntil(delegate { return play.Elapsed>540; },1700,"No live jump");
                Check(pet.Width>180,"No device trajectory");
                PumpUntil(delegate { return !play.Active; },4600,"Did not resume game");
                Check(motion.State==Activity.Game && pet.Width<180,"Missing game after jump");
                DragWindow(pet,0,0);
                Check(play.State==Response.Scratch && play.Pose(true)=="BackLow","Back scratch");
                pet.Switch(Activity.Phone);
                DragWindow(pet,0,0);
                Check(play.State==Response.Scratch && play.Pose(false)=="BellyUp","Cross-device cooldown");
                pet.Close();
            }
            Console.WriteLine("PASS window game menu / drag vs click / two curious, two angry, fifth tantrum / jump / shared cooldown");
        }
    }
}
