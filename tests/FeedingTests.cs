using System;
using System.Drawing;
using System.IO;

namespace Nuonuo
{
    static partial class Tests
    {
        static void TestInFolder(string root)
        {
            string folder=Path.Combine(root,"in-folder");
            var bowl=TestBowl(folder);
            var motion=new Motion();
            var area=new Rectangle(0,0,1920,1080);
            var bounds=new Size(162,180);
            motion.Place(1400,880,area,bounds);
            var d=new Dining(motion,new Routine(motion,new Random(1)),bowl,new Random(2));
            d.Arrange(area,bounds,180);
            RunVisit(d,-1);
            d.Call(false);
            RunVisit(d,0);
            string file=Path.Combine(bowl.Folder,"新建 文本文档.TXT");
            File.WriteAllBytes(file,new byte[0]);
            File.WriteAllBytes(Path.Combine(bowl.Folder,"2.txt"),new byte[0]);
            File.WriteAllBytes(Path.Combine(bowl.Folder,"3.txt"),new byte[0]);
            bowl.Refresh();
            bowl.Refresh();
            Check(bowl.Count==3,"Three empty text files in the bowl, actual servings="+bowl.Count);
            Check(d.Advance(40),"Hungry pet ignored folder refill");
            RunVisit(d,3);
            Check(bowl.Count==0 && d.Fullness==30,"Folder meal was not counted");
            File.Move(Path.Combine(Bin(bowl),Path.GetFileName(file)),file);
            bowl.Refresh();
            Check(bowl.Count==0 && TestBowl(folder).Count==0,"Restored TXT counted again");
            Check(File.Exists(file),"Restore missing");
            Console.WriteLine("PASS direct TXT creation / 3 portions / hungry return / 30% / restored TXT ignored after restart");
        }

        static string NewFile(FoodBowl bowl)
        {
            string path=Path.Combine(Path.GetDirectoryName(bowl.Root),"Nuonuo-"+Guid.NewGuid().ToString("N")+".txt");
            using (var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew))) writer.Write("sample");
            return path;
        }

        static void Supply(FoodBowl bowl,int count)
        {
            string[] files=new string[count];
            for (int i=0;i<count;i++) files[i]=NewFile(bowl);
            Check(bowl.Accept(files,delegate {return true;})==count,"Supply");
        }

        static void TestHunger(string root)
        {
            TestOfflineMeals(root);
            var now=DateTime.UtcNow;
            string folder=Path.Combine(root,"hungry");
            var bowl=TestBowl(folder);
            var hunger=new Hunger(folder,now);
            hunger.Save(now);
            var later=new Hunger(folder,now.AddMinutes(119));
            Check(!later.Collapsed && later.MinutesEmpty==59,"59 min offline");
            later.Advance(59999,Activity.Phone);
            Check(!later.Collapsed,"Early collapse");
            later.Advance(1,Activity.Idle);
            Check(later.Collapsed,"60 min online/offline");
            later.Save(now);
            Check(new Hunger(folder,now).Collapsed,"Lost hunger on restart");
            var slow=new Hunger(Path.Combine(root,"timing"),now);
            slow.Advance(31*60000,Activity.Sleep);
            Check(slow.MinutesEmpty==1,"Asleep hunger doubled after reserve was empty");
            var screen=new Rectangle(0,0,1920,1080);
            var motion=new Motion();
            var bounds=new Size(162,180);
            motion.Place(1500,700,screen,bounds);
            var life=new Routine(motion,new Random(2));
            var d=new Dining(motion,life,bowl,new Random(5));
            d.Arrange(screen,bounds,180);
            Check(d.State==Visit.Collapsed,"Startup not collapsed");
            d.Drag(new Point(470,930),true);
            Supply(bowl,9);
            d.Call(false);
            d.Advance(2200);
            Check(d.State==Visit.Collapsed && bowl.Count==9 && d.Pose=="Drool","Nine is insufficient");
            Supply(bowl,1);
            d.Advance(40);
            Check(d.State==Visit.Rise && d.Pose=="Notice","Recovery startup");
            d.Advance(420);
            Check(d.Pose=="Rise","Recovery pose");
            RunVisit(d,10);
            Check(!d.Collapsed && d.Fullness==100 && bowl.Count==0,"Did not recover");
            d.Preview();
            RunVisit(d,-1);
            Check(d.Fullness==100,"Preview changed reserve");
            var other=new Hunger(folder,DateTime.UtcNow);
            Check(other.Fullness>99,"Did not save on swallow");
            Console.WriteLine("PASS sleep cutoff, 59:59.999 / 60:00, restart, 9 vs 10, rise, run, eat and save");
        }

        static void TestQueue(string root)
        {
            string folder=Path.Combine(root,"real-food");
            var b=TestBowl(folder);
            string p=NewFile(b),name=Path.GetFileName(p);
            string inBowl=Path.Combine(b.Folder,name);
            File.WriteAllText(inBowl,"first");
            Check(b.Accept(new[]{root,inBowl,p},delegate(int n) {return n==1;})==1,"Eligibility");
            Check(File.ReadAllText(inBowl)=="first","Overwrite");
            string other=Path.Combine(b.Folder,Path.GetFileNameWithoutExtension(name)+" (2).txt");
            Check(File.ReadAllText(other)=="sample" && b.Count==2,"Suffix");
            File.WriteAllText(inBowl,"replaced");
            Check(!b.EatOne() && File.ReadAllText(inBowl)=="replaced","A bite consumed a changed file");
            b.Refresh();
            Check(b.Count==2,"Ordinary file was not picked up on rescan");
            Directory.CreateDirectory(b.Archive);
            File.WriteAllText(Path.Combine(b.Archive,name),"keep");
            Check(b.EatOne() && b.EatOne() && File.ReadAllText(Path.Combine(b.Archive,name))=="keep",
                "Overwrote a rescued file");
            Check(Directory.GetFiles(b.Archive).Length==1 && Directory.GetFiles(Bin(b)).Length==2,"Archive collision");
            p=NewFile(b);
            Check(b.Accept(new[]{p},delegate {throw new Exception("Asked twice");})==1,"Remembered confirmation");
            string occupied=Path.Combine(b.Folder,Path.GetFileName(p));
            var motion=new Motion();
            var life=new Routine(motion,new Random(1));
            var area=new Rectangle(0,0,1920,1080);
            var bounds=new Size(162,180);
            motion.Place(1340,900,area,bounds);
            var d=new Dining(motion,life,b,new Random(2));
            d.Arrange(area,bounds,180);
            using(File.Open(occupied,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            {
                d.Call(false);
                RunVisit(d,-1);
                Check(d.Fullness==0 && b.Paused && b.Count==1,"Failed operation counted");
                Check(!d.Advance(1000),"Retry storm");
            }
            Check(File.ReadAllText(occupied)=="sample","Lost file on failure");
            b=TestBowl(folder);
            Check(b.Paused,"Forgot failed operation on restart");
            b.AddSnacks(10);
            b.ClearSnacks();
            Check(TestBowl(folder).Paused && b.Available==0 && b.FileCount==1,"Clear reset file pause");
            b.Retry();
            Supply(b,2);
            d=new Dining(motion,life,b,new Random(2));
            d.Arrange(area,bounds,180);
            d.Call(false);
            for (int t=0;t<20000 && b.Count==3;t+=40) d.Advance(40);
            d.Cancel();
            Check(b.Count==2 && TestBowl(folder).Count==2 && d.Fullness==10,"Meal interrupted");
            File.Move(Path.Combine(Bin(b),Path.GetFileName(p)),occupied);
            b.Refresh();
            Check(b.Count==2 && File.ReadAllText(occupied)=="sample","Re-enrolled rescued file");
            Console.WriteLine("PASS collisions at both ends / changed, locked / interrupted meal / rescue");
        }

        static void TestSnacks(string root)
        {
            string folder=Path.Combine(root,"snacks");
            var b=TestBowl(folder);
            b.AddSnacks(100);
            Check(Directory.GetFiles(b.Folder).Length==0 && Directory.GetFiles(b.Archive).Length==0,"Placeholder files");
            string real=Path.Combine(b.Folder,"一份普通文件.dat");
            File.WriteAllText(real,"real");
            b=TestBowl(folder);
            Check(b.Count==101 && b.Snacks==100 && b.FileCount==1,"Persistence / offline folder discovery");
            var motion=new Motion();
            var d=new Dining(motion,new Routine(motion,new Random(42)),b,new Random(5));
            var area=new Rectangle(0,0,1920,1080);
            var size=new Size(162,180);
            motion.Place(1100,800,area,size);
            d.Arrange(area,size,180);
            d.Call(false);
            RunVisit(d,10);
            Check(b.Snacks==90 && b.Count==91 && File.Exists(real) && Directory.GetFiles(b.Archive).Length==0,"Snack priority");
            b.AddSnacks(10);
            Check(TestBowl(folder).Snacks==100,"Adding another ten");
            d.Call(false);
            for (int i=0;i<1000 && b.Snacks==100;i++) d.Advance(40);
            Check(b.Snacks==99 && d.Fullness==10,"First virtual bite");
            b.ClearSnacks();
            RunVisit(d,1);
            Check(d.Fullness==20 && b.Count==0 && File.ReadAllText(Path.Combine(Bin(b),Path.GetFileName(real)))=="real",
                "Clearing during a meal should leave exactly one real bite");
            string recovery=Path.Combine(root,"one-click-recovery");
            var rescue=TestBowl(recovery);
            DateTime now=DateTime.UtcNow;
            var empty=new Hunger(recovery,now);
            empty.Save(now.AddMinutes(-121));
            var down=new Dining(motion,new Routine(motion,new Random(1)),rescue,new Random(4));
            down.Arrange(area,size,180);
            Check(down.State==Visit.Collapsed,"Offline collapse");
            rescue.AddSnacks(10);
            down.Advance(40);
            Check(down.State==Visit.Rise,"Did not wake on one-click refill");
            RunVisit(down,10);
            Check(rescue.Count==0 && down.Fullness==100 && Directory.GetFiles(rescue.Archive).Length==0,
                "One-click recovery meal");
            Console.WriteLine("PASS virtual 10 / 100, persistent, 10 per meal, priority, no placeholders");
        }

        static void RealRecycle(string root,bool cross)
        {
            var b=new FoodBowl(Path.Combine(root,"shell"),ShellTransfer.Recycle);
            string source=cross ? Path.GetTempPath() : root;
            string name="Nuonuo-"+Path.GetFileName(root);
            string directory=Path.Combine(source,name);
            string file=directory+".txt";
            using (var writer=new StreamWriter(new FileStream(file,FileMode.CreateNew))) writer.Write("sample");
            Directory.CreateDirectory(Path.Combine(directory,"子目录","空文件夹"));
            File.WriteAllText(Path.Combine(directory,"子目录","1.txt"),"sample");
            Check(b.Accept(new[]{file,directory},delegate {return true;})==2 &&
                !Directory.Exists(directory) && !File.Exists(file),"Transfer");
            var then=DateTime.UtcNow.AddHours(-1);
            OfflineMeals.Leave(b,new Hunger(b.Root,then),then);
            b=new FoodBowl(b.Root,ShellTransfer.Recycle);
            var hunger=OfflineMeals.Resume(b,then.AddHours(1));
            Check(b.Count==0 && hunger.Fullness==20 &&
                Directory.GetFileSystemEntries(b.Archive).Length==0,"Actual offline recycle");
            Console.WriteLine("RESTORE "+b.Archive);
        }
    }
}
