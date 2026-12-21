using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        [DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);

        static void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException(name);
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (args.Length==2 && args[0]=="--editor") { Editor(args[1]); return 0; }
                string root = Path.GetFullPath("build/trial-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                string path = Path.Combine(root,"test-height.txt");
                var settings = new Preferences(path);
                if (args.Length==1 && args[0]=="--pin")
                {
                    TestCompanionPin(root);
                    return 0;
                }
                if (args.Length==1 && args[0]=="--drag")
                {
                    TestHeldAnimation(root);
                    TestMealDrag(root);
                    return 0;
                }
                if (args.Length==1 && args[0]=="--videos")
                {
                    TestVideos(root);
                    return 0;
                }
                if (args.Length==1 && args[0]=="--menus")
                {
                    TestMode(Path.Combine(root,"test-mode"));
                    TestOutsideClick(root);
                    return 0;
                }
                if (args.Length==1 && args[0]=="--offline")
                {
                    TestOfflineMeals(root);
                    return 0;
                }
                if (args.Length==1 && args[0]=="--exit")
                {
                    TestExit(root);
                    return 0;
                }
                if (args.Length==1 && args[0]=="--stability")
                {
                    TestStability(root);
                    return 0;
                }
                File.WriteAllText(path, "invalid");
                Check(settings.Read() == 180, "Fallback to 180");
                if (args.Length==1 && args[0]=="--companion")
                {
                    TestLiveCompanion(root);
                    return 0;
                }
                if (args.Length==1 && args[0]=="--screens")
                {
                    TestLiveDisplays(root);
                    return 0;
                }
                if (args.Length==1 && args[0]=="--cycle")
                {
                    TestDemo(settings);
                    return 0;
                }
                if (args.Length==1 && (args[0]=="--recycle" || args[0]=="--cross-drive"))
                {
                    RealRecycle(root,args[0]=="--cross-drive");
                    return 0;
                }
                TestCompanion();
                TestScreens(root);
                TestPlay(root);
                TestInterval(root);
                TestFolders(root);
                TestInFolder(root);
                TestInterruptedRecovery(root);
                TestMealDrag(root);
                TestHeldAnimation(root);
                TestSnacks(root);
                TestClips();
                TestLayout();
                TestRoutine();
                TestDining(root);
                TestHunger(root);
                TestQueue(root);
                TestMode(Path.Combine(root,"test-mode"));
                TestWindow(settings);
                TestExit(Path.Combine(root,"exit"));
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        static T Member<T>(PetWindow pet,string name)
        {
            return (T)typeof(PetWindow).GetField(name,System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).GetValue(pet);
        }

        static void TestDemo(Preferences settings)
        {
            using (var pet = new PetWindow(settings,SimulateRecycle))
            {
                pet.Show();
                var menu = Member<ContextMenuStrip>(pet,"menu");
                var routine = Member<Routine>(pet,"routine");
                var motion = Member<Motion>(pet,"motion");
                Unlock(pet);
                menu.Items.Find("Fast",true)[0].PerformClick();
                Check(routine.Fast, "Demo not started");
                var watch = System.Diagnostics.Stopwatch.StartNew();
                Activity last = Activity.Idle;
                bool slept = false, gamed=false;
                var poses = new HashSet<PhonePose>();
                PumpUntil(delegate {
                    if (motion.State != last)
                    {
                        Console.WriteLine("{0:n1}s {1} fatigue {2:P0}",watch.Elapsed.TotalSeconds,
                            motion.State,routine.Fatigue);
                        last = motion.State;
                    }
                    if (motion.State==Activity.Phone || routine.Waking || routine.Settling) poses.Add(routine.Pose);
                    if (motion.State==Activity.Sleep) slept=true;
                    if (motion.State==Activity.Game) gamed=true;
                    Check(Screen.PrimaryScreen.WorkingArea.Contains(pet.Bounds),"Window left work area");
                    return !routine.Fast;
                },55000,"Demo did not finish");
                Check(slept && gamed && routine.Automatic && motion.State==Activity.Idle && poses.Count==13,"Incomplete demo");
                Console.WriteLine("PASS full live demo and automatic return");
                pet.Close();
            }
        }

        static void TestClips()
        {
            using (var clip = new Clip())
            {
                foreach (int h in new int[]{72, 135, 180, 186, 360, 720})
                {
                    clip.SetHeight(h);
                    foreach (Activity state in Enum.GetValues(typeof(Activity)))
                    {
                        if (state == Activity.Phone)
                        {
                            foreach (PhonePose pose in Enum.GetValues(typeof(PhonePose)))
                            {
                                var phone = clip.Get(state,0,true,pose);
                                Check(phone.Height <= clip.TravelSize.Height && phone.Width <= clip.TravelSize.Width,
                                    "Phone out of bounds: " + pose);
                                Check(phone.GetPixel(0,0).A == 0 && phone.GetPixel(phone.Width/2,phone.Height/2).A>220,
                                    "Phone alpha: " + pose);
                                if (h==180) phone.Save("build/" + pose + ".png",ImageFormat.Png);
                            }
                            continue;
                        }
                        var frames = new HashSet<Bitmap>();
                        for (int t=0; t<=10400; t+=40)
                        {
                            Bitmap frame = clip.Get(state, t, true);
                            if (!frames.Add(frame)) continue;
                            Size max = clip.Envelope(state);
                            Check(frame.Width<=max.Width && frame.Height<=max.Height, "Bounds " + state + " " + h);
                            Check(frame.GetPixel(0,0).A==0, "Opaque top left");
                            Check(frame.GetPixel(frame.Width/2,frame.Height/2).A>230, "Missing body");
                            if (h==180) frame.Save("build/" + state + frames.Count + ".png", ImageFormat.Png);
                        }
                        Check(frames.Count>1, "No animation");
                        if (state==Activity.Walk) Check(frames.Count==8,"Gait");
                        if (state==Activity.Sleep) Check(frames.Count==4,"Breathing");
                    }
                    var face = clip.Get(Activity.Idle,0,true);
                    Check(face.Height==h, "Standing height");
                    Check(clip.Get(Activity.Idle,2300,true) != face, "Blink");
                    Check(clip.Get(Activity.Walk,100,true) != clip.Get(Activity.Walk,100,false), "Mirror");
                }
            }
            Console.WriteLine("PASS animation frames / alpha / 6 scales");
        }

        static void TestFatigue()
        {
            var area=new Rectangle(0,0,1920,1040);
            var size=new Size(162,180);
            foreach (var state in new[]{Activity.Idle,Activity.Walk,Activity.Phone,Activity.Game})
            {
                var motion=new Motion();
                var life=new Routine(motion,new Random(9));
                motion.Place(820,520,area,size);
                motion.Change(state);
                bool play=Play.IsPlaying(state);
                double deadline=3600000/(play ? 1.3 : 1);
                life.Advance(40,180,size,area,deadline-1);
                Check(life.Fatigue<1 && motion.State!=Activity.Sleep,"Early sleep: "+state);
                life.Advance(1,180,size,area,1);
                Check(life.Fatigue==1,"Wrong fatigue threshold: "+state);
                for (int i=0;i<200 && motion.State!=Activity.Sleep;i++) life.Advance(40,180,size,area);
                Check(motion.State==Activity.Sleep,"Full fatigue didn't start sleep: "+state);
                life.Advance(40,180,size,area,30000);
                Check(life.Fatigue==.5,"Sleep recovery: "+state);
                life.Advance(40,180,size,area,30000);
                Check(life.Fatigue==0 && motion.State==Activity.Idle,"Didn't wake: "+state);
            }
            var actor=new Motion();
            var mixed=new Routine(actor,new Random(1));
            mixed.Advance(40,180,size,area,5*60000);
            actor.Change(Activity.Game);
            mixed.Tap(0);
            mixed.Advance(40,180,size,area,15*60000);
            actor.Change(Activity.Phone);
            mixed.Advance(40,180,size,area,10*60000);
            Check(Math.Abs(mixed.Fatigue-.625)<1e-9,"Mixed fatigue including click reactions");
            Console.WriteLine("PASS fatigue: idle/walk 60 min, game/phone 130%, mixed 62.5%, sleep recovery 60 s");
        }

        static void TestRoutine()
        {
            TestFatigue();
            foreach (bool quick in new bool[] { false,true })
            for (int seed=1; seed<=36; ++seed)
            {
                var motion = new Motion();
                var life = new Routine(motion,new Random(seed));
                life.Resume(quick);
                var area = new Rectangle(-1680,-125,1680,935);
                int height = new int[]{72,180,720}[seed%3];
                Size envelope = new Size((int)Math.Ceiling(height*.9),height);
                motion.Place(-220,750,area,envelope);
                double asleep = 0;
                bool movedY = false, closing = false, woke = false;
                var poses = new HashSet<PhonePose>();
                int swipes=0, responses=0, gaming=0, gameMs=0, phoneMs=0, sessions=0;
                var last = PhonePose.Look;
                for (int i=0;i<62*60000/40;i++)
                {
                    var state = motion.State;
                    int y = motion.Floor;
                    double before = life.Fatigue;
                    life.Advance(40,height,envelope,area);
                    Check(life.Fatigue >= 0 && life.Fatigue <= 1,"Fatigue bounds");
                    if (state!=Activity.Sleep && motion.State==Activity.Sleep)
                        Check(life.Fatigue==1,"Fell asleep before full fatigue");
                    if (!quick && state!=Activity.Sleep)
                    {
                        double rate=Play.IsPlaying(state) ? 1.3 : 1;
                        double expected=Math.Min(1,before+40*rate/3600000);
                        Check(Math.Abs(life.Fatigue-expected)<1e-9,"Wrong fatigue in free activity");
                    }
                    if (state!=motion.State && life.Playing) sessions++;
                    if (sessions<=2 && state==Activity.Game) gameMs+=40;
                    if (sessions<=2 && state==Activity.Phone) phoneMs+=40;
                    Check(area.Contains(new Rectangle(motion.TopLeft(envelope),envelope)), "Offscreen in routine");
                    if (motion.Floor != y) movedY = true;
                    if (motion.State == Activity.Phone || life.Waking || life.Settling)
                    {
                        poses.Add(life.Pose);
                        if (life.Pose==PhonePose.Swipe && last!=life.Pose) swipes++;
                        if (life.Pose==PhonePose.Smile && last==PhonePose.Look) responses++;
                        if (life.Pose==PhonePose.Doze) closing = true;
                        last = life.Pose;
                    }
                    if (state == Activity.Game && life.Fatigue>before) gaming++;
                    if (state == Activity.Sleep)
                    {
                        asleep += 40;
                        if (motion.State == Activity.Idle) { woke = true; break; }
                    }
                }
                Check(gaming>0 && movedY && woke && closing, "Incomplete daily cycle, seed " + seed);
                if (!quick)
                {
                    Check(gameMs>=900000 && gameMs<=902000,"Game length "+gameMs);
                    Check(phoneMs>=600000 && phoneMs<=615000,"Phone length "+phoneMs);
                    Check(sessions==4,"Expected two games and two phone sessions before bed");
                    if (seed==1) Console.WriteLine("PASS first game {0:F1}s, first phone {1:F1}s, sleep {2:F1}s after 4 sessions",
                        gameMs/1000.0,phoneMs/1000.0,asleep/1000.0);
                }
                Check(swipes==responses && swipes>=3,"Swipe without reaction");
                foreach (PhonePose p in Enum.GetValues(typeof(PhonePose))) Check(poses.Contains(p),"Missed "+p);
                Check(!life.Fast && life.Fatigue==0 && asleep==(quick?8000:60000),"Wake deadline");
                life.Manual(Activity.Phone);
                for (int i=0;i<4000;i++) life.Advance(40,height,envelope,area);
                Check(!life.Automatic && motion.State==Activity.Phone && life.Fatigue==0,"Manual mode");
            }
            Console.WriteLine("PASS 72 autonomous cycles / swipe responses / fatigue / naps / manual control");
        }

        static void TestLayout()
        {
            var bounds = new Rectangle(-1920, -160, 1920, 1040);
            var envelope = new Size(129,180);
            var motion = new Motion();
            motion.Place(-4000, -999, bounds, envelope);
            Check(motion.TopLeft(envelope)==bounds.Location, "Clamp");
            motion.Change(Activity.Walk);
            int turns=0;
            for (int i=0;i<5000;i++)
            {
                bool wasLeft = motion.FacesLeft;
                motion.Advance(16,180,envelope,bounds);
                if (wasLeft != motion.FacesLeft) turns++;
                Check(bounds.Contains(new Rectangle(motion.TopLeft(envelope),envelope)), "Walk offscreen");
            }
            Check(turns>=5, "No turn");
            double x = motion.X;
            motion.Change(Activity.Sleep);
            motion.Advance(4000,180,envelope,bounds);
            Check(x==motion.X, "Sleep drift");
            Console.WriteLine("PASS positioning / edge turn / sleep");
        }

        static void SendMouse(Form window, int msg, int w, int x, int y)
        {
            SendMessage(window.Handle,msg,new IntPtr(w),new IntPtr((y<<16)|(x&65535)));
        }

        static void PumpUntil(Func<bool> ready, int limit, string label)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!ready() && watch.ElapsedMilliseconds<limit)
            {
                System.Threading.Thread.Sleep(10);
                Application.DoEvents();
            }
            Check(ready(),label);
        }

        static void TestWindow(Preferences settings)
        {
            using (var pet = new PetWindow(settings,SimulateRecycle))
            using (new SimulatedDrag(pet))
            {
                pet.Show();
                Application.DoEvents();
                var firstBowl=Member<BowlWindow>(pet,"bowl");
                var paw=new Point(pet.Left+pet.Width/2-46,pet.Bottom-75);
                Check(firstBowl.Bounds.Contains(paw) && WindowFromPoint(paw)==pet.Handle,"Near paw hit test");
                Check(WindowFromPoint(new Point(firstBowl.Left+firstBowl.Width/2,firstBowl.Bottom-12))==firstBowl.Handle,
                    "Bowl no longer clickable while held");
                PumpUntil(delegate {return Member<Dining>(pet,"dining").State==Visit.None;},2300,"Set bowl down");
                Check(pet.Height==180 && pet.TopMost && !pet.ShowInTaskbar, "Window size or style");
                Point middle = pet.PointToScreen(new Point(pet.Width/2,80));
                PumpUntil(delegate {return WindowFromPoint(middle)==pet.Handle;}, 900,"Body not clickable");
                Check(WindowFromPoint(pet.Location)!=pet.Handle,"Transparent corner blocked");
                var before = pet.Location;
                SendMouse(pet,0x201,1,65,80);
                SendMouse(pet,0x200,1,25,20);
                SendMouse(pet,0x202,0,65,80);
                Application.DoEvents();
                Check(pet.Left==before.X-40 && pet.Top==before.Y-60, "Drag");
                SendMouse(pet,0x20a,120<<16,middle.X,middle.Y);
                Check(pet.Height==186 && settings.Read()==186, "Wheel or save height: bounds " + pet.Bounds + ", saved " + settings.Read());
                Unlock(pet);
                int bottom = pet.Bottom;
                SendMouse(pet,0x203,1,66,90);
                SendMouse(pet,0x202,0,66,90);
                Check(pet.Height<186 && pet.Bottom==bottom,"Double click into walk");
                int start = pet.Left;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                while (watch.ElapsedMilliseconds < 380)
                {
                    Application.DoEvents();
                    System.Threading.Thread.Sleep(8);
                }
                Check(pet.Left < start - 10 && pet.Bottom==bottom,"Walk tick / registration");
                SendMouse(pet,0x204,2,60,90);
                SendMouse(pet,0x205,0,60,90);
                Application.DoEvents();
                var menu = Member<ContextMenuStrip>(pet,"menu");
                Check(menu.Visible && menu.Items["TestMode"].Available,"Context menu");
                menu.Items.Find("DemoSleep",true)[0].PerformClick();
                menu.Close();
                Check(pet.Height==163 && pet.Bottom==bottom,"Sleep feet");
                pet.Switch(Activity.Idle);
                Check(pet.Height==186 && pet.Bottom==bottom,"Wake");
                menu.Items.Find("DemoPhone",true)[0].PerformClick();
                Check(pet.Height==163 && pet.Bottom==bottom,"Phone via menu");
                menu.Items.Find("Fast",true)[0].PerformClick();
                PumpUntil(delegate {return pet.Height < 186;},2600,"Quick start");
                var pointer=pet.PointToScreen(new Point(50,66));
                SendMouse(pet,0x201,1,50,66);
                var motion=Member<Motion>(pet,"motion");
                double heldX=motion.X;
                int heldY=motion.Floor;
                watch.Restart();
                PumpUntil(delegate {return watch.ElapsedMilliseconds>260;},1000,"Hold timer");
                Check(motion.X==heldX && motion.Floor==heldY,"Walk during drag");
                pointer.Offset(-30,-20);
                var local=pet.PointToClient(pointer);
                SendMouse(pet,0x200,1,local.X,local.Y);
                local=pet.PointToClient(pointer);
                SendMouse(pet,0x202,0,local.X,local.Y);
                Check(motion.X==Math.Round(heldX)-30 && motion.Floor==heldY-20, "Drag while walking");
                PumpUntil(delegate {return pet.Height==163;},4200,"Automatic phone after drop");
                menu.Items["Automatic"].PerformClick();
                Check(pet.Height==186, "Return to normal");
                TestBowlWindow(pet,settings);
                pet.Close();
            }
            using (var pet = new PetWindow(settings,SimulateRecycle))
            {
                pet.Show();
                Application.DoEvents();
                Check(pet.Height==186,"Reopen");
                var restored=Member<BowlWindow>(pet,"bowl");
                Check(new Point(restored.Left+restored.Width/2,restored.Bottom)==
                    Member<FoodBowl>(pet,"stock").LastPosition(),"Bowl restored");
                pet.Close();
            }
            Console.WriteLine("PASS live window / hit testing / drag / wheel / actions / walk timer / menu / reopen");
        }
    }
}
