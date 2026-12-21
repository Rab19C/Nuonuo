using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed partial class PetWindow
    {
        WindowTarget partner;
        GameDesk desk;
        bool selecting, resetLayout, align, warned, arrangeWhenVisible, waitForWake;
        int preferred;
        Rectangle protectedArea;
        string pendingScreen;
        readonly System.Diagnostics.Stopwatch crossingDelay=new System.Diagnostics.Stopwatch();
        readonly System.Diagnostics.Stopwatch lightClock=System.Diagnostics.Stopwatch.StartNew();

        bool AtMeal { get { return !foodUnavailable && dining!=null && dining.Active; } }
        bool HandsBusy { get { return Protesting || dragging || InTransit || AtMeal || foodBusy || (bowl!=null && bowl.Holding); } }

        void CompanionActions()
        {
            var choose=new ToolStripMenuItem("陪伴模式…",null,delegate { PickWindow(); }) { Name="Companion" };
            var space=new ToolStripMenuItem("调整窗口，给糯糯留边",null,delegate {
                if (partner!=null) StartCompanion(partner,true);
            }) { Name="CompanionSpace" };
            var leave=new ToolStripMenuItem("结束陪伴",null,delegate { StopCompanion(); UpdateSprite(); }) { Name="EndCompanion" };
            menu.Items.Add(choose);
            menu.Items.Add(space);
            menu.Items.Add(leave);
            refreshMenu+=delegate {
                choose.Text=partner==null ? "陪伴模式…" : "陪伴模式  ·  换个窗口…";
                choose.Checked=partner!=null;
                choose.Enabled=!selecting && !InTransit && !Protesting;
                leave.Visible=space.Visible=partner!=null;
                space.Enabled=!InTransit && !Protesting;
            };
        }

        void PickWindow()
        {
            if (selecting || InTransit) return;
            selecting=true;
            try
            {
                using (var picker=new CompanionPicker())
                {
                    if (picker.ShowDialog()==DialogResult.OK)
                        StartCompanion(picker.Choice,picker.Arrange);
                }
            }
            finally { selecting=false; clock.Restart(); }
        }

        internal void StartCompanion(WindowTarget selected,bool arrange)
        {
            if (selected==null || !selected.Exists || InTransit) return;
            if (partner!=null && partner.Handle!=selected.Handle) StopCompanion();
            bool same=partner!=null;
            if (!same) partner=selected;
            preferred=prefs.Read();
            arrangeWhenVisible=arrange;
            partner.Select();
            if (!partner.Pinned)
                tray.ShowBalloonTip(3000,"糯糯","这个窗口暂时无法置顶，可以继续陪伴。",ToolTipIcon.Info);
            routine.Seat=home.Clamp(new Point((int)Math.Round(motion.X),motion.Floor),clip.TravelSize);
            if (!same) routine.Accompany(true,AtMeal);
            warned=false;
            align=true;
            UpdateSprite();
        }

        void StopCompanion()
        {
            if (partner==null) return;
            var previousTarget=partner;
            partner=null;
            waitForWake=false;
            arrangeWhenVisible=false;
            previousTarget.Restore();
            if (desk!=null) desk.Hide();
            protectedArea=Rectangle.Empty;
            pendingScreen=null;
            routine.Accompany(false,AtMeal || InTransit);
            resetLayout=true;
            RestoreLayout();
        }

        // A temporary seat or a smaller body must not overwrite saved sizes
        // or the bowl's home position. Never cancel a meal to restore them.
        void RestoreLayout()
        {
            if (!resetLayout || HandsBusy) return;
            resetLayout=false;
            ApplyHeight(Math.Min(prefs.Read(),clip.Fit(desktop.Size)));
            motion.Place(motion.X,motion.Floor,desktop,clip.TravelSize);
            if (dining!=null) WithFood(delegate {
                dining.Arrange(desktop,clip.TravelSize,height);
                Point? saved=stock.LastPosition();
                if (saved.HasValue) dining.Drag(saved.Value,false);
            });
        }

        Display MainPanel(Rectangle app)
        {
            Display best=null;
            long largest=0;
            foreach(var panel in screens)
            {
                Rectangle overlap=Rectangle.Intersect(app,panel.Area);
                long pixels=(long)overlap.Width*overlap.Height;
                if (pixels>largest) { largest=pixels; best=panel; }
            }
            return best;
        }

        void FollowWindow()
        {
            RestoreLayout();
            if (partner==null) return;
            if (!partner.Exists) { StopCompanion(); return; }
            if (desk==null) desk=new GameDesk(prefs.Root);
            if (arrangeWhenVisible && !partner.Minimized)
            {
                arrangeWhenVisible=false;
                if (!partner.LeaveRoom(Screen.FromHandle(partner.Handle).WorkingArea,preferred))
                    tray.ShowBalloonTip(3000,"糯糯","这个窗口暂时不能自动调整，请还原窗口或手动留一点空位。",ToolTipIcon.Info);
            }
            var app=partner.Bounds;
            var panel=MainPanel(app);
            if (panel==null)
            {
                desk.Hide();
                protectedArea=Rectangle.Empty;
                pendingScreen=null;
                if (!routine.Away)
                {
                    routine.SetAway(true,AtMeal);
                    resetLayout=true;
                    RestoreLayout();
                }
                align=true;
                return;
            }

            partner.MaintainPin(Handle);
            if (routine.Away)
            {
                waitForWake=motion.State==Activity.Sleep;
                routine.SetAway(false,AtMeal);
            }
            if (protectedArea!=app) align=true;
            protectedArea=app;
            var layout=DeskLayout.ForWindow(app,panel.Area,preferred);
            desk.Border(Handle,app,layout);
            if (!layout.Fits)
            {
                if (!warned)
                {
                    warned=true;
                    tray.ShowBalloonTip(3500,"糯糯","窗口周围放不下糯糯。请缩小窗口，或右键托盘选择「调整窗口，给糯糯留边」。",ToolTipIcon.Info);
                }
                return;
            }
            warned=false;
            if (waitForWake && motion.State==Activity.Sleep) return;
            waitForWake=false;
            // A collapsed pet cannot be dragged out from under a newly
            // selected window. Move her resting spot without resetting hunger.
            bool resting=AtMeal && dining.State==Visit.Collapsed && panel.Id==home.Id &&
                !dragging && !InTransit && !foodBusy && (bowl==null || !bowl.Holding);
            if (HandsBusy && !resting) { align=true; return; }
            if (panel.Id!=home.Id)
            {
                // Crossing a seam briefly while resizing should not start a move.
                if (pendingScreen!=panel.Id) { pendingScreen=panel.Id; crossingDelay.Restart(); }
                if (crossingDelay.ElapsedMilliseconds<350) return;
                motion.Place(layout.Seat.X,layout.Seat.Y,panel.Area,clip.TravelSize);
                BeginMove(panel);
                align=true;
                return;
            }
            pendingScreen=null;
            if (!align && height==layout.Height && routine.Seat==layout.Seat) return;
            align=false;
            if (height!=layout.Height)
            {
                ApplyHeight(layout.Height);
                ArrangeBowl();
            }
            routine.Seat=layout.Seat;
            if (motion.State==Activity.Walk) motion.WalkTo(layout.Seat);
            else motion.Place(layout.Seat.X,layout.Seat.Y,desktop,clip.TravelSize);
            if (dining!=null && !foodUnavailable)
            {
                var anchor=dining.Anchor;
                var dish=new Rectangle(anchor.X-dining.Width/2,anchor.Y-dining.Width,dining.Width,dining.Width);
                var seat=new Rectangle(layout.Seat.X-height/2,layout.Seat.Y-height,height,height);
                var clear=Rectangle.Inflate(app,layout.Edge+6,layout.Edge*4);
                if (dish.IntersectsWith(clear) || dish.IntersectsWith(seat) || dish.IntersectsWith(desk.TowerBounds))
                    dining.Drag(layout.Dish,false);
            }
        }

        void DrawDesk()
        {
            if (partner!=null) return;
            if (motion.State!=Activity.Game || InTransit || routine.Settling || AtMeal)
            {
                if (desk!=null) desk.Hide();
                return;
            }
            if (desk==null) desk=new GameDesk(prefs.Root);
            var feet=new Point((int)Math.Round(motion.X),motion.Floor);
            var area=dragging ? Display.At(screens,lastPointer).Area : desktop;
            var layout=DeskLayout.ForPlay(feet,height,area);
            if (feet!=layout.Seat)
                motion.Place(layout.Seat.X,layout.Seat.Y,area,clip.TravelSize);
            desk.Mini(layout,Handle,lightClock.Elapsed.TotalMilliseconds);
            lightClock.Restart();
        }
    }
}
