using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        static Display Panel(string name,int x,int y,int w,int h)
        {
            return new Display(name,new Rectangle(x,y,w,h),new Rectangle(x,y,w,h-40));
        }

        static Point Middle(Display screen)
        {
            var r=screen.Area;
            return new Point(r.Left+r.Width/2,r.Top+r.Height/2);
        }

        static void TestScreens(string root)
        {
            var a=Panel("A",0,0,1920,1080);
            var b=Panel("B",-1600,320,1600,900);
            var c=Panel("C",-1600,-704,1280,1024);
            var layout=new[]{a,b,c};
            var size=new Size(162,180);
            var path=Display.Route(layout,a,c,Middle(c),size);
            Check(path.Count==5,"L-shaped route should use the intermediate screen");
            foreach (var other in new[]{b,c,Panel("upper",600,-900,1440,900),Panel("right",1920,-300,1024,768)})
            foreach (int h in new[]{72,180,720})
            {
                var screens=other==c ? layout : new[]{a,other};
                var travel=new Size((int)Math.Ceiling(h*.9),h);
                var goal=other.Clamp(Middle(other),travel);
                var journey=new Relocation(screens,a,other,goal,new Point(450,850),travel,Dining.DishWidth(a.Area,h));
                bool lifted=false,carried=false;
                for (int t=0;t<60000 && journey.State!=Crossing.Done;t+=20)
                {
                    journey.Advance(20);
                    if (journey.State==Crossing.Lift) lifted=true;
                    if (journey.State==Crossing.Carry) carried=true;
                    var point=new Point(journey.Feet.X,journey.Feet.Y-h/2);
                    Check(Array.Exists(screens,d=>d.Bounds.Contains(point)),"Pet entered a screen gap");
                }
                Check(lifted && carried && journey.State==Crossing.Done && journey.Feet==goal,"Failed delivery");
                Check(other.Area.Contains(new Point(journey.Bowl.X,journey.Bowl.Y-1)),"Lost bowl");
            }
            Console.WriteLine("PASS offsets / L-shaped, vertical, negative coordinates / 72,180,720 px");
            TestDisconnect(Path.Combine(root,"monitor-loss"),a,b);
            TestDestinationLoss(Path.Combine(root,"destination-loss"),a,b);
            TestNoScreen(Path.Combine(root,"screenless"),a);
            TestMoveAtMeal(Path.Combine(root,"meal-move"),a,b);
            TestLayoutChanges(Path.Combine(root,"screen-change"),a,b);
        }

        static void DragTo(PetWindow pet,Display target)
        {
            var feet=Member<Motion>(pet,"motion");
            var goal=Middle(target);
            DragWindow(pet,goal.X-(int)Math.Round(feet.X),goal.Y-feet.Floor);
            Check(Member<Relocation>(pet,"trip")!=null,"Drop did not start a journey");
        }

        static void AdvanceTrip(PetWindow pet,Crossing phase)
        {
            for (int i=0;i<800;i++)
            {
                var trip=Member<Relocation>(pet,"trip");
                if (trip==null) { Check(phase==Crossing.Done,"Missing phase "+phase); return; }
                if (trip.State==phase) return;
                pet.AdvanceMove(50,50);
            }
            throw new InvalidOperationException("Timed out in relocation "+phase);
        }

        static void CheckHome(PetWindow pet,Display screen)
        {
            var bowl=Member<BowlWindow>(pet,"bowl");
            var stock=Member<FoodBowl>(pet,"stock");
            Check(screen.Area.Contains(pet.Bounds) && screen.Area.Contains(bowl.Bounds) && bowl.Visible,
                "Window outside home: "+screen.Id+" "+pet.Bounds+" "+bowl.Bounds);
            Check(Display.Previous(stock.Root).Id==screen.Id &&
                stock.LastPosition()==new Point(bowl.Left+bowl.Width/2,bowl.Bottom),"Lost settlement");
        }

        static void TestDisconnect(string root,Display a,Display b)
        {
            var stock=TestBowl(root);
            stock.Remember(new Point(580,840));
            stock.AddSnacks(10);
            var file=Path.Combine(stock.Folder,"untouched.txt");
            File.WriteAllText(file,"intact");
            var pref=new Preferences(Path.Combine(root,"height.txt"));
            var group=new[]{a,b};
            var movedB=Panel("B",0,0,1600,900);
            using (var pet=new PetWindow(pref,SimulateRecycle,delegate { return group; }))
            {
                pet.Show();
                Member<Timer>(pet,"timer").Stop();
                DragTo(pet,b);
                group=new[]{movedB};
                pet.ApplyScreens(group);
                AdvanceTrip(pet,Crossing.Bump);
                AdvanceTrip(pet,Crossing.Hurt);
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,movedB);

                group=new[]{a,b};
                pet.ApplyScreens(group);
                CheckHome(pet,b);
                DragTo(pet,a);
                AdvanceTrip(pet,Crossing.Carry);
                group=new[]{a};
                pet.ApplyScreens(group);
                Check(Member<Relocation>(pet,"trip").State==Crossing.Carry,"Lost held dish on disconnect");
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,a);

                group=new[]{movedB};
                pet.ApplyScreens(group);
                pet.AdvanceMove(40,4999);
                Check(Member<bool>(pet,"missing") && !Member<BowlWindow>(pet,"bowl").Visible,"Early rescue");
                group=new[]{a,b};
                pet.ApplyScreens(group);
                CheckHome(pet,a);
                group=new[]{movedB};
                pet.ApplyScreens(group);
                pet.AdvanceMove(40,4999);
                Check(Member<bool>(pet,"missing"),"Reset timer on second unplug");
                pet.AdvanceMove(1,1);
                Check(Member<Relocation>(pet,"trip").State==Crossing.Climb,"No climb after exactly 5 s");
                for (int i=0;i<50;i++)
                {
                    pet.AdvanceMove(50,50);
                    Check(pet.Bottom==movedB.Area.Bottom,"Climb crossed bottom edge");
                }
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,movedB);
                pet.Close();
            }
            group=new[]{a,b};
            using (var pet=new PetWindow(pref,SimulateRecycle,delegate {return group;}))
            {
                pet.Show();
                CheckHome(pet,b);
                var motion=Member<Motion>(pet,"motion");
                var routine=Member<Routine>(pet,"routine");
                for(int i=0;i<3000;i++)
                {
                    routine.Advance(40,180,new Size(162,180),b.Area);
                    Check(b.Area.Contains(new Rectangle(motion.TopLeft(new Size(162,180)),new Size(162,180))),"Wandered away");
                }
                pet.Close();
            }
            group=new[]{a};
            using (var pet=new PetWindow(pref,SimulateRecycle,delegate {return group;}))
            {
                pet.Show();
                Member<Timer>(pet,"timer").Stop();
                Check(Member<bool>(pet,"missing"),"Missing at startup");
                pet.AdvanceMove(40,5000);
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,a);
                pet.Close();
            }
            Check(TestBowl(root).Count==11 && File.ReadAllText(file)=="intact","Relocation altered food");
            Console.WriteLine("PASS before/after pickup disconnect, transient loss, 4999/5000 ms, restart, one inventory");
        }

        static void TestMoveAtMeal(string root,Display a,Display b)
        {
            var stock=TestBowl(root);
            stock.Remember(new Point(1240,800));
            stock.AddSnacks(100);
            var pref=new Preferences(Path.Combine(root,"height.txt"));
            using (var pet=new PetWindow(pref,SimulateRecycle,delegate {return new[]{a,b};}))
            {
                pet.Show();
                Member<Timer>(pet,"timer").Stop();
                var dining=Member<Dining>(pet,"dining");
                stock=Member<FoodBowl>(pet,"stock");
                dining.Call(false);
                for (int i=0;i<1000 && stock.Snacks>98;i++) dining.Advance(40);
                Check(stock.Snacks==98,"Missing two bites");
                DragTo(pet,b);
                AdvanceTrip(pet,Crossing.Done);
                Check(dining.ReturningToFood && stock.Snacks==98,"New screen forgot meal");
                RunVisit(dining,8);
                Check(stock.Snacks==90 && dining.Fullness==100,"Crossing changed meal size");
                pet.Close();
            }
            Console.WriteLine("PASS meal moved after 2 bites / 8 left");
        }

        static void TestDestinationLoss(string root,Display a,Display b)
        {
            var stock=TestBowl(root);
            stock.Remember(new Point(620,800));
            stock.AddSnacks(100);
            var pref=new Preferences(Path.Combine(root,"height.txt"));
            var group=new[]{a,b};
            using (var pet=new PetWindow(pref,SimulateRecycle,delegate {return group;}))
            {
                pet.Show();
                Member<Timer>(pet,"timer").Stop();
                DragTo(pet,b);
                AdvanceTrip(pet,Crossing.Carry);
                group=new[]{a};
                pet.ApplyScreens(group);
                Check(!Member<bool>(pet,"missing"),"Picked-up dish triggered a climb");
                AdvanceTrip(pet,Crossing.Bump);
                var trip=Member<Relocation>(pet,"trip");
                var bowl=Member<BowlWindow>(pet,"bowl");
                Check(!trip.Right && bowl.Visible && a.Area.Contains(bowl.Bounds),"Bump lost dish or faced wrong edge");
                AdvanceTrip(pet,Crossing.Carry);
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,a);

                group=new[]{a,b};
                pet.ApplyScreens(group);
                DragTo(pet,b);
                AdvanceTrip(pet,Crossing.Carry);
                for(int i=0;i<800 && Member<Relocation>(pet,"trip").Feet.X>=0;i++) pet.AdvanceMove(16,16);
                group=new[]{a};
                pet.ApplyScreens(group);
                Check(Member<bool>(pet,"missing"),"Missing pet should wait after crossing");
                pet.AdvanceMove(50,5000);
                AdvanceTrip(pet,Crossing.Climb);
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,a);
                pet.Close();
            }
            Check(TestBowl(root).Snacks==100,"Destination loss altered food");
            Console.WriteLine("PASS lost destination: bump with dish before crossing / rescue after crossing");
        }

        static void TestNoScreen(string root,Display a)
        {
            var pref=new Preferences(Path.Combine(root,"height.txt"));
            var group=new Display[0];
            using (var pet=new PetWindow(pref,SimulateRecycle,delegate {return group;}))
            {
                pet.Show();
                Member<Timer>(pet,"timer").Stop();
                pet.AdvanceMove(50,6000);
                Check(Member<bool>(pet,"missing"),"Climbed without a monitor");
                group=new[]{a};
                pet.ApplyScreens(group);
                pet.AdvanceMove(50,50);
                AdvanceTrip(pet,Crossing.Climb);
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,a);
                pet.Close();
            }
            Console.WriteLine("PASS no monitor at startup / first available screen");
        }

        static void TestLayoutChanges(string root,Display a,Display b)
        {
            var stock=TestBowl(root);
            stock.Remember(new Point(600,800));
            var pref=new Preferences(Path.Combine(root,"height.txt"));
            pref.Save(720);
            var group=new[]{a,b};
            using (var pet=new PetWindow(pref,SimulateRecycle,delegate {return group;}))
            {
                pet.Show();
                Member<Timer>(pet,"timer").Stop();
                DragTo(pet,b);
                var small=Panel("B",1920,0,1024,600);
                group=new[]{a,small};
                pet.ApplyScreens(group);
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,small);
                Check(pet.Height==560 && pref.Read()==720,"Small screen changed preferred size");
                group=new[]{a,b};
                pet.ApplyScreens(group);
                CheckHome(pet,b);
                Check(pet.Height==720,"Did not restore preferred height");
                DragTo(pet,a);
                AdvanceTrip(pet,Crossing.Lift);
                group=new[]{b};
                pet.ApplyScreens(group);
                Check(!Member<bool>(pet,"missing"),"Lost source while lifting");
                AdvanceTrip(pet,Crossing.Bump);
                Check(Member<Relocation>(pet,"trip").Right,"Wrong direction for missing right screen");
                AdvanceTrip(pet,Crossing.Done);
                CheckHome(pet,b);
                pet.Close();
            }
            Console.WriteLine("PASS resolution change during move / restore preferred size / lost destination");
        }

        static void TestLiveDisplays(string root)
        {
            var screens=Display.Connected();
            if (screens.Length<2) throw new InvalidOperationException("Two active displays required");
            var home=screens[0];
            var target=screens[1];
            Check(home.Id!=target.Id,"Ambiguous screen identity");
            Console.WriteLine("Testing "+home.Area+" -> "+target.Area);
            var stock=TestBowl(Path.Combine(root,"live"));
            stock.Remember(Middle(home));
            stock.AddSnacks(10);
            var pref=new Preferences(Path.Combine(stock.Root,"height.txt"));
            using (var pet=new PetWindow(pref,SimulateRecycle))
            {
                pet.Show();
                Application.DoEvents();
                DragTo(pet,target);
                PumpUntil(delegate {return Member<Relocation>(pet,"trip")==null;},35000,"Live transfer");
                CheckHome(pet,target);
                pet.Close();
            }
            using (var pet=new PetWindow(pref,SimulateRecycle))
            {
                pet.Show();
                Application.DoEvents();
                CheckHome(pet,target);
                DragTo(pet,home);
                PumpUntil(delegate {return Member<Relocation>(pet,"trip")==null;},35000,"Live return");
                CheckHome(pet,home);
                pet.Close();
            }
            Check(TestBowl(stock.Root).Snacks==10,"Inventory changed");
            Console.WriteLine("PASS native windows on two monitors / saved home / restart / round trip");
        }
    }
}
