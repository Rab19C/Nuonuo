using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Nuonuo
{
    sealed partial class PetWindow : LayeredWindow
    {
        readonly Motion motion = new Motion();
        readonly Routine routine;
        readonly Stopwatch clock = new Stopwatch();
        readonly Timer timer = new Timer();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        event Action refreshMenu;
        readonly Stopwatch interactionClock=Stopwatch.StartNew();
        Point press;
        double pressedAt;
        readonly ToolStripMenuItem sizeMenu = new ToolStripMenuItem();
        readonly Preferences prefs;
        readonly Clip clip = new Clip();
        Rectangle desktop;
        Point grab;
        bool dragging, moved, initialized;
        int height, wheel;
        Bitmap shown;
        bool DragLocked { get { return Protesting || InTransit || (!foodUnavailable && dining!=null && dining.DragLocked); } }

        readonly Func<string,string,bool> recycle;

        internal PetWindow(Preferences settings,Func<string,string,bool> recycle=null,Func<Display[]> displays=null)
        {
            this.recycle = recycle ?? ShellTransfer.Recycle;
            prefs = settings;
            routine = new Routine(motion,new Random());
            Text = "糯糯";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Cursor = Cursors.Hand;
            listScreens=displays ?? Display.Connected;
            LoadHome();
            ConfigureMenu();
            timer.Tick += Tick;
            tray.Text = "糯糯 · 玩耍时单击逗她，右键打开菜单";
            tray.Icon = Icon;
            tray.ContextMenuStrip = menu;
            tray.MouseDoubleClick += delegate(object sender, MouseEventArgs e) {
                if (e.Button == MouseButtons.Left) BringHome();
            };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ResizePet(prefs.Read(), false);
            StartAtHome();
            tray.Visible = true;
            OpenBowl();
            SystemEvents.DisplaySettingsChanged += OnScreensChanged;
            SystemEvents.UserPreferenceChanged += OnPreferencesChanged;
            initialized = true;
            clock.Start();
            timer.Start();
        }

        void ConfigureMenu()
        {
            menu.ShowCheckMargin = true;
            menu.ShowImageMargin = false;
            var automatic = new ToolStripMenuItem("自由活动模式", null, delegate { Resume(false); });
            automatic.Name="Automatic";
            menu.Items.Add(automatic);
            CompanionActions();
            menu.Items.Add(new ToolStripSeparator());
            FoodActions();
            foreach (int n in new int[] { 90, 135, 180, 270, 360, 540, 720 })
            {
                int value = n;
                sizeMenu.DropDownItems.Add(n + " px" + (n == Preferences.DefaultHeight ? "  ·  默认" : ""),
                    null, delegate { ResizePet(value, true); });
            }
            menu.Items.Add(sizeMenu);
            var home=menu.Items.Add("回到右下角", null, delegate { BringHome(); });
            menu.Items.Add(new ToolStripSeparator());
            TestActions();
            ExitActions();
            refreshMenu += delegate {
                automatic.Enabled=partner!=null || !DragLocked;
                home.Enabled=!DragLocked && partner==null;
                automatic.Checked = partner==null && routine.Automatic && !routine.Fast;
                sizeMenu.Enabled=!InTransit && !Protesting;
                sizeMenu.Text = "站立高度  ·  " + height + " px";
            };
            menu.Opening+=delegate { RefreshMenus(); };
            foodMenu.Opening+=delegate { RefreshMenus(); };
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);

        void RefreshMenus()
        {
            // The layered windows normally never activate. Give the menu a
            // foreground owner so AutoClose sees clicks in other applications.
            SetForegroundWindow(Handle);
            if (stock!=null) WithFood(delegate { stock.Refresh(); });
            refreshMenu();
        }

        void BringHome()
        {
            if (DragLocked || partner!=null) return;
            StopMeal();
            if (routine.Automatic) routine.Resume(routine.Fast);
            else routine.Manual(Activity.Idle);
            Size size = BoundsForAction;
            motion.Place(desktop.Right - size.Width / 2 - 48, desktop.Bottom - 28, desktop, size);
            UpdateSprite();
        }

        internal void Switch(Activity state)
        {
            if (DragLocked || partner!=null) return;
            StopMeal();
            routine.Manual(state);
            Clamp();
            UpdateSprite();
        }

        void Resume(bool quick)
        {
            if (partner!=null) { StopCompanion(); UpdateSprite(); return; }
            if (DragLocked) return;
            StopMeal();
            routine.Resume(quick, quick);
            Clamp();
            UpdateSprite();
        }

        Size BoundsForAction { get { return routine.Automatic ? clip.TravelSize : clip.Envelope(motion.State); } }

        void RetargetWalk()
        {
            if (routine.Automatic && motion.State == Activity.Walk && (dining==null || !dining.Active))
            {
                if (routine.AtDesk) motion.WalkTo(routine.Seat);
                else routine.ChooseTarget(height,clip.TravelSize,desktop);
            }
        }

        void Clamp()
        {
            motion.Place(motion.X, motion.Floor, desktop, BoundsForAction);
            RetargetWalk();
        }

        void ApplyHeight(int next)
        {
            if (height==next) return;
            height=next;
            shown=null;
            clip.SetHeight(height);
        }

        void ResizePet(int request, bool save)
        {
            if (initialized && (InTransit || Protesting)) return;
            int limit = clip.Fit(desktop.Size);
            int next = Math.Min(limit, Math.Max(Preferences.Minimum, request));
            if (save && partner!=null) { preferred=next; align=true; }
            if (height == next && !(save && partner!=null)) return;
            ApplyHeight(next);
            if (initialized)
            {
                ArrangeBowl();
                Clamp();
                UpdateSprite();
            }
            if (save && !prefs.Save(next))
                tray.ShowBalloonTip(3500, "糯糯", "这次调整已生效，但无法保存到下次启动。", ToolTipIcon.Warning);
        }

        internal void UpdateSprite()
        {
            FollowWindow();
            Cursor=DragLocked ? Cursors.Default : Cursors.Hand;
            Bitmap frame;
            Point point;
            if (missing)
            {
                if (desk!=null && partner==null) desk.Hide();
                HideOverlap();
                if (bowl!=null && bowl.Visible) bowl.Hide();
                if (shown!=transparent) PaintFrame(transparent,screens.Length==0 ? Point.Empty : screens[0].Area.Location);
                shown=transparent;
                timer.Interval=40;
                return;
            }
            if (Protesting) { DrawProtest(); return; }
            DrawDesk();
            if (trip!=null) frame=trip.Frame(clip,out point);
            else if (routine.Playing && routine.Interaction.Active)
            {
                var feet=new Point((int)Math.Round(motion.X),motion.Floor);
                frame=clip.Act(routine.Interaction,motion.State==Activity.Game,feet,dragging ? Display.Union(screens) : desktop,out point);
            }
            else
            {
                frame=dining!=null && dining.Pose!=null
                    ? clip.Meal(dining.Pose,dining.Right)
                    : clip.Get(routine.Waking || routine.Settling ? Activity.Phone : motion.State,
                        motion.AnimationTime,motion.State==Activity.Game || motion.FacesLeft,routine.Pose);
                point=motion.TopLeft(frame.Size);
            }
            bool repaint=shown!=frame || clip.IsStage(frame);
            if (repaint)
            {
                PaintFrame(frame, point);
                shown = frame;
            }
            else if (Location != point) Location = point;
            DrawOverlap(partner,protectedArea,frame,repaint);
            if (bowl!=null && !foodUnavailable)
            {
                if (trip!=null && !trip.BowlVisible) bowl.Hide();
                else
                {
                    bowl.Display(dining,stock.Count>0,new Rectangle(point,frame.Size),trip,partner,protectedArea);
                    if (!bowl.Visible) bowl.Show(this);
                    // The rim covers the rear paw. The near paw shows through BowlGrip.
                    if (Overlap!=null && Overlap.Visible && bowl.Overlap!=null && bowl.Overlap.Visible)
                        Nuonuo.WindowTarget.EnsureAbove(bowl.Overlap.Handle,Overlap.Handle);
                }
            }
            timer.Interval = trip!=null || motion.State==Activity.Walk || clip.IsStage(frame) ? 16 : 40;
        }

        void Tick(object sender, EventArgs e)
        {
            AdvanceClock();
            if (!IsDisposed && (menu.Visible || foodMenu.Visible)) refreshMenu();
        }

        void AdvanceClock()
        {
            double actual = clock.Elapsed.TotalMilliseconds;
            double ms = Math.Min(100, actual);
            clock.Restart();
            bool wasMissing=missing;
            CheckScreens(actual);
            if (missing && !wasMissing) return;
            if (selecting || foodBusy) return;
            if (dragging || (bowl!=null && bowl.Holding))
            {
                if (AtMeal) dining.AnimateHeld(ms);
                else routine.AnimateHeld(ms);
                UpdateSprite();
                return;
            }
            if (InTransit) { AdvanceMove(ms,actual); return; }
            if (Protesting) { AdvanceProtest(ms); return; }
            if (pendingProtest)
            {
                BeginProtestWhenReady();
                if (Protesting) return;
            }
            if (!AtTable(ms,actual)) routine.Advance(ms, height, BoundsForAction, desktop,actual);
            UpdateSprite();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            // WinForms captures on button-down before dispatching this event.
            // A locked recovery meal must keep progressing even with the button down.
            if (DragLocked) { Capture=false; return; }
            if (testing && e.Clicks == 2 && !routine.Playing)
            {
                Switch((Activity)(((int)motion.State + 1) % ActionLabels.Length));
                return;
            }
            Point p = PointToScreen(e.Location);
            press=lastPointer=p;
            pressedAt=interactionClock.Elapsed.TotalMilliseconds;
            grab = new Point(p.X - (int)Math.Round(motion.X), p.Y - motion.Floor);
            Capture = true;
            moved = false;
            dragging = true;
        }

        bool WithinTap(Point p)
        {
            var threshold=SystemInformation.DragSize;
            return Math.Abs(p.X-press.X)<threshold.Width && Math.Abs(p.Y-press.Y)<threshold.Height;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging || DragLocked) return;
            Point p = PointToScreen(e.Location);
            if (!moved && WithinTap(p)) return;
            if (!moved && (dining==null || !dining.ReturningToFood)) StopMeal();
            moved = true;
            lastPointer=p;
            motion.Place(p.X - grab.X, p.Y - grab.Y, Display.Union(screens), BoundsForAction);
            UpdateSprite();
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture && dragging) EndDrag();
        }

        void EndDrag()
        {
            dragging = false;
            if (moved)
            {
                var target=Display.At(screens,lastPointer);
                if (target!=home) BeginMove(target);
                else
                {
                    Clamp();
                    ResyncBowl();
                    if (routine.AtDesk && !AtMeal && motion.State!=Activity.Sleep) routine.ReturnToSeat();
                }
                UpdateSprite();
            }
            clock.Restart();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                double now=interactionClock.Elapsed.TotalMilliseconds;
                bool tap=dragging && !moved && !DragLocked && routine.Playing &&
                    WithinTap(PointToScreen(e.Location)) && now-pressedAt<=SystemInformation.DoubleClickTime;
                if (dragging) EndDrag();
                Capture=false;
                if (tap) { routine.Tap(now); UpdateSprite(); }
            }
            if (e.Button == MouseButtons.Right) menu.Show(this,e.Location);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (dragging || InTransit) return;
            wheel += e.Delta;
            int clicks = wheel / SystemInformation.MouseWheelScrollDelta;
            wheel %= SystemInformation.MouseWheelScrollDelta;
            if (clicks != 0) ResizePet(height + clicks * 6, true);
        }

        void OnScreensChanged(object sender, EventArgs e)
        {
            if (!IsHandleCreated || IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<object,EventArgs>(OnScreensChanged), sender, e); return; }
            // Wait until WinForms has invalidated its cached screen list.
            screenElapsed=1000;
        }

        void OnPreferencesChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.Desktop) OnScreensChanged(sender,e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                SystemEvents.DisplaySettingsChanged -= OnScreensChanged;
                SystemEvents.UserPreferenceChanged -= OnPreferencesChanged;
                timer.Dispose();
                EndProtest();
                if (partner!=null) partner.Restore();
                if (desk!=null) desk.Dispose();
                SaveHunger();
                tray.Visible = false;
                tray.Dispose();
                if (bowl!=null) bowl.Dispose();
                foodMenu.Dispose();
                menu.Dispose();
                clip.Dispose();
                transparent.Dispose();
                if (Icon != null) Icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
