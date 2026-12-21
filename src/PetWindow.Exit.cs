using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed partial class PetWindow
    {
        ExitScene protest;
        Decoration actor;
        Bitmap actorFrame;
        Rectangle actorPart;
        bool pendingProtest;
        bool Protesting { get { return protest!=null; } }

        // Only the ordinary menu command requests a performance. Native
        // close, Windows shutdown and the tray shortcut always remain usable.
        void ExitActions()
        {
            var leave=menu.Items.Add("退出糯糯",null,delegate { RequestExit(); });
            leave.Name="Exit";
            var direct=menu.Items.Add("直接退出（跳过演出）",null,delegate { Close(); });
            direct.Name="ExitNow";
            menu.Opening+=delegate { direct.Visible=menu.SourceControl!=this; };
            refreshMenu+=delegate {
                leave.Text=pendingProtest ? "等糯糯忙完…" : "退出糯糯";
                leave.Enabled=(!Protesting && !pendingProtest) || EnoughFood || CanSneakOut;
            };
        }

        bool EnoughFood { get { return stock!=null && stock.Count>=ExitScene.Required; } }
        bool CanSneakOut
        {
            get { return foodUnavailable || dining==null || motion.State==Activity.Sleep || dining.Collapsed; }
        }

        void RequestExit()
        {
            if (!CanSneakOut && stock!=null) WithFood(delegate { stock.Refresh(); });
            if (CanSneakOut || EnoughFood) { Close(); return; }
            if (Protesting || pendingProtest) return;
            pendingProtest=true;
            BeginProtestWhenReady();
        }

        void BeginProtestWhenReady()
        {
            if (!pendingProtest) return;
            if (CanSneakOut || EnoughFood) { pendingProtest=false; return; }
            if (HandsBusy) return;
            pendingProtest=false;
            var feet=new Point((int)Math.Round(motion.X),motion.Floor);
            protest=new ExitScene(desktop,feet,height,dining.Width,dining.Bowl);
            actor=new Decoration();
            actorPart=Rectangle.Empty;
            clock.Restart();
            UpdateSprite();
        }

        void DrawProtest()
        {
            if (partner==null && desk!=null) desk.Hide();
            HideOverlap();
            if (shown!=transparent)
            {
                KeepClear(Rectangle.Empty);
                PaintFrame(transparent,desktop.Location);
                shown=transparent;
            }
            if (bowl!=null && !foodUnavailable)
                bowl.Display(dining,stock.Count>0,Rectangle.Empty,null,partner,protectedArea);
            timer.Interval=16;
            Point position;
            Bitmap frame=protest.Frame(clip,out position);
            var visible=Rectangle.Intersect(new Rectangle(position,frame.Size),desktop);
            if (visible.Width<=0 || visible.Height<=0) { actor.Hide(); return; }
            visible.Offset(-position.X,-position.Y);
            if (actorPart!=visible)
            {
                actorPart=visible;
                actor.Region=visible.Size==frame.Size ? null : new Region(visible);
            }
            actor.Present(actorFrame==frame ? null : frame,position);
            actorFrame=frame;
            if (partner!=null && !protectedArea.IsEmpty) partner.KeepInFront(actor.Handle);
        }

        internal void AdvanceProtest(double ms)
        {
            refreshElapsed+=ms;
            if (refreshElapsed>=600)
            {
                refreshElapsed=0;
                WithFood(delegate { stock.Refresh(); });
            }
            protest.Advance(ms,dining.Bowl);
            if (protest.Done || foodUnavailable)
            {
                Point feet=protest.Feet;
                EndProtest();
                motion.Place(feet.X,feet.Y,desktop,clip.TravelSize);
                routine.Resume(false);
            }
            UpdateSprite();
        }

        void EndProtest()
        {
            if (!Protesting) return;
            actor.Dispose();
            actor=null;
            actorFrame=null;
            protest.Dispose();
            protest=null;
            shown=null;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason==CloseReason.WindowsShutDown) SaveHunger();
            base.OnFormClosing(e);
        }
    }
}
