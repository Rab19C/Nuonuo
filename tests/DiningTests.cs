using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        static void TestGrip(Clip clip, int h)
        {
            int width=Math.Min((int)(h*.6),Math.Max(82,Math.Min(312,(int)(h*.52))));
            var offset=Dining.CarryOffset(h,width);
            foreach (string name in new[]{"bowlEmpty","bowlFull"})
            using (var bowl=Clip.Render(name,width,true))
            foreach (bool right in new[]{false,true})
            foreach (string pose in new[]{"StepA","Hold","StepB","Pass"})
            {
                int side=right?1:-1;
                var pet=clip.Meal(pose,right);
                var rect=new Rectangle(-pet.Width/2,-pet.Height,pet.Width,pet.Height);
                var origin=new Point(side*offset.X-bowl.Width/2,-offset.Y-bowl.Height);
                var grip=new BowlGrip(pose,right,rect,origin);
                using (var mask=grip.Render(bowl))
                {
                    int x=side*(int)Math.Round(h*.256)-origin.X;
                    int y=-(int)Math.Round(h*.415)-origin.Y;
                    Check(bowl.GetPixel(x,y).A>200 && mask.GetPixel(x,y).A==0,
                        "Near paw behind bowl at "+h+" px, "+pose);
                    // The back paw sits just above the near one. Keep the
                    // rim and any snacks in front of it completely intact.
                    int top=-(int)Math.Ceiling(h*.48)-origin.Y;
                    for (int j=0;j<top;j++)
                    for (int i=0;i<bowl.Width;i++)
                        Check(mask.GetPixel(i,j).ToArgb()==bowl.GetPixel(i,j).ToArgb(),"Far paw or snacks changed");
                }
            }
        }

        static void RunVisit(Dining dining, int count)
        {
            bool sad=false, happy=false;
            int bites=0;
            string previous=null;
            for (int t=0; t<90000 && dining.Active; t+=40)
            {
                dining.Advance(40);
                Check(!dining.HoldingBowl || dining.Pose!=null, "Missing arms on carry transition");
                if (dining.Pose=="Sad") sad=true;
                if (dining.Pose=="Happy") happy=true;
                if (dining.Pose=="Bite" && dining.Pose!=previous) bites++;
                previous=dining.Pose;
            }
            Check(!dining.Active, "Visit never ended");
            if (count<0) return;
            Check(bites==count && sad==(count==0) && happy==(count>0),"Unexpected bite count / mood "+bites);
        }

        static void TestDining(string root)
        {
            var area = new Rectangle(-1920,-200,1920,1040);
            foreach (int h in new int[]{72,180,720})
            using (var clip = new Clip())
            {
                clip.SetHeight(h);
                TestGrip(clip,h);
                foreach (bool faceRight in new bool[]{false,true})
                foreach (string pose in new string[]{"StepA","StepB","Hold","Pass","Peek","Sad","Pick","Raise","Bite","Puff","Chew","Happy","Hungry","Drool","Notice","Rise"})
                {
                    var frame = clip.Meal(pose,faceRight);
                    Check(frame.Width<=clip.TravelSize.Width && frame.Height<=h,"Meal frame too large");
                    Check(frame.GetPixel(0,0).A==0 && frame.GetPixel(frame.Width/2,frame.Height/2).A>220,"Meal alpha");
                    Color c=frame.GetPixel(frame.Width/2,frame.Height/2);
                    if (pose=="Hungry" || pose=="Drool") Check(c.R==c.G && c.G==c.B,"Missing grayscale");
                    if (pose=="Notice" || pose=="Rise") Check(c.R!=c.B,"Missing color");
                }
                var stock = TestBowl(Path.Combine(root,"top"+h));
                var motion = new Motion();
                var routine = new Routine(motion,new Random(3));
                var meal = new Dining(motion,routine,stock,new Random(4));
                motion.Place(-800,800,area,clip.TravelSize);
                meal.Arrange(area,clip.TravelSize,h);
                RunVisit(meal,-1);
                meal.Drag(area.Location,true);
                Supply(stock,1);
                meal.Call(false);
                bool carried=false;
                for (int t=0; t<100000 && (meal.Active || meal.NeedsFood); t+=40)
                {
                    meal.Advance(40);
                    if (meal.State==Visit.Carry) carried=true;
                    Check(area.Contains(new Rectangle(motion.TopLeft(clip.TravelSize),clip.TravelSize)),"Meal offscreen");
                    Check(meal.Bowl.X-meal.DisplayWidth/2>=area.Left && meal.Bowl.Y<=area.Bottom,"Bowl offscreen");
                }
                Check(carried && stock.Count==0 && !meal.Active,"Unreachable bowl at "+h+" px, "+meal.State);
            }
            Console.WriteLine("PASS near paw over rim / rear paw behind / both directions / full and empty / 3 scales");
            foreach(int n in new int[]{0,3,10,12})
            {
                var folder = Path.Combine(root,"scenario"+n);
                var bowl = TestBowl(folder);
                var motion = new Motion();
                var life = new Routine(motion,new Random(21));
                var dining = new Dining(motion,life,bowl,new Random(18));
                dining.SetInterval(10);
                var envelope=new Size(162,180);
                motion.Place(-200,720,area,envelope);
                dining.Arrange(area,envelope,180);
                Check(dining.State==Visit.SetDown,"First placement");
                RunVisit(dining,-1);
                var moved=new Point(-1200,580);
                dining.Drag(moved,true);
                Check(TestBowl(folder).LastPosition()==moved,"Lost bowl");
                string unrelated=Path.Combine(bowl.Folder,"desktop.ini");
                string fake=Path.Combine(bowl.Folder,"Thumbs.db");
                File.WriteAllText(unrelated,"keep");
                File.WriteAllText(fake,"keep");
                Supply(bowl,n);
                bowl.Refresh();
                Check(bowl.Count==n,"Miscounted samples");
                Check(!dining.Advance(60000) && dining.Fullness==90, "Awake drain");
                motion.Change(Activity.Sleep);
                Check(!dining.Advance(60000) && dining.Fullness==70,"Sleeping drain");
                motion.Change(Activity.Idle);
                for (int i=0; i<440 && !dining.Active;i++) dining.Advance(1000);
                Check(dining.Active,"No auto-visit");
                RunVisit(dining, Math.Min(n,10));
                Check(bowl.Count==Math.Max(0,n-10) && dining.Fullness==Math.Min(n*10,100),"Ration");
                Check(File.ReadAllText(fake)=="keep" && File.ReadAllText(unrelated)=="keep","Original changed");
                if (n==0)
                {
                    for (int i=0;i<2000;i++) Check(!dining.Advance(40),"Repeat empty check");
                    Supply(bowl,3);
                    Check(dining.Advance(40),"No visit on refill");
                    RunVisit(dining,3);
                }
                Check(TestBowl(folder).Count==Math.Max(0,n-10),"Lost active servings");
                var start=dining.Bowl;
                dining.Call(true);
                RunVisit(dining,-1);
                Check(start!=dining.Bowl && bowl.LastPosition()==dining.Bowl,"Did not carry");
            }
            Console.WriteLine("PASS 0 / 3 / 10 / 12 portions, refill, sleep rate, single empty response, carry, non-samples");
        }

        static void TestBowlWindow(PetWindow pet, Preferences settings)
        {
            var bowl=Member<BowlWindow>(pet,"bowl");
            var stock=Member<FoodBowl>(pet,"stock");
            Check(bowl.Visible && bowl.AllowDrop && bowl.Width>=80 && bowl.Owner==pet,"Bowl window");
            Point start=bowl.Location;
            SendMouse(bowl,0x201,1,40,24);
            SendMouse(bowl,0x200,1,-30,-6);
            SendMouse(bowl,0x202,0,40,24);
            Check(bowl.Left==start.X-70 && bowl.Top==start.Y-30,"Bowl drag");
            int emptyHeight=bowl.Height;
            string direct=Path.Combine(stock.Folder,"窗口测试.txt");
            File.WriteAllBytes(direct,new byte[0]);
            PumpUntil(delegate {return stock.Count==1 && bowl.Height>emptyHeight;},2400,"New file did not fill empty bowl");
            File.Move(direct,Path.Combine(settings.Root,"removed.txt"));
            PumpUntil(delegate {return stock.Count==0 && bowl.Height==emptyHeight;},2400,"Removed file left full bowl");
            string directFolder=Path.Combine(stock.Folder,"一份目录");
            Directory.CreateDirectory(Path.Combine(directFolder,"子目录"));
            PumpUntil(delegate {return stock.Count==1 && bowl.Height>emptyHeight;},2400,"Folder did not fill empty bowl");
            Directory.Move(directFolder,Path.Combine(settings.Root,"removed-folder"));
            PumpUntil(delegate {return stock.Count==0 && bowl.Height==emptyHeight;},2400,"Folder left full bowl");
            string path=NewFile(stock);
            Check(stock.Accept(new[]{path},delegate {return false;})==0 && File.Exists(path),"Decline");
            Check(stock.Accept(new[]{path},delegate {return true;})==1 && !File.Exists(path),"Confirmed move");
            Check(stock.EatOne(),"Clear confirmed drop");
            path=NewFile(stock);
            var data=new DataObject(DataFormats.FileDrop,new string[]{path});
            var receive=typeof(BowlWindow).GetMethod("OnDragDrop",BindingFlags.NonPublic|BindingFlags.Instance);
            foreach (var allowed in new[]{DragDropEffects.Copy, DragDropEffects.Copy | DragDropEffects.Move})
            {
                var args=new DragEventArgs(data,0,0,0,allowed,DragDropEffects.None);
                receive.Invoke(bowl,new object[]{args});
                Check(args.Effect==DragDropEffects.None,"Source should not delete any files");
                if (allowed==DragDropEffects.Copy) Check(File.Exists(path),"Moved a copy-only drop");
            }
            string name=Path.GetFileName(path);
            Check(stock.Count==1 && !File.Exists(path) && File.Exists(Path.Combine(stock.Folder,name)),"External drop");
            stock.AddSnacks(100);
            SendMouse(bowl,0x204,2,40,24);
            SendMouse(bowl,0x205,0,40,24);
            Application.DoEvents();
            var menu=Member<ContextMenuStrip>(pet,"foodMenu");
            Check(menu.Visible && menu.Items[0].Text.Contains("101 份"),"Food menu");
            TestIntervalMenus(pet,menu);
            var clear=menu.Items["ClearSnacks"];
            Check(clear.Enabled && clear.Text.Contains("100 份"),"Clear snack count");
            double before=Member<Dining>(pet,"dining").Fullness;
            clear.PerformClick();
            menu.Close();
            Check(stock.Snacks==0 && stock.Count==1 && bowl.Height>emptyHeight &&
                File.ReadAllText(Path.Combine(stock.Folder,name))=="sample" &&
                Member<Dining>(pet,"dining").Fullness==before,"Clear affected file or fullness");
            SendMouse(bowl,0x204,2,40,24);
            SendMouse(bowl,0x205,0,40,24);
            Application.DoEvents();
            Check(!clear.Enabled && menu.Items[0].Text.Contains("1 份"),"Clear should be disabled at zero");
            Check(menu.Items["EatNow"]==null,"Test item escaped into bowl");
            menu.Close();
            Member<ContextMenuStrip>(pet,"menu").Items.Find("EatNow",true)[0].PerformClick();
            menu.Close();
            PumpUntil(delegate {return stock.Count==0;},6500,"Swallow");
            Check(File.ReadAllText(Path.Combine(Bin(stock),name))=="sample" &&
                Member<Dining>(pet,"dining").Fullness==10,
                "Simulated feeding");
            menu.Items[2].PerformClick();
            Check(stock.Snacks==10 && bowl.Height>emptyHeight,"Menu +10");
            menu.Items[3].PerformClick();
            Check(stock.Snacks==110 && Directory.GetFiles(stock.Folder).Length==0,"Menu +100");
            var main=Member<ContextMenuStrip>(pet,"menu");
            SendMouse(pet,0x204,2,50,48);
            SendMouse(pet,0x205,0,50,48);
            Application.DoEvents();
            var clearFromPet=main.Items.Find("ClearSnacks",true)[0];
            Check(clearFromPet.Enabled && clearFromPet.Text.Contains("110 份"),"Pet menu clear count");
            clearFromPet.PerformClick();
            main.Close();
            Check(stock.Count==0 && bowl.Height==emptyHeight && TestBowl(settings.Root).Snacks==0 &&
                File.ReadAllText(Path.Combine(Bin(stock),name))=="sample","Clear / empty icon / save / archive");
            Console.WriteLine("PASS clear from bowl and pet / disabled at zero / next bite file / icon / restart");
            Console.WriteLine("PASS live bowl empty -> full -> empty / simulated drop / both one-click menus");
        }
    }
}
