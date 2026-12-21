using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Nuonuo
{
    static partial class Tests
    {
        static void TestCompanion()
        {
            var screen=new Rectangle(-1920,-400,1920,1040);
            foreach (var relative in new[] {new Rectangle(120,50,900,700),new Rectangle(550,10,1300,980),
                new Rectangle(0,0,1920,660),new Rectangle(80,440,1490,460)})
            foreach (int wanted in new[]{72,180,270,720})
            {
                var app=relative;
                app.Offset(screen.Location);
                var layout=DeskLayout.ForWindow(app,screen,wanted);
                int h=layout.Height;
                Check(layout.Fits && h<=wanted,"No space for desk "+app+" "+wanted);
                var pet=new Rectangle(layout.Seat.X-(int)(h*.45),layout.Seat.Y-h,(int)(h*.9),h);
                var tower=new Rectangle(layout.Tower,new Size(DeskLayout.TowerWidth(h),DeskLayout.TowerHeight(h)));
                int dishWidth=Dining.DishWidth(screen,h);
                var dish=new Rectangle(layout.Dish.X-dishWidth/2,layout.Dish.Y-(int)(dishWidth*.66),dishWidth,(int)(dishWidth*.66));
                foreach (var rect in new[]{pet,tower,dish})
                    Check(screen.Contains(rect) && !app.IntersectsWith(rect),"Bad desk "+app+" "+rect);
                Check(!pet.IntersectsWith(dish) && !pet.IntersectsWith(tower) && !tower.IntersectsWith(dish),"Desk collision");
                Check(tower.Right<app.Left+app.Width/2 && pet.Left>app.Left+app.Width/2,"Desk swapped sides");
                Check(tower.Bottom+DeskLayout.Inset(h)==pet.Bottom,"Unlevel console");
                if (relative.Left==120 && wanted==180)
                    Check(tower.Right<app.Left-layout.Edge && pet.Left==app.Right && tower.Bottom==app.Bottom+DeskArt.Foot(layout.Edge),"Desk too far");
                for(int i=0;i<4;i++)
                {
                    var strip=DeskArt.Strip(app.Size,layout.Edge,i);
                    strip.Offset(app.Location);
                    Check(!app.IntersectsWith(strip),"Frame covered content");
                }
            }
            foreach (int height in new[]{72,180,270,720})
            foreach (Point start in new[]{screen.Location,new Point(screen.Right,screen.Bottom)})
            {
                var free=DeskLayout.ForPlay(start,height,screen);
                var tv=new Rectangle(free.Monitor,DeskArt.MiniSize(free.Height));
                var console=new Rectangle(free.Tower,new Size(DeskLayout.TowerWidth(free.Height),DeskLayout.TowerHeight(free.Height)));
                Check(free.Fits && screen.Contains(tv) && screen.Contains(console),"Play desk off screen");
                Check(console.Right<tv.Left && tv.Right<free.Seat.X && tv.Bottom==console.Bottom &&
                    tv.Bottom+DeskLayout.Inset(height)==free.Seat.Y,"Play desk flipped or floating");
            }
            Check(!DeskLayout.ForWindow(screen,screen,180).Fits,"Maximized window covered");
            var motion=new Motion();
            var routine=new Routine(motion,new Random(17));
            routine.Seat=new Point(-800,240);
            var size=new Size(162,180);
            motion.Place(-800,240,screen,size);
            routine.Accompany(true,false);
            for (int i=0;i<30000;i++) routine.Advance(40,180,size,screen);
            Check(motion.State==Activity.Game && routine.Automatic && routine.Fatigue>.4,"Stopped after 15 minutes");
            for (int i=0;i<50000 && motion.State!=Activity.Sleep;i++) routine.Advance(40,180,size,screen);
            Check(motion.State==Activity.Sleep && routine.Fatigue==1,"No companion sleep");
            for (int i=0;i<1520;i++) routine.Advance(40,180,size,screen);
            Check(motion.State==Activity.Game && routine.Companion,"No game after sleep");
            routine.SetAway(true,false);
            int phones=0;
            for (int i=0;i<40000;i++)
            {
                var old=motion.State;
                routine.Advance(40,180,size,screen);
                Check(motion.State!=Activity.Game,"Played while minimized");
                if (motion.State==Activity.Phone && old!=Activity.Phone && ++phones==3) break;
            }
            Check(phones==3,"No independent activities");
            routine.SetAway(false,false);
            Check(motion.State==Activity.Walk,"Did not interrupt phone");
            for(int i=0;i<1000 && motion.State!=Activity.Game;i++) routine.Advance(40,180,size,screen);
            Check(motion.State==Activity.Game,"Did not resume");
            routine.Accompany(false,false);
            Check(!routine.Companion && motion.State==Activity.Idle,"No exit");
            Console.WriteLine("PASS fixed sides / level bases / 72..720 / sleep / 3 phone sessions without gaming / resume");
        }

        // The optional desktop test only touches its own disposable editor.
        static void Editor(string token)
        {
            using(var editor=new Form { Text=token, StartPosition=FormStartPosition.Manual, Bounds=new Rectangle(210,125,690,490) })
            using(var input=new TextBox { Multiline=true, Dock=DockStyle.Fill, Font=new Font("Microsoft YaHei UI",16) })
            using(var close=new Timer { Interval=90000 })
            {
                editor.Controls.Add(input);
                if (token.StartsWith("Nuonuo-Menu-",StringComparison.Ordinal))
                {
                    // Reserve an empty area for a click outside the text box.
                    editor.Padding=new Padding(0,0,0,100);
                    editor.MouseDown+=delegate { editor.Text=token+"-blank"; };
                }
                input.TextChanged+=delegate { editor.Text=token+"-"+input.Text.Length; };
                editor.Shown+=delegate { input.Focus(); };
                close.Tick+=delegate { editor.Close(); };
                close.Start();
                Application.Run(editor);
            }
        }

        [DllImport("user32.dll")] static extern bool IsChild(IntPtr parent,IntPtr child);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle,int command);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr handle);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr handle,int index);
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);

        // Check just one opaque hair pixel over this test's own blank editor.
        // WindowFromPoint must still hit the text box behind the visible hair.
        static bool HairVisible(PetWindow pet,WindowTarget target,Point sample)
        {
            if (!IsChild(target.Handle,WindowFromPoint(sample))) return false;
            var frame=Member<Bitmap>(pet,"shown");
            var expected=frame.GetPixel(sample.X-pet.Left,sample.Y-pet.Top);
            Check(expected.A>=245 && expected.R<220,"Expected solid hair "+expected+" "+pet.Bounds+" "+sample);
            return PixelMatches(sample,expected);
        }

        static bool PixelMatches(Point sample,Color expected)
        {
            using(var pixel=new Bitmap(1,1))
            {
                using(var g=Graphics.FromImage(pixel))
                    g.CopyFromScreen(sample,Point.Empty,pixel.Size);
                var c=pixel.GetPixel(0,0);
                return Math.Abs(c.R-expected.R)+Math.Abs(c.G-expected.G)+Math.Abs(c.B-expected.B)<25;
            }
        }

        static void TestBowlOverlap(string root,WindowTarget target)
        {
            using(var pet=NewPet(Path.Combine(root,"bowl-layer")))
            {
                Member<Timer>(pet,"timer").Stop();
                var bowl=Member<BowlWindow>(pet,"bowl");
                var table=Member<Dining>(pet,"dining");
                var stock=Member<FoodBowl>(pet,"stock");
                var motion=Member<Motion>(pet,"motion");
                pet.StartCompanion(target,false);
                var app=target.Bounds;
                var focus=GetForegroundWindow();
                // Half in the editor and half outside. Only the outside half accepts drops.
                table.Drag(new Point(app.Left,app.Top+210),false);
                pet.UpdateSprite();
                var inside=new Point(app.Left+20,bowl.Bottom-12);
                var outside=new Point(app.Left-20,bowl.Bottom-12);
                using(var empty=Clip.Render("bowlEmpty",bowl.Width,true))
                {
                    var color=empty.GetPixel(inside.X-bowl.Left,inside.Y-bowl.Top);
                    PumpUntil(()=>PixelMatches(inside,color),1200,"Bowl clipped at application edge");
                    Check(IsChild(target.Handle,WindowFromPoint(inside)) && WindowFromPoint(outside)==bowl.Handle,
                        "Bowl hit testing across application edge");
                }

                stock.AddSnacks(10);
                table.Drag(new Point(app.Left+130,app.Top+310),false);
                table.Call(true);
                for(int i=0;i<1000 && table.State!=Visit.Carry;i++) table.Advance(40);
                Check(table.State==Visit.Carry,"No carry across editor");
                using(var full=Clip.Render("bowlFull",table.DisplayWidth,true))
                for(int i=0;i<4;i++)
                {
                    if (i>0) table.Advance(Clip.WalkPeriod/4);
                    if (i==2) SetWindowPos(target.Handle,new IntPtr(-1),0,0,0,0,19);
                    pet.UpdateSprite();
                    Check(app.Contains(bowl.Bounds) && table.State==Visit.Carry,"Carry outside test area");
                    var sample=new Point(bowl.Left+bowl.Width/2,bowl.Bottom-13);
                    var expected=full.GetPixel(full.Width/2,full.Height-13);
                    var paw=new Point((int)Math.Round(motion.X)+(table.Right?46:-46),motion.Floor-75);
                    var fur=Member<Bitmap>(pet,"shown").GetPixel(paw.X-pet.Left,paw.Y-pet.Top);
                    PumpUntil(()=>PixelMatches(sample,expected) && PixelMatches(paw,fur),1500,
                        "Missing bowl or near paw over editor at "+table.Pose);
                    Check(IsChild(target.Handle,WindowFromPoint(sample)) && IsChild(target.Handle,WindowFromPoint(paw)),
                        "Bowl or paw blocked input");
                    // Hidden system windows can sit between the two visible layers.
                    var above=pet.Overlap.Handle;
                    for(int z=0;z<256 && above!=IntPtr.Zero && above!=bowl.Overlap.Handle;z++)
                        above=GetWindow(above,3);
                    Check(bowl.Overlap.Visible && pet.Overlap.Visible && above==bowl.Overlap.Handle,
                        "Bowl rim behind rear paw");
                }
                Check(focus==GetForegroundWindow() && stock.Snacks==10,"Carry changed focus or consumed food");
                ChangeVisibility(target,pet,true);
                Check(!bowl.Overlap.Visible && bowl.Region==null &&
                    WindowFromPoint(new Point(bowl.Left+bowl.Width/2,bowl.Bottom-13))==bowl.Handle,
                    "Minimize did not restore bowl input");
                ChangeVisibility(target,pet,false);
                Check(bowl.Overlap.Visible && bowl.Overlap.Bounds==bowl.Bounds,"Bowl missing after restore");
                Member<ContextMenuStrip>(pet,"menu").Items["Automatic"].PerformClick();
                Check(!bowl.Overlap.Visible && bowl.Region==null,"Bowl remained clipped after ending companion mode");
                pet.Close();
                Check(bowl.Overlap==null,"Bowl overlay not released");
            }
            Console.WriteLine("PASS partial and full bowl over editor, four carry poses, paw and input, minimize, detach");
        }

        static void TypeInEditor(WindowTarget target,Process process,string token,int count)
        {
            var point=target.Bounds.Location;
            point.Offset(82,91);
            IntPtr edit=WindowFromPoint(point);
            int id;
            GetWindowThreadProcessId(edit,out id);
            Check(id==process.Id && IsChild(target.Handle,edit),"Selected content was blocked");
            SendMessage(edit,0x102,new IntPtr('a'),IntPtr.Zero);
            PumpUntil(delegate {
                process.Refresh();
                return process.MainWindowTitle==token+"-"+count;
            },1500,"Editor didn't receive letter "+count);
        }

        static void ChangeVisibility(WindowTarget target,PetWindow pet,bool minimize)
        {
            ShowWindowAsync(target.Handle,minimize ? 6 : 9);
            PumpUntil(delegate {return target.Minimized==minimize && target.Bounds.IsEmpty==minimize;},2200,"Window visibility");
            pet.UpdateSprite();
            var desk=Member<GameDesk>(pet,"desk");
            Check(desk.MonitorVisible!=minimize && desk.TowerVisible!=minimize,"TV visibility");
        }

        static void TestLiveCompanion(string root)
        {
            TestCompanion();
            string token="Nuonuo-"+Guid.NewGuid().ToString("N").Substring(0,8);
            var setup=TestBowl(root);
            setup.Remember(new Point(480,380));
            var prefs=new Preferences(Path.Combine(root,"height.txt"));
            var box=new Rectangle(0,0,1920,1040);
            var size=new Size(162,180);
            using(var app=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--editor "+token)
                { UseShellExecute=false,CreateNoWindow=true }))
            try
            {
                PumpUntil(delegate {app.Refresh(); return app.MainWindowHandle!=IntPtr.Zero;},5000,"No editor");
                var target=WindowTarget.OpenWindows().Find(t=>t.Title==token && t.Handle==app.MainWindowHandle);
                Check(target!=null,"Editor missing");
                TestBowlOverlap(root,target);
                var old=target.Bounds;
                using (var pet=new PetWindow(prefs,SimulateRecycle))
                {
                    pet.Show();
                    Application.DoEvents();
                    var menu=Member<ContextMenuStrip>(pet,"menu");
                    using (var click=new Timer { Interval=160 })
                    {
                        click.Tick+=delegate {
                            click.Stop();
                            foreach(Form form in Application.OpenForms)
                            {
                                var picker=form as CompanionPicker;
                                if (picker==null) continue;
                                picker.Controls["Search"].Text=token;
                                var items=(ListBox)picker.Controls["OpenWindows"];
                                Check(items.Items.Count==1 && ((WindowTarget)items.SelectedItem).Handle==target.Handle,"Wrong picker result");
                                ((Button)picker.Controls["Accept"]).PerformClick();
                                return;
                            }
                        };
                        click.Start();
                        menu.Items["Companion"].PerformClick();
                    }
                    var life=Member<Routine>(pet,"routine");
                    var motion=Member<Motion>(pet,"motion");
                    var dining=Member<Dining>(pet,"dining");
                    var stock=Member<FoodBowl>(pet,"stock");
                    var desk=Member<GameDesk>(pet,"desk");
                    var timer=Member<Timer>(pet,"timer");
                    PumpUntil(delegate { return life.Companion && motion.State==Activity.Game && desk.MonitorVisible && desk.TowerVisible; },2000,"No companion");
                    Check(!desk.PlayingVideo && old==target.Bounds && !old.IntersectsWith(pet.Bounds) && !old.IntersectsWith(desk.TowerBounds),"Pet covered app");
                    Check(target.Pinned && desk.TowerBounds.Right<old.Left && pet.Left>=old.Right,"Not pinned or wrong sides");
                    int pinned=0;
                    foreach (Form form in Application.OpenForms)
                        if (form is Decoration && form.Visible && (GetWindowLong(form.Handle,-20)&8)!=0) pinned++;
                    Check(pinned==5,"Not all four edges and tower pinned");
                    Check(WindowTarget.At(new Point(old.Left+100,old.Top+99)).Handle==target.Handle,"Drag picker");
                    TypeInEditor(target,app,token,1);
                    timer.Stop();
                    var foreground=GetForegroundWindow();
                    life.Advance(40,180,size,box,3000000);
                    for(int i=0;i<40 && motion.State!=Activity.Sleep;i++) life.Advance(40,180,size,box);
                    pet.UpdateSprite();
                    Check(motion.State==Activity.Sleep && desk.MonitorVisible && desk.TowerVisible,"Desk lost on sleep");
                    TypeInEditor(target,app,token,2);
                    life.Advance(40,180,size,box,60000);
                    life.Advance(40,180,size,box);
                    Check(motion.State==Activity.Game,"No resume after nap");
                    dining.Advance(40,7300000);
                    pet.UpdateSprite();
                    Check(dining.Collapsed && desk.MonitorVisible && desk.TowerVisible,"No desk at collapse");
                    TypeInEditor(target,app,token,3);
                    stock.AddSnacks(10);
                    for (int i=0;i<1600 && dining.State!=Visit.Eating;i++) dining.Advance(40);
                    pet.UpdateSprite();
                    Check(dining.State==Visit.Eating && desk.MonitorVisible && desk.TowerVisible,"No desk during meal");
                    TypeInEditor(target,app,token,4);
                    Check(foreground==GetForegroundWindow(),"Focus changed during activities");
                    RunVisit(dining,10);
                    for(int i=0;i<2000 && motion.State!=Activity.Game;i++) life.Advance(40,180,size,box);
                    pet.UpdateSprite();
                    Check(motion.State==Activity.Game && stock.Count==0,"No resume after recovery");
                    Check(old==target.Bounds,"App changed during meals");
                    Console.WriteLine("PASS picked private editor / input during game, sleep, collapse, eating / automatic return");
                    ChangeVisibility(target,pet,true);
                    motion.Place(1480,780,box,size);
                    life.Advance(40,180,size,box,4000000);
                    life.Advance(40,180,size,box,23000);
                    double before=life.Fatigue;
                    Check(motion.State==Activity.Sleep && before>0 && before<1,"Sleep fixture");
                    ChangeVisibility(target,pet,false);
                    Check(motion.State==Activity.Sleep && life.Fatigue==before && motion.X==1480,"Interrupted sleep");
                    life.Advance(40,180,size,box,37000);
                    pet.UpdateSprite();
                    for(int i=0;i<2000 && motion.State!=Activity.Game;i++) life.Advance(40,180,size,box);
                    Check(motion.State==Activity.Game && motion.X==life.Seat.X,"Stayed away after sleep");
                    ChangeVisibility(target,pet,true);
                    stock.AddSnacks(10);
                    dining.Call(false);
                    for(int i=0;i<1600 && stock.Count>7;i++) dining.Advance(40);
                    Check(dining.State==Visit.Eating && stock.Count==7,"Three-bite fixture");
                    ChangeVisibility(target,pet,false);
                    Check(dining.State==Visit.Eating && stock.Count==7,"Interrupted meal");
                    for(int i=0;i<2000 && dining.Active;i++) dining.Advance(40);
                    pet.UpdateSprite();
                    for(int i=0;i<2000 && motion.State!=Activity.Game;i++) life.Advance(40,180,size,box);
                    Check(motion.State==Activity.Game && stock.Count==0,"Did not finish seven remaining bites");
                    Console.WriteLine("PASS pin app, tower, bezel / restore 23s into nap / 3 bites eaten, 7 left / return to seat");
                    timer.Start();
                    SetWindowPos(target.Handle,IntPtr.Zero,1100,85,710,780,20);
                    PumpUntil(delegate {return pet.Left>=target.Bounds.Right && desk.TowerBounds.Right<target.Bounds.Left;},2000,"Swapped sides near right edge");
                    var clip=Member<Clip>(pet,"clip");
                    Check(Member<Bitmap>(pet,"shown")==clip.Get(Activity.Game,motion.Elapsed,true),"Controller facing away from editor");
                    SetWindowPos(target.Handle,IntPtr.Zero,370,140,800,535,20);
                    PumpUntil(delegate {return Member<Rectangle>(pet,"protectedArea")==target.Bounds && target.Bounds!=old;},2000,"Frame did not follow");
                    var moved=target.Bounds;
                    timer.Stop();
                    var focused=GetForegroundWindow();
                    int mid=moved.Right-192;
                    motion.Place(mid,moved.Bottom+78,box,size);
                    pet.UpdateSprite();
                    var hair=new Point(mid,moved.Bottom-36);
                    var body=new Point(mid,moved.Bottom+32);
                    var overlay=pet.Overlap;
                    Check(overlay!=null && overlay.Visible && overlay.Bounds==pet.Bounds,"Missing overlap layer");
                    PumpUntil(delegate {return HairVisible(pet,target,hair);},1600,"Head cut off at lower edge");
                    Check(WindowFromPoint(body)==pet.Handle,"Outside portion cannot be dragged");
                    // Simulate bringing the pinned editor to the front again.
                    SetWindowPos(target.Handle,new IntPtr(-1),0,0,0,0,19);
                    DwmFlush();
                    pet.UpdateSprite();
                    DwmFlush();
                    PumpUntil(delegate {return HairVisible(pet,target,hair);},1600,"Editor obscured pet after reactivation");
                    Check(focused==GetForegroundWindow(),"Overlap stole focus");
                    motion.Place(life.Seat.X,life.Seat.Y,box,size);
                    pet.UpdateSprite();
                    Check(!overlay.Visible && pet.Region==null,"Overlap left a stale frame");
                    Console.WriteLine("PASS lower-edge hair pixel visible / click through / body draggable / app re-raised / no ghost");
                    // Exercise the real hit-test region while the character
                    // crosses a point in the middle of the editor.
                    motion.Place(moved.Left+82,moved.Top+160,box,size);
                    pet.UpdateSprite();
                    Check(pet.Bounds.Contains(moved.Left+82,moved.Top+91),"Overlap fixture");
                    TypeInEditor(target,app,token,5);
                    timer.Start();
                    ShowWindowAsync(target.Handle,6);
                    PumpUntil(delegate {return !desk.MonitorVisible && !desk.TowerVisible;},2200,"Still visible when minimized");
                    Check(!overlay.Visible,"Overlap left behind on minimize");
                    Check(life.Away && motion.State!=Activity.Game,"Still holding controller");
                    for(int i=0;i<2000 && motion.State!=Activity.Phone;i++) life.Advance(40,180,size,box);
                    Check(motion.State==Activity.Phone,"No phone when minimized");
                    ShowWindowAsync(target.Handle,9);
                    PumpUntil(delegate {return desk.MonitorVisible && desk.TowerVisible;},2400,"No restore");
                    Check(target.Pinned && life.AtDesk && motion.State!=Activity.Phone,"Still on phone after restore");
                    for(int i=0;i<2000 && motion.State!=Activity.Game;i++) life.Advance(40,180,size,box);
                    Check(motion.State==Activity.Game,"No controller after restore");
                    menu.Items["Automatic"].PerformClick();
                    Check(!target.Pinned && !life.Companion && !desk.MonitorVisible && target.Exists && moved==target.Bounds,"Exit changed target");
                    SetWindowPos(target.Handle,new IntPtr(-1),0,0,0,0,19);
                    pet.StartCompanion(target,false);
                    menu.Items["Automatic"].PerformClick();
                    Check(target.Pinned,"Removed original pin");
                    SetWindowPos(target.Handle,new IntPtr(-2),0,0,0,0,19);
                    pet.StartCompanion(target,false);
                    ChangeVisibility(target,pet,true);
                    menu.Items["Automatic"].PerformClick();
                    Check(!target.Pinned && target.Minimized,"Left minimized app pinned or restored it");
                    ShowWindowAsync(target.Handle,9);
                    PumpUntil(delegate {return !target.Minimized && target.Bounds==moved;},2400,"Failed restore after detach");
                    Console.WriteLine("PASS retain original pin / detach while minimized");
                    pet.StartCompanion(target,false);
                    menu.Items["CompanionSpace"].PerformClick();
                    PumpUntil(delegate {return target.Bounds!=moved;},1800,"No window layout");
                    menu.Items["Automatic"].PerformClick();
                    PumpUntil(delegate {return target.Bounds==moved;},1800,"Layout not restored");
                    ShowWindowAsync(target.Handle,3);
                    PumpUntil(delegate {return IsZoomed(target.Handle);},1800,"No maximize");
                    pet.StartCompanion(target,true);
                    PumpUntil(delegate {return !IsZoomed(target.Handle) && desk.TowerVisible;},2400,"No space after maximize");
                    menu.Items["Automatic"].PerformClick();
                    PumpUntil(delegate {return IsZoomed(target.Handle);},1800,"Lost maximize");
                    ShowWindowAsync(target.Handle,9);
                    PumpUntil(delegate {return !IsZoomed(target.Handle);},1800,"No restore after maximize");
                    SetWindowPos(target.Handle,IntPtr.Zero,370,140,800,535,20);
                    pet.StartCompanion(target,true);
                    SetWindowPos(target.Handle,IntPtr.Zero,400,160,680,480,20);
                    var userChange=target.Bounds;
                    menu.Items["Automatic"].PerformClick();
                    Check(userChange==target.Bounds,"Lost player resize");
                    Console.WriteLine("PASS maximized restore / preserve player resize");
                    Check(stock.LastPosition()==new Point(480,380),"Temporary seat persisted");
                    pet.StartCompanion(target,false);
                    timer.Stop();
                    menu.Items["Exit"].PerformClick();
                    var scene=Member<ExitScene>(pet,"protest");
                    Check(scene!=null && desk.MonitorVisible && target.Pinned,"Lost companion on ordinary exit");
                    pet.AdvanceProtest(scene.ReturnAt-700);
                    TypeInEditor(target,app,token,6);
                    pet.AdvanceProtest(scene.AtBowl+2000);
                    Check(life.AtDesk && desk.TowerVisible && !pet.IsDisposed,"No companion after protest");
                    for(int i=0;i<2000 && motion.State!=Activity.Game;i++) life.Advance(40,180,size,box);
                    Check(motion.State==Activity.Game,"Did not return to controller");
                    pet.UpdateSprite();
                    timer.Start();
                    Console.WriteLine("PASS companion keeps desk and input during exit scene / return to controller");
                    var panels=Display.Connected();
                    if (panels.Length>1)
                    {
                        var other=panels[1].Area;
                        SetWindowPos(target.Handle,IntPtr.Zero,other.Left+60,other.Top+60,600,440,20);
                        PumpUntil(delegate {return Member<Relocation>(pet,"trip")!=null;},3000,"No move with app");
                        Check(desk.MonitorVisible && desk.TowerVisible,"Lost hardware during move");
                        AdvanceTrip(pet,Crossing.Done);
                        Check(other.Contains(pet.Bounds) && !target.Bounds.IntersectsWith(pet.Bounds) &&
                              motion.State==Activity.Game,"No seat after app move");
                        Console.WriteLine("PASS live companion transfer and bowl delivery");
                    }
                    app.CloseMainWindow();
                    PumpUntil(delegate {return !life.Companion && !desk.MonitorVisible;},2600,"Stale companion after window close");
                    timer.Stop();
                    foreach (ToolStripItem option in Member<ToolStripMenuItem>(pet,"sizeMenu").DropDownItems)
                        if (option.Text=="270 px") option.PerformClick();
                    Check(Member<int>(pet,"height")==270,"Failed resize to 270");
                    pet.Switch(Activity.Game);
                    var home=Member<Rectangle>(pet,"desktop");
                    foreach (int x in new[]{home.Left,home.Right})
                    {
                        motion.Place(x,home.Bottom,home,clip.TravelSize);
                        pet.UpdateSprite();
                        var tv=desk.MonitorBounds;
                        Check(desk.MonitorVisible && desk.TowerVisible && home.Contains(tv) && home.Contains(desk.TowerBounds),"Free desk outside display");
                        Check(desk.TowerBounds.Right<tv.Left && tv.Right<motion.X && desk.TowerBounds.Bottom==tv.Bottom &&
                            Math.Abs(tv.Bottom+15-motion.Floor)<=1,"Wrong free layout at 270 px");
                    }
                    Console.WriteLine("PASS real 270px desk at both display edges");
                    pet.Close();
                    Console.WriteLine("PASS resize / minimize / restore / opt-in room / detach / window close");
                }
            }
            finally { if (!app.HasExited) app.CloseMainWindow(); }
        }
    }
}
