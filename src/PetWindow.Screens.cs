using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace Nuonuo
{
    sealed partial class PetWindow
    {
        readonly Random placement=new Random();
        readonly Bitmap transparent=new Bitmap(1,1,PixelFormat.Format32bppPArgb);
        readonly Func<Display[]> listScreens;
        Display[] screens;
        Display home,previous;
        Relocation trip;
        Point lastPointer;
        double missingFor,screenElapsed;
        bool missing;
        bool InTransit { get { return missing || trip!=null; } }

        void LoadHome()
        {
            screens=listScreens();
            previous=Display.Previous(prefs.Root);
            var current=screens.Length==0 ? null : previous==null ? screens[0] : Display.Find(screens,previous.Id);
            missing=current==null;
            home=current ?? previous;
            if (home==null)
            {
                // Only used for the hidden windows until Windows reports a monitor.
                var bounds=new Rectangle(0,0,800,600);
                home=new Display("",bounds,bounds);
            }
            desktop=home.Area;
        }

        void StartAtHome()
        {
            if (previous==null) { BringHome(); return; }
            var feet=home.Spawn(clip.TravelSize,placement);
            motion.Place(feet.X,feet.Y,desktop,clip.TravelSize);
            UpdateSprite();
        }

        void RememberHome()
        {
            if (missing || stock==null) return;
            try { home.Remember(prefs.Root); return; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            tray.ShowBalloonTip(3000,"糯糯","暂时无法记住定居屏幕，请检查数据目录权限。",ToolTipIcon.Warning);
        }

        void BeginMove(Display target)
        {
            if (target==home || InTransit) return;
            if (foodUnavailable || dining==null)
            {
                Settle(target,new Point((int)Math.Round(motion.X),motion.Floor),Point.Empty);
                return;
            }
            // Fit the smaller work area for the trip. The preferred size on
            // disk stays unchanged, even on a temporary low-resolution screen.
            ApplyHeight(Math.Min(height,clip.Fit(target.Area.Size)));
            var feet=new Point((int)Math.Round(motion.X),motion.Floor);
            trip=new Relocation(screens,home,target,feet,dining.Bowl,clip.TravelSize,dining.Width);
        }

        void Settle(Display target,Point feet,Point dish)
        {
            trip=null;
            home=target;
            desktop=target.Area;
            ApplyHeight(Math.Min(clip.Fit(desktop.Size),prefs.Read()));
            motion.Place(feet.X,feet.Y,desktop,clip.TravelSize);
            if (dining!=null)
                WithFood(delegate { dining.SetHome(desktop,clip.TravelSize,height,dish); });
            RetargetWalk();
            RememberHome();
            shown=null;
        }

        internal void AdvanceMove(double ms,double actual)
        {
            if (missing)
            {
                missingFor+=actual;
                if (missingFor<5000 || screens.Length==0) return;
                missing=false;
                var available=screens[placement.Next(screens.Length)];
                ApplyHeight(Math.Min(clip.Fit(available.Area.Size),prefs.Read()));
                var landing=available.Spawn(clip.TravelSize,placement);
                landing.Y=available.Area.Bottom;
                trip=new Relocation(screens,null,available,landing,Point.Empty,clip.TravelSize,
                    Dining.DishWidth(available.Area,height));
            }
            else
            {
                trip.Advance(ms);
                if (trip.State==Crossing.Done) Settle(trip.Target,trip.Feet,trip.Bowl);
            }
            UpdateSprite();
        }

        void CheckScreens(double actual)
        {
            screenElapsed+=actual;
            if (screenElapsed<1000 || foodBusy) return;
            screenElapsed=0;
            var connected=listScreens();
            if (screens.Length==connected.Length)
            {
                bool same=true;
                for (int i=0;i<screens.Length;i++)
                    if (screens[i].Id!=connected[i].Id || screens[i].Bounds!=connected[i].Bounds ||
                        screens[i].Area!=connected[i].Area) { same=false; break; }
                if (same) return;
            }
            ApplyScreens(connected);
        }

        internal void ApplyScreens(Display[] connected)
        {
            EndProtest();
            screens=connected;
            if (dragging) { dragging=false; Capture=false; }
            if (bowl!=null && bowl.Holding) bowl.Capture=false;
            var target=Display.Find(screens,(trip==null ? home : trip.Target).Id);
            var remaining=target==null && trip!=null ? trip.RemainingSource(screens) : null;
            if (remaining!=null)
            {
                missing=false;
                ApplyHeight(Math.Min(height,clip.Fit(remaining.Area.Size)));
                trip.ReturnToSource(screens,remaining,clip.TravelSize,remaining.Spawn(clip.TravelSize,placement));
            }
            else if (target==null)
            {
                if (!missing) missingFor=0;
                missing=true;
            }
            else
            {
                missing=false;
                if (trip!=null)
                {
                    ApplyHeight(Math.Min(height,clip.Fit(target.Area.Size)));
                    trip.Reflow(screens,target,clip.TravelSize);
                }
                else
                {
                    var feet=home.Map(new Point((int)Math.Round(motion.X),motion.Floor),target);
                    var dish=dining==null ? Point.Empty : home.Map(dining.Anchor,target);
                    if (target.Area!=home.Area) Settle(target,feet,dish);
                    else
                    {
                        home=target;
                        Clamp();
                        ResyncBowl();
                    }
                }
            }
            shown=null;
            UpdateSprite();
        }

        void ResyncBowl()
        {
            if (dining!=null && dining.ReturningToFood) dining.ResumeMeal();
        }
    }
}
