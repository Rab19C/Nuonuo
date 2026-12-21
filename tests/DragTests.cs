using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        // SendMouse drives the test window synchronously. Ignore unrelated queued
        // mouse movement from the desktop while the simulated button is down.
        sealed class SimulatedDrag : IMessageFilter,IDisposable
        {
            readonly PetWindow pet;
            public SimulatedDrag(PetWindow pet) { this.pet=pet; Application.AddMessageFilter(this); }
            public bool PreFilterMessage(ref Message message)
            {
                return message.Msg==0x200 && message.HWnd==pet.Handle && pet.Capture &&
                    (message.WParam.ToInt64()&1)==0;
            }
            public void Dispose() { Application.RemoveMessageFilter(this); }
        }

        static void WaitForHeldFrame(PetWindow pet,int timeout)
        {
            var motion=Member<Motion>(pet,"motion");
            var frame=Member<Bitmap>(pet,"shown");
            var action=motion.State;
            double x=motion.X;
            int y=motion.Floor;
            PumpUntil(()=>Member<Bitmap>(pet,"shown")!=frame,timeout,"Frozen "+action+" while holding still");
            Check(pet.Capture && Member<bool>(pet,"dragging") && action==motion.State &&
                motion.X==x && motion.Floor==y,String.Format("Held {0} ({1},{2}) became {3} ({4},{5}), capture={6}, pointer={7}",
                action,x,y,motion.State,motion.X,motion.Floor,pet.Capture,Member<Point>(pet,"lastPointer")));
        }

        static void TestHeldAnimation(string root)
        {
            using (var pet=NewPet(Path.Combine(root,"held")))
            using (new SimulatedDrag(pet))
            {
                var motion=Member<Motion>(pet,"motion");
                var routine=Member<Routine>(pet,"routine");
                var table=Member<Dining>(pet,"dining");
                var area=Member<Rectangle>(pet,"desktop");
                var size=Member<Clip>(pet,"clip").TravelSize;
                motion.Place(area.Left+area.Width*2/3,area.Top+area.Height*2/3,area,size);
                motion.Change(Activity.Walk);
                motion.WalkTo(new Point((int)motion.X-80,motion.Floor));
                pet.UpdateSprite();
                double startX=motion.X,fullness=table.Fullness,fatigue=routine.Fatigue;
                int startY=motion.Floor;
                var pointer=pet.PointToScreen(new Point(50,55));
                SendMouse(pet,0x201,1,50,55);
                WaitForHeldFrame(pet,900);
                pointer.Offset(-42,-24);
                var move=pet.PointToClient(pointer);
                SendMouse(pet,0x200,1,move.X,move.Y);
                Check(motion.X==startX-42 && motion.Floor==startY-24,"Lost original grab point");
                WaitForHeldFrame(pet,900);
                WaitForHeldFrame(pet,900);
                Check(fullness==table.Fullness && fatigue==routine.Fatigue,"Hold changed hunger or fatigue");
                SendMouse(pet,0x202,0,50,55);
                PumpUntil(()=>routine.Fatigue>fatigue && table.Fullness<fullness,1000,"Life did not resume");
                foreach (var state in new[]{Activity.Idle,Activity.Sleep,Activity.Phone,Activity.Game})
                {
                    pet.Switch(state);
                    SendMouse(pet,0x201,1,50,55);
                    WaitForHeldFrame(pet,2300);
                    SendMouse(pet,0x200,1,20,30);
                    WaitForHeldFrame(pet,2300);
                    SendMouse(pet,0x202,0,50,55);
                    Check(!routine.Interaction.Active && !pet.Capture,"Drag became a tap");
                }
                DragWindow(pet,0,0);
                Check(routine.Interaction.Active,"Missing tap reaction");
                SendMouse(pet,0x201,1,50,55);
                WaitForHeldFrame(pet,900);
                PumpUntil(()=>!routine.Interaction.Active,2500,"Held reaction did not finish");
                pet.Capture=false;
                Check(!Member<bool>(pet,"dragging"),"Lost capture left drag active");
                var stock=Member<FoodBowl>(pet,"stock");
                stock.AddSnacks(10);
                table.Call(false);
                for(int i=0;i<1000 && table.State!=Visit.Eating;i++) table.Advance(40);
                Check(table.State==Visit.Eating,"Meal setup failed");
                pet.UpdateSprite();
                SendMouse(pet,0x201,1,50,55);
                WaitForHeldFrame(pet,900);
                SendMouse(pet,0x200,1,20,30);
                for(int i=0;i<5;i++) WaitForHeldFrame(pet,900);
                Check(stock.Snacks==10 && table.Fullness==0,"A held pet consumed food");
                SendMouse(pet,0x202,0,50,55);
                Check(table.State==Visit.Approach,"Pet did not return to the bowl");
                RunVisit(table,10);
                Check(stock.Snacks==0 && table.Fullness==100,"Wrong meal after drag");
                pet.Close();
            }
            Console.WriteLine("PASS stationary hold, drag then stop, anchor, clocks, all five actions, reactions and lost capture");
        }

        static void DragWindow(Form window,int dx,int dy)
        {
            int x=window.Width/2, y=window.Height/2;
            SendMouse(window,0x201,1,x,y);
            SendMouse(window,0x200,1,x+dx,y+dy);
            SendMouse(window,0x202,0,x,y);
        }

        static void CheckLocked(PetWindow pet,Dining d)
        {
            Visit before=d.State;
            string pose=d.Pose;
            Rectangle bounds=pet.Bounds;
            Check(d.DragLocked,"Unlocked during "+before);
            DragWindow(pet,-45,-35);
            SendMouse(pet,0x203,1,30,25);
            SendMouse(pet,0x202,0,30,25);
            Check(!pet.Capture && !Member<bool>(pet,"dragging") && pet.Bounds==bounds &&
                d.State==before && d.Pose==pose && d.DragLocked,"Drag or double click interrupted "+before);
        }

        static void TestMealDrag(string root)
        {
            string path=Path.Combine(root,"drag");
            var stock=TestBowl(path);
            var area=Screen.PrimaryScreen.WorkingArea;
            stock.Remember(new Point(area.Right-530,area.Bottom-130));
            var now=DateTime.UtcNow;
            new Hunger(path,now).Save(now.AddMinutes(-121));
            using (var pet=new PetWindow(new Preferences(Path.Combine(path,"height.txt")),SimulateRecycle))
            {
                pet.Show();
                Application.DoEvents();
                var bowl=Member<BowlWindow>(pet,"bowl");
                var d=Member<Dining>(pet,"dining");
                stock=Member<FoodBowl>(pet,"stock");
                Check(d.State==Visit.Collapsed,"Expected hungry startup");
                CheckLocked(pet,d);
                SendMouse(pet,0x201,1,40,26);
                stock.AddSnacks(100);
                PumpUntil(delegate { return d.State==Visit.Rise; },1500,"Holding pet paused hunger animation");
                SendMouse(pet,0x202,0,40,26);
                CheckLocked(pet,d);
                PumpUntil(delegate { return d.State==Visit.Approach; },2200,"Did not start running");
                CheckLocked(pet,d);
                PumpUntil(delegate { return d.State==Visit.Eating && stock.Snacks==99; },6500,"Missing first swallow");
                Check(!d.Collapsed && d.RecoveryLeft==9,"First bite");
                CheckLocked(pet,d);
                var oldBowl=d.Bowl;
                DragWindow(bowl,-100,-40);
                Check(d.State==Visit.Approach && d.Bowl!=oldBowl && d.RecoveryLeft==9,"Recovery bowl relocation");
                CheckLocked(pet,d);
                SendMouse(pet,0x20a,120<<16,50,50);
                Check(d.RecoveryLeft==9 && d.DragLocked,"Resize reset recovery");

                // Advance the remaining bites without waiting for the wall clock.
                var timer=Member<Timer>(pet,"timer");
                timer.Stop();
                bool chewing=false, full=false, left=false;
                for(int t=0;t<80000 && d.Active;t+=40)
                {
                    d.Advance(40);
                    if (!d.Active) break;
                    Check(d.DragLocked,"Unlocked too early during "+d.State);
                    if (d.State==Visit.Eating && stock.Snacks==90 && !chewing) { CheckLocked(pet,d); chewing=true; }
                    if (d.State==Visit.Full && !full) { CheckLocked(pet,d); full=true; }
                    if (d.State==Visit.Leave && !left) { CheckLocked(pet,d); left=true; }
                }
                Check(chewing && full && left && !d.DragLocked && stock.Snacks==90 && d.Fullness==100,"Recovery incomplete");
                var prior=pet.Location;
                DragWindow(pet,60,-30);
                Check(pet.Location!=prior,"Did not unlock on return to routine");
                d.Preview();
                CheckLocked(pet,d);
                d.Advance(3400);
                CheckLocked(pet,d);
                d.Advance(700);
                Check(!d.DragLocked && stock.Snacks==90,"Preview did not unlock");

                d.Call(false);
                for(int i=0;i<1000 && stock.Snacks>89;i++) d.Advance(40);
                Check(d.State==Visit.Eating && !d.DragLocked && stock.Snacks==89,"Normal meal");
                prior=pet.Location;
                DragWindow(pet,90,-60);
                Check(pet.Location!=prior && d.State==Visit.Approach,"Normal meal did not resume after pet drag");
                for(int i=0;i<1000 && stock.Snacks>88;i++) d.Advance(40);
                oldBowl=d.Bowl;
                DragWindow(bowl,120,50);
                Check(d.State==Visit.Approach && d.Bowl!=oldBowl && stock.Snacks==88,"Normal bowl reroute");
                RunVisit(d,8);
                Check(stock.Snacks==80 && d.Fullness==100,"Drag changed meal size");
                pet.Close();
            }
            Console.WriteLine("PASS mouse lock from collapse through departure, preview, normal drag and bowl reroute");
        }

        static void TestInterruptedRecovery(string root)
        {
            string path=Path.Combine(root,"recovery");
            var stock=TestBowl(path);
            var now=DateTime.UtcNow;
            new Hunger(path,now).Save(now.AddMinutes(-121));
            Supply(stock,10);
            var area=new Rectangle(0,0,1920,1080);
            var size=new Size(162,180);
            var m=new Motion();
            m.Place(1450,970,area,size);
            var d=new Dining(m,new Routine(m,new Random(4)),stock,new Random(1));
            d.Arrange(area,size,180);
            for(int i=0;i<1500 && stock.Count>7;i++) d.Advance(40);
            Check(d.RecoveryLeft==7 && d.DragLocked,"Partial recovery");
            foreach (string file in Directory.GetFiles(stock.Folder))
                File.Move(file,Path.Combine(path,Path.GetFileName(file)));
            stock=TestBowl(path);
            d=new Dining(m,new Routine(m,new Random(5)),stock,new Random(5));
            d.Arrange(area,size,180);
            for(int i=0;i<1000 && d.State!=Visit.Waiting;i++) d.Advance(40);
            Check(d.DragLocked && d.RecoveryLeft==7 && d.State==Visit.Waiting,"Restart lost pending meal");
            stock.AddSnacks(10);
            RunVisit(d,7);
            Check(!d.DragLocked && stock.Count==3 && new Hunger(path,DateTime.UtcNow).RecoveryLeft==0,"Refill after restart");
            Console.WriteLine("PASS partial recovery across restart and missing food / exact seven left");
        }
    }
}
