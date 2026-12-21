using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Nuonuo
{
    static partial class Tests
    {
        static PetWindow NewPet(string folder)
        {
            var saved=TestBowl(folder);
            saved.Remember(new Point(600,690));
            var pet=new PetWindow(new Preferences(Path.Combine(folder,"height.txt")),SimulateRecycle);
            pet.Show();
            Application.DoEvents();
            return pet;
        }

        static void TestOpenMenus(string root)
        {
            using(var pet=NewPet(root))
            {
                var motion=Member<Motion>(pet,"motion");
                var menu=Member<ContextMenuStrip>(pet,"menu");
                var tray=Member<NotifyIcon>(pet,"tray");
                var dining=Member<Dining>(pet,"dining");
                var routine=Member<Routine>(pet,"routine");
                var stock=Member<FoodBowl>(pet,"stock");
                var food=Member<ContextMenuStrip>(pet,"foodMenu");
                var bowl=Member<BowlWindow>(pet,"bowl");
                pet.Switch(Activity.Walk);
                SendMouse(pet,0x204,2,55,85);
                SendMouse(pet,0x205,0,55,85);
                var from=motion.X;
                PumpUntil(delegate { return Math.Abs(motion.X-from)>22; },1200,"Menu froze walk");
                Check(menu.Visible && !menu.Items["ExitNow"].Available,"Pet menu or tray shortcut");
                menu.Close();
                menu.Items["Automatic"].PerformClick();
                double fullness=dining.Fullness,fatigue=routine.Fatigue;
                tray.ContextMenuStrip.Show(new Point(130,170));
                PumpUntil(delegate { return dining.Fullness<fullness && routine.Fatigue>fatigue; },1200,"Tray froze hunger or fatigue");
                Check(menu.Visible && menu.Items["ExitNow"].Available,"No direct tray exit");
                menu.Close();
                motion.Place(485,690,Member<Rectangle>(pet,"desktop"),new Size(162,180));
                stock.AddSnacks(10);
                dining.Call(false);
                SendMouse(bowl,0x204,2,40,24);
                SendMouse(bowl,0x205,0,40,24);
                PumpUntil(delegate { return stock.Count==9 && food.Items[0].Text.Contains("9 份"); },3800,"Menu froze meal");
                Check(food.Visible && food.Items["EatNow"]==null && food.Items["ClearSnacks"].Text.Contains("9 份"),"Stale food actions");
                food.Close();
                menu.Items["Exit"].PerformClick();
                Check(!pet.IsDisposed && Member<bool>(pet,"pendingProtest"),"Interrupted meal");
                RunVisit(dining,-1);
                PumpUntil(delegate {return Member<ExitScene>(pet,"protest")!=null;},1800,"No deferred protest");
                Check(stock.Count==0 && dining.Fullness==100,"Lost meal during exit");
                tray.ContextMenuStrip.Show(new Point(150,180));
                Check(menu.Items["ExitNow"].Available && menu.Items["ExitNow"].Enabled,"Tray exit blocked");
                menu.Items["ExitNow"].PerformClick();
                Check(pet.IsDisposed,"Direct tray exit refused");
            }
            Console.WriteLine("PASS open pet, tray and bowl menus / walk, fatigue, hunger, bite, live count / complete meal before protest / tray exit");
        }

        static void TestExit(string root)
        {
            TestPortrait();
            TestOpenMenus(Path.Combine(root,"menus"));
            using(var pet=NewPet(Path.Combine(root,"files")))
            {
                var stock=Member<FoodBowl>(pet,"stock");
                var menu=Member<ContextMenuStrip>(pet,"menu");
                for (int i=0;i<99;i++) File.WriteAllText(Path.Combine(stock.Folder,i+".txt"),"");
                menu.Items["Exit"].PerformClick();
                var act=Member<ExitScene>(pet,"protest");
                Check(!pet.IsDisposed && act!=null && stock.Count==99,"99 should protest");
                var actor=Member<Decoration>(pet,"actor");
                Check(actor.Visible && (GetWindowLong(actor.Handle,-20)&32)!=0,"Blocked mouse");
                PumpUntil(delegate {return actor.Width==act.HeadWidth && actor.Left<act.Area.Right-act.HeadWidth*.85;},4200,"No half-screen head");
                Check(GetWindowLong(actor.Handle,-20)!=0 && WindowFromPoint(new Point(actor.Left+actor.Width/2,actor.Bottom-actor.Height/2))!=actor.Handle,"Portrait absorbed click");
                PumpUntil(delegate {return Member<ExitScene>(pet,"protest")==null;},8000,"Protest stuck");
                Check(!pet.IsDisposed && actor.IsDisposed && stock.Count==99 && Member<Routine>(pet,"routine").Automatic,"Protest changed food or state");
                var subfolder=Directory.CreateDirectory(Path.Combine(stock.Folder,"one-folder")).FullName;
                File.WriteAllText(Path.Combine(subfolder,"nested.txt"),"test");
                menu.Items["Exit"].PerformClick();
                Check(pet.IsDisposed && stock.Count==100 && Directory.GetFiles(stock.Folder).Length==99,"100 or file safety");
            }
            using (var pet=NewPet(Path.Combine(root,"sleep")))
            {
                pet.Switch(Activity.Sleep);
                Member<ContextMenuStrip>(pet,"menu").Items["Exit"].PerformClick();
                Check(pet.IsDisposed,"Could not sneak out");
            }
            using (var pet=NewPet(Path.Combine(root,"snacks")))
            {
                Member<FoodBowl>(pet,"stock").AddSnacks(100);
                Member<ContextMenuStrip>(pet,"menu").Items["Exit"].PerformClick();
                Check(pet.IsDisposed,"100 snacks");
            }
            string path=Path.Combine(root,"collapse");
            using (var pet=NewPet(path))
            {
                Member<Dining>(pet,"dining").Advance(40,7300000);
                Check(Member<Dining>(pet,"dining").Collapsed,"Collapse fixture");
                Member<ContextMenuStrip>(pet,"menu").Items["Exit"].PerformClick();
                Check(pet.IsDisposed,"Could not leave collapsed pet");
            }
            using (var pet=NewPet(path))
                Check(Member<Dining>(pet,"dining").Collapsed,"Lost collapse on restart");
            using (var pet=NewPet(Path.Combine(root,"change")))
            {
                Member<ContextMenuStrip>(pet,"menu").Items["Exit"].PerformClick();
                var actor=Member<Decoration>(pet,"actor");
                pet.ApplyScreens(new Display[0]);
                Check(actor.IsDisposed && Member<ExitScene>(pet,"protest")==null,"Actor stranded on disconnect");
                pet.Close();
            }
            Console.WriteLine("PASS 99 real test files protest / 100 with folder / 100 snacks / sleep / collapse and restart / screen loss");
            using(var clip=new Clip())
            foreach(int h in new[]{72,180,270,720})
            foreach(bool left in new[]{true,false})
            {
                clip.SetHeight(h);
                var area=new Rectangle(-1920,-300,1920,1040);
                int d=Dining.DishWidth(area,h);
                var bowl=new Point(left ? area.Left+d/2 : area.Right-(d+1)/2,area.Bottom);
                using(var act=new ExitScene(area,new Point(-1000,730),h,d,bowl))
                {
                    Point at;
                    Check(act.HeadWidth>=area.Width*.48 && act.HeadWidth<=area.Width*.55,"Head size");
                    act.Advance(act.AtBowl+520,bowl);
                    var frame=act.Frame(clip,out at);
                    Check(act.PointsRight!=left && area.Contains(new Rectangle(at,frame.Size)),"Incorrect pointing side");
                }
            }
            Console.WriteLine("PASS left/right bowl, negative screen origin, 72/180/270/720 px");
        }

        static void TestPortrait()
        {
            using(var clip=new Clip())
            foreach(var area in new[]{new Rectangle(-1920,-300,1920,1040),new Rectangle(0,0,2560,1080),new Rectangle(0,0,1080,1920)})
            {
                var feet=new Point(area.Left+300,area.Bottom);
                using(var scene=new ExitScene(area,feet,180,94,feet))
                {
                    Point at;
                    scene.Advance(scene.ReturnAt-1400,feet);
                    var glance=scene.Frame(clip,out at);
                    Check(at.X+glance.Width*.80<area.Right && at.X+glance.Width>area.Right,"Peek crop");
                    scene.Advance(205,feet); // Furthest reach of the finger.
                    var point=scene.Frame(clip,out at);
                    int w=point.Width,h=point.Height;
                    Check(point!=glance && point.Size==glance.Size && at.Y>=area.Top && at.Y+h==area.Bottom,"Unstable framing");
                    Check(at.X+w*.80<area.Right && at.X+w*.93>area.Right,"Right edge should only crop the hair");
                    for(int y=h/3;y<h*2/3;y+=7)
                    for(int x=w/4;x<w*4/5;x+=7)
                        Check(point.GetPixel(x,y)==glance.GetPixel(x,y),"Face changed with pointing hand");
                    Check(point.GetPixel(w/4,h*9/10)!=glance.GetPixel(w/4,h*9/10),"Missing hand");
                }
            }
            Console.WriteLine("PASS locked face, changing hand and partial right edge / negative, wide and portrait screens");
        }
    }
}
