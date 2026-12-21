using System;
using System.Drawing;
using System.IO;

namespace Nuonuo
{
    static partial class Tests
    {
        static void TestOfflineMeals(string root)
        {
            var then=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
            CheckOffline(root,then,60,100,60*60000-1,100,100.0/3600000,0,false);
            CheckOffline(root,then,60,100,60*60000,90,100,0,false);
            CheckOffline(root,then,60,100,480*60000,20,100,0,false);
            CheckOffline(root,then,60,100,11*3600000,0,0,0,false);
            CheckOffline(root,then,60,100,12*3600000,0,0,60,true);
            CheckOffline(root,then,60,9,90*60000,0,40,0,false);
            CheckOffline(root,then,60,9,120*60000,0,0,6,false);
            CheckOffline(root,then,60,9,174*60000-1,0,0,59,false);
            CheckOffline(root,then,60,9,174*60000,0,0,60,true);
            CheckOffline(root,then,60,10,120*60000,0,0,0,false);
            CheckOffline(root,then,60,10,180*60000,0,0,60,true);
            CheckOffline(root,then,17,100,42*60000+30000,80,50,0,false);
            CheckOffline(root,then,1,100,71*60000,0,0,60,true);
            CheckOffline(root,then,1440,10,3*86400000,0,0,1440,true);
            Console.WriteLine("PASS exact offline boundaries / 8 h, 100 -> 20 / 9 portions collapse at 174 min / 1, 17, 60, 1440 min");
            TestOfflineFiles(Path.Combine(root,"offline-files"),then);
            TestOfflineRecovery(Path.Combine(root,"offline-recovery"),then);
            TestOfflineCheckpoint(Path.Combine(root,"offline-checkpoint"),then);
            TestOfflineWindow(Path.Combine(root,"offline-window"));
        }

        static void CheckOffline(string root,DateTime then,int interval,int portions,int ms,int left,
            double fullness,int empty,bool collapsed)
        {
            var path=Path.Combine(root,"offline-"+interval+"-"+portions+"-"+ms);
            var bowl=TestBowl(path);
            if (portions==9) Supply(bowl,9);
            else bowl.AddSnacks(portions);
            var h=new Hunger(path,then);
            h.SetInterval(interval);
            OfflineMeals.Leave(bowl,h,then);
            var now=then.AddMilliseconds(ms);
            bowl=TestBowl(path);
            h=OfflineMeals.Resume(bowl,now);
            Check(bowl.Count==left && Math.Abs(h.Fullness-fullness)<1e-7 &&
                h.MinutesEmpty==empty && h.Collapsed==collapsed,"Offline mismatch at "+path+
                " left="+bowl.Count+" full="+h.Fullness+" empty="+h.MinutesEmpty);
            h=OfflineMeals.Resume(TestBowl(path),now.AddTicks(1));
            Check(TestBowl(path).Count==left && h.Collapsed==collapsed,"Replay "+path);
        }

        static void TestOfflineFiles(string root,DateTime then)
        {
            var bowl=TestBowl(root);
            bowl.AddSnacks(10);
            for (int i=0;i<8;i++) Check(bowl.EatOne(),"Prepare snacks");
            string first=Path.Combine(bowl.Folder,"z");
            string nested=Path.Combine(first,"inner","original.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(nested));
            File.WriteAllText(nested,"first");
            File.SetAttributes(nested,FileAttributes.Hidden);
            bowl.Refresh();
            for (int i=1;i<=8;i++) File.WriteAllText(Path.Combine(bowl.Folder,i+".txt"),"old");
            OfflineMeals.Leave(bowl,new Hunger(root,then),then);
            string late=Path.Combine(bowl.Folder,"0-new.txt");
            File.WriteAllText(late,"added after closing");
            bowl=TestBowl(root);
            var h=OfflineMeals.Resume(bowl,then.AddHours(1));
            Check(h.Fullness==100 && bowl.Snacks==0 && bowl.Count==2 && bowl.OfflineSnacks==2 && bowl.OfflineFiles==8 &&
                File.Exists(Path.Combine(bowl.Folder,"8.txt")) && File.Exists(late) &&
                File.ReadAllText(Path.Combine(Bin(bowl),"z","inner","original.txt"))=="first","Queue order or folder");
            OfflineMeals.Leave(bowl,h,then.AddHours(1));
            File.AppendAllText(late," (modified)");
            string fresh=Path.Combine(bowl.Folder,"new");
            Directory.CreateDirectory(fresh);
            var current=TestBowl(root);
            h=OfflineMeals.Resume(current,then.AddHours(2));
            Check(current.Count==2 && h.Fullness==10 && File.Exists(late) && Directory.Exists(fresh),"Changed or new item eaten");
            OfflineMeals.Leave(current,h,then.AddHours(2));
            File.WriteAllText(Path.Combine(fresh,"new-after-logout"),"keep");
            File.Move(late,Path.Combine(root,"removed"));
            current=TestBowl(root);
            h=OfflineMeals.Resume(current,then.AddHours(4));
            Check(current.Count==1 && h.Collapsed && File.Exists(Path.Combine(fresh,"new-after-logout")),"Changed folder eaten");
            Console.WriteLine("PASS snacks first / saved FIFO / nested folder as one / ignore new, modified, moved and replaced contents");
        }

        static void TestOfflineRecovery(string root,DateTime then)
        {
            var b=TestBowl(root);
            var h=new Hunger(root,then);
            h.Advance(120*60000,Activity.Idle);
            Supply(b,9);
            OfflineMeals.Leave(b,h,then);
            h=OfflineMeals.Resume(b,then.AddMinutes(10));
            Check(h.Collapsed && b.Count==9,"Recovered with nine");
            b.AddSnacks(10);
            OfflineMeals.Leave(b,h,then.AddMinutes(10));
            h=OfflineMeals.Resume(b,then.AddMinutes(40));
            Check(!h.Collapsed && h.Fullness==50 && b.Count==9,"Recovery at logout");
            h.RecoveryLeft=5;
            OfflineMeals.Leave(b,h,then.AddMinutes(40),5);
            h=OfflineMeals.Resume(b,then.AddMinutes(70));
            Check(h.Fullness==50 && h.RecoveryLeft==0 && b.Count==4,"Partial recovery");
            OfflineMeals.Leave(b,h,then.AddMinutes(70));
            var failed=new FoodBowl(root,delegate {return false;});
            h=OfflineMeals.Resume(failed,then.AddMinutes(102));
            Check(failed.Paused && failed.Count==4 && h.MinutesEmpty==2 && h.Fullness==0,"Failed recycle counted");
            b=TestBowl(root);
            b.Retry();
            b.AddSnacks(10);
            OfflineMeals.Leave(b,h,then.AddMinutes(102));
            // Simulate interruption after inventory writes but before saving hunger.
            for(int i=0;i<11;i++) Check(b.EatOne(),"Simulated debit");
            b=TestBowl(root);
            h=OfflineMeals.Resume(b,then.AddMinutes(162));
            Check(b.Count==0 && !h.Collapsed && h.Fullness==40,"Double debit or missing replay credit");
            Console.WriteLine("PASS collapsed 9 vs 10 / unfinished recovery / recycle rollback / interrupted settlement");
        }

        static void TestOfflineWindow(string root)
        {
            var b=TestBowl(root);
            b.Remember(new Point(600,690));
            b.AddSnacks(100);
            var then=DateTime.UtcNow.AddMinutes(-485);
            var h=new Hunger(root,then);
            OfflineMeals.Leave(b,h,then);
            using(var pet=NewPet(root))
            {
                var dining=Member<Dining>(pet,"dining");
                Check(!dining.Collapsed && !dining.Active && dining.Fullness>90 && dining.Fullness<92 &&
                    Member<FoodBowl>(pet,"stock").Snacks==20,"Live startup");
                var receipt=Member<System.Windows.Forms.ContextMenuStrip>(pet,"foodMenu").Items["OfflineMeal"];
                Check(receipt!=null && receipt.Text.Contains("口粮 80") &&
                    Member<System.Windows.Forms.ContextMenuStrip>(pet,"menu").Items.Find("OfflineMeal",true)[0].Text==receipt.Text,
                    "Offline meal receipt");
                pet.Close();
            }
            using(var pet=NewPet(root))
            {
                Check(Member<FoodBowl>(pet,"stock").Snacks==20,"Second startup debited twice");
                Check(Member<System.Windows.Forms.ContextMenuStrip>(pet,"foodMenu").Items["OfflineMeal"]==null,"Stale receipt");
                pet.Close();
            }
            Console.WriteLine("PASS window startup without false collapse and immediate restart");
        }

        static void TestOfflineCheckpoint(string root,DateTime then)
        {
            var b=TestBowl(root);
            Supply(b,15);
            var h=new Hunger(root,then);
            h.Advance(30*60000,Activity.Idle);
            h.Save(then);
            h=OfflineMeals.Resume(b,then.AddMinutes(40));
            Check(b.Count==15 && h.MinutesEmpty==10,"Old save must not backdate files");
            var t=then.AddMinutes(40);
            OfflineMeals.Leave(b,h,t);
            b=TestBowl(root);
            Check(b.EatOne(),"Simulate first successful recycle");
            b=TestBowl(root);
            h=OfflineMeals.Resume(b,t.AddMinutes(15));
            Check(b.Count==5 && h.Fullness==75 && b.OfflineFiles==10,"Replay ate an extra file");

            // A half-finished ordinary meal should only finish the plate.
            h.EmptyNow();
            h.Swallow(7);
            b.AddSnacks(100);
            OfflineMeals.Leave(b,h,t.AddMinutes(15),3);
            b=TestBowl(root);
            h=OfflineMeals.Resume(b,t.AddMinutes(45));
            Check(b.Snacks==97 && h.Fullness==50 && b.FileCount==5,"Partial meal repeated");
            OfflineMeals.Leave(b,h,t.AddMinutes(45));
            h=OfflineMeals.Resume(b,t.AddMinutes(75));
            Check(b.Snacks==87 && h.Fullness==100,"Lost fractional reserve between sessions");
            Console.WriteLine("PASS legacy file protection / interrupted debit / unfinished plate / partial reserve");
        }
    }
}
