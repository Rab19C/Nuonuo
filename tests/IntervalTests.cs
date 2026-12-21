using System;
using System.IO;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        static void TestInterval(string root)
        {
            var now=DateTime.UtcNow;
            string path=Path.Combine(root,"interval");
            Directory.CreateDirectory(path);
            var h=new Hunger(path,now);
            Check(h.IntervalMinutes==60 && h.Fullness==100,"Default interval");
            h.Advance(3599999,Activity.Idle);
            Check(h.Fullness>0,"Hungry before one hour");
            h.Advance(1,Activity.Idle);
            Check(h.Fullness==0 && h.MinutesEmpty==0,"Not hungry after one hour");
            h=new Hunger(path,now);
            h.Advance(10*60000,Activity.Phone);
            h.Advance(15*60000,Activity.Game);
            h.Advance(5*60000,Activity.Walk);
            Check(Math.Abs(h.Fullness-50)<1e-8,"Playing and walking must use the same hunger rate");
            h.Advance(15*60000-1,Activity.Sleep);
            Check(h.Fullness>0,"Hungry before 15 min of sleep after 30 min awake");
            h.Advance(1,Activity.Sleep);
            Check(h.Fullness==0 && !h.Collapsed,"Mixed interval");
            h=new Hunger(path,now);
            h.Advance(3599999,Activity.Phone);
            Check(h.Fullness>0,"Early phone hunger");
            h.Advance(1,Activity.Phone);
            Check(h.Fullness==0,"Phone hunger should take 60 minutes");
            h.Advance(3599999,Activity.Sleep);
            Check(!h.Collapsed,"Sleep sped up empty clock");
            h.Advance(1,Activity.Phone);
            Check(h.Collapsed,"Phone changed collapse time");
            h=new Hunger(path,now);
            h.Advance(1800000,Activity.Idle);
            h.SetInterval(17);
            Check(h.Fullness==50,"Setting changed stored energy");
            h.Save(now);
            var later=new Hunger(path,now.AddSeconds(510));
            Check(later.Fullness==0 && later.MinutesEmpty==0 && later.IntervalMinutes==17,"Saved custom interval");
            later.SetInterval(1);
            later.Advance(59*60000,Activity.Phone);
            later.SetInterval(1440);
            Check(!later.Collapsed && later.MinutesEmpty==59,"Changing interval reset empty time");
            later.Advance(60000,Activity.Idle);
            Check(later.Collapsed,"Custom changed 60 min after hunger");
            File.WriteAllText(Path.Combine(path,"hunger-interval.txt"),"0");
            File.WriteAllText(Path.Combine(path,"hunger-v4.txt"),now.Ticks+"|300000|0|0|5");
            h=new Hunger(path,now);
            Check(h.Fullness==50 && h.IntervalMinutes==60 && h.RecoveryLeft==5,"v4 save compatibility");
            var bowl=TestBowl(Path.Combine(root,"rates"));
            var motion=new Motion();
            var life=new Routine(motion,new Random(1));
            var dining=new Dining(motion,life,bowl,new Random(2));
            dining.SetInterval(10);
            motion.Change(Activity.Phone);
            dining.Advance(40,300000);
            Check(Math.Abs(dining.Fullness-50)<1e-8,"Live phone rate");
            life.Manual(Activity.Phone);
            dining.Advance(40,300000);
            life.Resume(true);
            dining.Advance(40,300000);
            Check(Math.Abs(dining.Fullness-50)<1e-8,"Preview consumed food");
            Console.WriteLine("PASS hunger: 60 min awake including play, 2x sleep, custom intervals, offline, v4 migration, fixed collapse");
            TestFirstHour(Path.Combine(root,"first-hour"));
        }

        static void TestFirstHour(string root)
        {
            var bowl=TestBowl(root);
            bowl.Remember(new System.Drawing.Point(800,600));
            bowl.AddSnacks(10);
            var motion=new Motion();
            var life=new Routine(motion,new Random(12));
            var dining=new Dining(motion,life,bowl,new Random(9));
            var bounds=new System.Drawing.Rectangle(0,0,1920,1040);
            var size=new System.Drawing.Size(162,180);
            motion.Place(500,600,bounds,size);
            dining.Arrange(bounds,size,180);
            int slept=0, firstSleep=0, time=0;
            while (time<60*60000 && !dining.Active)
            {
                if (motion.State==Activity.Sleep)
                {
                    if (firstSleep==0) firstSleep=time;
                    slept+=40;
                }
                if (!dining.Advance(40)) life.Advance(40,180,size,bounds);
                time+=40;
                if (time<59*60000) Check(dining.Fullness>0,"Early meal while playing");
            }
            Check(firstSleep>46*60000 && firstSleep<47*60000 && slept==60000,"Unexpected first nap");
            Check(time>=59*60000 && time<59*60000+6000 && dining.Active,"First hour meal deadline");
            RunVisit(dining,10);
            Check(bowl.Count==0 && dining.Fullness==100 && life.Fatigue>0,"Meal changed fatigue");
            Console.WriteLine("PASS default first hour: sleep at {0:F1}s, slept {1:F1}s, meal at {2:F1}s",
                firstSleep/1000.0,slept/1000.0,time/1000.0);
        }

        static void TestIntervalMenus(PetWindow pet,ContextMenuStrip menu)
        {
            var current=Member<Dining>(pet,"dining");
            var main=Member<ContextMenuStrip>(pet,"menu");
            var tools=(ToolStripMenuItem)main.Items["TestMode"];
            var interval=(ToolStripMenuItem)tools.DropDownItems["HungerInterval"];
            Check(menu.Items["HungerInterval"]==null && ((ToolStripMenuItem)main.Items["Food"]).DropDownItems["HungerInterval"]==null,
                "Interval leaked to food menu");
            Check(interval.Enabled && interval.Text.Contains("60 分钟"),"Missing hunger setting");
            double before=current.Fullness;
            interval.DropDownItems[0].PerformClick();
            menu.Close();
            Check(current.IntervalMinutes==15 && current.Fullness==before,"Preset changed fullness");
            using (var tick=new Timer { Interval=50 })
            {
                tick.Tick+=delegate {
                    tick.Stop();
                    foreach (Form form in Application.OpenForms)
                    {
                        var dialog=form as HungerDialog;
                        if (dialog==null) continue;
                        var input=(NumericUpDown)dialog.Controls[1];
                        input.Value=47;
                        Check(dialog.Controls[3].Text.Contains("23 分 30 秒"),"Wrong sleep preview");
                        dialog.DialogResult=DialogResult.OK;
                        break;
                    }
                };
                tick.Start();
                interval.DropDownItems["CustomInterval"].PerformClick();
            }
            var stock=Member<FoodBowl>(pet,"stock");
            Check(current.IntervalMinutes==47 && new Hunger(stock.Root,DateTime.UtcNow).IntervalMinutes==47,
                "Custom minutes did not reach disk");
            var bowl=Member<BowlWindow>(pet,"bowl");
            SendMouse(bowl,0x204,2,40,24);
            SendMouse(bowl,0x205,0,40,24);
            Application.DoEvents();
            Check(interval.Text.Contains("47 分钟") && !((ToolStripMenuItem)interval.DropDownItems[0]).Checked,"Stale interval");
            Console.WriteLine("PASS interval in test mode only / custom dialog / persistence");
        }
    }
}
