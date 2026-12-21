using System;
using System.Drawing;

namespace Nuonuo
{
    enum Visit { None, SetDown, Approach, Inspect, Empty, Eating, Full, Leave, Fetch, Lift, Carry, Collapsed, Rise, Waiting, Preview }

    // Bowl position is its bottom centre. It stays stable when the bowl fills
    // and the file icons protrude above the rim.
    sealed class Dining
    {
        internal const int MealSize = 10;
        internal const int BiteTime = 1550;
        readonly Motion motion;
        readonly Routine routine;
        readonly FoodBowl food;
        readonly Hunger hunger;
        readonly Random random;
        Rectangle screen;
        Size envelope;
        int height, left, right, remaining;
        double elapsed;
        bool created, recovering;
        double saveElapsed;
        Point anchor, from;

        public Visit State { get; private set; }
        public bool Active { get { return State!=Visit.None; } }
        public double Fullness { get { return hunger.Fullness; } }
        public int IntervalMinutes { get { return hunger.IntervalMinutes; } }
        public void SetInterval(int minutes)
        {
            Save();
            hunger.SetInterval(minutes);
        }
        public bool Collapsed { get { return hunger.Collapsed; } }
        // Hunger clears on the first bite. The recovery visit lasts through
        // the final chew and walk away, even when the bowl changes position.
        public bool DragLocked { get { return Collapsed || recovering || State==Visit.Preview; } }
        public int RecoveryLeft { get { return recovering ? remaining : 0; } }
        public bool ReturningToFood
        {
            get
            {
                return State==Visit.Approach || State==Visit.Inspect || State==Visit.Waiting ||
                    (State==Visit.Eating && remaining>0) || (HoldingBowl && (recovering || remaining>0));
            }
        }
        public int MinutesEmpty { get { return hunger.MinutesEmpty; } }
        public int Width { get; private set; }
        public Point Bowl { get; private set; }
        public Point Anchor { get { return anchor; } }
        internal static int DishWidth(Rectangle bounds,int height)
        {
            return Math.Min(bounds.Width,Math.Max(82,Math.Min(312,(int)(height*.52))));
        }
        public bool Right { get; private set; }
        public string Pose { get; private set; }
        public bool HoldingBowl { get { return State==Visit.Lift || State==Visit.Carry || State==Visit.SetDown; } }
        bool Ready { get { return food.Available>=(Collapsed?MealSize:1); } }
        public bool NeedsFood { get { return Fullness<=0 && (Ready || (!Collapsed && !hunger.CheckedEmpty && !food.Paused)); } }
        internal static int Spacing(int size, int dish) { return dish/2+(int)(size*.385); }
        int Gap { get { return Spacing(height,Width); } }
        Point Feet { get { return new Point((int)Math.Round(motion.X), motion.Floor); } }

        internal Dining(Motion motion, Routine routine, FoodBowl food, Random random)
        {
            this.motion = motion;
            this.routine = routine;
            this.food = food;
            this.random = random;
            hunger=OfflineMeals.Resume(food,DateTime.UtcNow);
        }

        public void SaveForExit()
        {
            OfflineMeals.Leave(food,hunger,DateTime.UtcNow,ReturningToFood ? remaining : 0);
        }

        public void Save()
        {
            hunger.Save(DateTime.UtcNow);
            saveElapsed=0;
        }

        public void Arrange(Rectangle bounds, Size size, int standing,Point? initial=null)
        {
            if (!DragLocked && !ReturningToFood) Cancel();
            screen=bounds;
            height=standing;
            envelope=size;
            left=bounds.Left+size.Width/2;
            right=bounds.Right-(size.Width+1)/2;
            Width=DishWidth(bounds,height);
            if (created)
            {
                Bowl=anchor=Inside(anchor);
                motion.Place(motion.X,motion.Floor,screen,envelope);
                if (ReturningToFood) Approach(false);
                else if (State==Visit.Leave) Leave();
                return;
            }
            created=true;
            Point? saved = initial ?? food.LastPosition();
            if (saved.HasValue) Bowl=anchor=Inside(saved.Value);
            else
            {
                Right=Feet.X < screen.Left+screen.Width/2;
                Bowl=anchor=BesideFeet();
                food.Remember(anchor);
            }
            if (Collapsed) RestoreCollapse();
            else if (hunger.RecoveryLeft>0)
            {
                recovering=true;
                remaining=hunger.RecoveryLeft;
                Approach(false);
            }
            else if (!saved.HasValue)
            {
                Bowl=Held();
                Begin(Visit.SetDown);
            }
        }

        public void SetHome(Rectangle bounds,Size size,int standing,Point bowl)
        {
            anchor=bowl;
            Arrange(bounds,size,standing);
            food.Remember(anchor);
            if (State==Visit.Collapsed || State==Visit.Rise) Right=anchor.X>Feet.X;
        }

        void RestoreCollapse()
        {
            recovering=false;
            remaining=hunger.RecoveryLeft=0;
            Right=anchor.X>Feet.X;
            Begin(Ready ? Visit.Rise : Visit.Collapsed);
        }

        public void Preview()
        {
            if (Collapsed || Active) return;
            routine.Resume(false);
            motion.Place(motion.X,motion.Floor,screen,envelope);
            Right=anchor.X>Feet.X;
            Begin(Visit.Preview);
        }

        public static string HungryPose(double ms) { return ms%3200<1900 ? "Hungry" : "Drool"; }
        public static string RisePose(double ms) { return ms<400 ? "Notice" : "Rise"; }

        Point Inside(Point p)
        {
            return new Point(Math.Max(screen.Left+Width/2, Math.Min(screen.Right-(Width+1)/2,p.X)),
                Math.Max(screen.Top+(int)Math.Ceiling(Width*.66), Math.Min(screen.Bottom,p.Y)));
        }

        Point BesideFeet()
        {
            return Inside(new Point(Feet.X+(Right?Gap:-Gap),Feet.Y));
        }

        public int DisplayWidth
        {
            get
            {
                if (!HoldingBowl) return Width;
                double lift = State==Visit.Carry ? 1 : State==Visit.Lift ? elapsed/520 : 1-(elapsed-300)/550;
                return Width-(int)(Math.Max(0,Math.Min(1,lift))*(Width-Math.Min(Width,(int)(height*.6))));
            }
        }

        internal static Point CarryOffset(int size,int dish)
        {
            return new Point(dish/2+(int)(size*.22),(int)(size*.49-dish*.53));
        }

        Point Held()
        {
            var offset=CarryOffset(height,Math.Min(Width,(int)(height*.6)));
            return Inside(new Point(Feet.X+(Right?1:-1)*offset.X,Feet.Y-offset.Y));
        }

        static Point Between(Point a,Point b,double f)
        {
            double t = Math.Max(0,Math.Min(1,f));
            t=t*t*(3-2*t);
            return new Point(a.X+(int)Math.Round((b.X-a.X)*t),a.Y+(int)Math.Round((b.Y-a.Y)*t));
        }

        public void Drag(Point p,bool save)
        {
            if (!DragLocked && !ReturningToFood) Cancel();
            Bowl=anchor=Inside(p);
            if (save)
            {
                food.Remember(anchor);
                if (State==Visit.Collapsed || State==Visit.Rise) Right=anchor.X>Feet.X;
                ResumeMeal();
            }
        }

        public void ResumeMeal()
        {
            if (ReturningToFood) Approach(false);
        }

        public void Cancel()
        {
            if (!Active) return;
            Bowl=anchor;
            State=Visit.None;
            Pose=null;
            recovering=false;
            remaining=0;
            routine.Resume(false);
        }

        void Begin(Visit phase)
        {
            State=phase;
            from=Bowl;
            elapsed=0;
            motion.Change(Activity.Idle);
            switch(phase)
            {
                case Visit.SetDown: case Visit.Lift: Pose="Hold"; break;
                case Visit.Empty: Pose="Sad"; break;
                case Visit.Full: Pose="Happy"; break;
                case Visit.Collapsed: case Visit.Preview: Pose="Hungry"; break;
                case Visit.Waiting: Pose="Peek"; break;
                case Visit.Rise: Pose="Notice"; break;
                case Visit.Inspect: case Visit.Eating: Pose="Peek"; break;
                default: Pose=null; break;
            }
        }

        void Walk(Visit phase, Point target)
        {
            Begin(phase);
            motion.Change(Activity.Walk);
            motion.WalkTo(new Point(Math.Max(left,Math.Min(right,target.X)),
                Math.Max(screen.Top+height,Math.Min(screen.Bottom,target.Y))));
        }

        public void Call(bool moveBowl)
        {
            if (DragLocked) return;
            Cancel();
            routine.Resume(false);
            if (!moveBowl) { hunger.EmptyNow(); Save(); }
            Approach(moveBowl);
        }

        void Approach(bool moveBowl)
        {
            motion.Place(motion.X,motion.Floor,screen,envelope);
            // Prefer the nearer seat when both sides fit.
            Right = anchor.X+Gap>right || (anchor.X-Gap>=left && motion.X<anchor.X);
            if (anchor.X-Gap<left && anchor.X+Gap>right)
                Right=anchor.X>screen.Left+screen.Width/2;
            Walk(moveBowl ? Visit.Fetch : Visit.Approach,
                new Point(anchor.X+(Right?-Gap:Gap),anchor.Y));
        }

        void Leave()
        {
            int step = Math.Min((int)(height*1.45), (right-left)/2);
            int sign = Right ? -1 : 1;
            int x = Feet.X+step*sign;
            int y = Feet.Y;
            if (x<left || x>right)
            {
                y += (Feet.Y>(screen.Bottom+screen.Top+height)/2 ? -1:1)*height;
                x = Feet.X-step*sign;
            }
            Walk(Visit.Leave,new Point(x,y));
        }

        public static string BitePose(int t)
        {
            return t<180 ? "Peek" : t<410 ? "Pick" : t<590 ? "Raise" :
                   t<830 ? "Bite" : t<1030 ? "Puff" : t<1190 ? "Chew" :
                   t<1360 ? "Puff" : "Chew";
        }

        // Do not advance the actual bite or touch the food queue during a drag.
        public void AnimateHeld(double ms)
        {
            motion.Animate(ms);
            if (State==Visit.Eating) Pose=BitePose((int)(motion.AnimationTime%BiteTime));
            if (State==Visit.Carry) Pose=CarryPose(motion.AnimationTime);
            if (State==Visit.Collapsed) Pose=HungryPose(motion.AnimationTime);
        }

        // Return true while the meal owns the motion clock.
        public bool Advance(double ms)
        {
            return Advance(ms,ms);
        }

        public bool Advance(double ms,double realMs)
        {
            if (routine.Automatic && !routine.Fast && State!=Visit.Preview)
            {
                if (!Active || Fullness<=0)
                    hunger.Advance(realMs,motion.State);
                saveElapsed+=realMs;
                if (saveElapsed>=15000) Save();
            }
            if (Collapsed && !recovering && State!=Visit.Collapsed && State!=Visit.Rise)
            {
                Cancel();
                RestoreCollapse();
            }
            if (!Active)
            {
                if (!routine.Automatic || routine.Fast) return false;
                if (!NeedsFood || motion.State==Activity.Sleep) return false;
                if (Play.IsPlaying(motion.State)) { routine.RequestMeal(); return false; }
                Call(false);
            }
            double previous=elapsed;
            elapsed+=ms;
            motion.Advance(recovering && State==Visit.Approach ? ms*2.3 : ms,height,envelope,screen);
            switch(State)
            {
                case Visit.Preview:
                    Pose=elapsed<3200 ? HungryPose(elapsed) : RisePose(elapsed-3200);
                    if (elapsed>=4050) Cancel();
                    break;
                case Visit.Collapsed:
                    Pose=HungryPose(elapsed);
                    if (Ready) Begin(Visit.Rise);
                    break;
                case Visit.Rise:
                    if (!Ready) { Begin(Visit.Collapsed); break; }
                    Pose=RisePose(elapsed);
                    if (elapsed>=800) { recovering=true; remaining=MealSize; Approach(false); }
                    break;
                case Visit.Waiting:
                    if (Ready) Begin(Visit.Inspect);
                    break;
                case Visit.SetDown:
                    Bowl=Between(from,anchor,(elapsed-300)/550);
                    if (elapsed>=930)
                    {
                        if (ReturningToFood) Approach(false);
                        else Cancel();
                    }
                    break;
                case Visit.Approach: case Visit.Fetch:
                    if (!motion.Arrived) break;
                    if (State==Visit.Fetch) { Begin(Visit.Lift); break; }
                    // A high shelf may be above the seated pet's reach.
                    if (Feet.Y-anchor.Y>height*.08) { Begin(Visit.Lift); break; }
                    Begin(Visit.Inspect);
                    break;
                case Visit.Inspect:
                    if (elapsed<550) break;
                    food.Refresh();
                    if (recovering && !Ready) { WaitForRecoveryFood(); break; }
                    if (food.Paused && !Ready) { Cancel(); break; }
                    if (!recovering)
                        remaining=Math.Min(remaining>0 ? remaining : MealSize, food.Available);
                    if (remaining==0) { hunger.CheckedEmpty=true; Save(); Begin(Visit.Empty); }
                    else Begin(Visit.Eating);
                    break;
                case Visit.Empty:
                    if (Ready) Begin(Visit.Inspect);
                    else if (elapsed>=1250) Leave();
                    break;
                case Visit.Eating:
                    Pose=BitePose((int)elapsed);
                    if (previous<830 && elapsed>=830)
                    {
                        if ((Collapsed && !Ready) || !food.EatOne())
                        {
                            if (recovering) WaitForRecoveryFood();
                            else if (Fullness>0) Begin(Visit.Full);
                            else Cancel();
                            break;
                        }
                        hunger.Swallow();
                        remaining--;
                        if (recovering) hunger.RecoveryLeft=remaining;
                        Save();
                    }
                    if (elapsed>=BiteTime)
                    {
                        if (remaining==0) Begin(Visit.Full);
                        else if (food.Available>0) Begin(Visit.Eating);
                        else if (recovering) WaitForRecoveryFood();
                        else Begin(Visit.Full);
                    }
                    break;
                case Visit.Full:
                    if (elapsed>=1050) Leave();
                    break;
                case Visit.Leave:
                    if (motion.Arrived) Cancel();
                    break;
                case Visit.Lift:
                    Bowl=Between(from,Held(),elapsed/520);
                    if (elapsed<640) break;
                    int direction = Feet.X < (left+right)/2 ? 1 : -1;
                    int distance = (int)(height*(1.6+random.NextDouble()*1.8));
                    int x = Math.Min(right-Gap/2,Math.Max(left+Gap/2,Feet.X+direction*distance));
                    Walk(Visit.Carry,new Point(x,Feet.Y+random.Next(-height/2,height/2+1)));
                    Right=!motion.FacesLeft;
                    Pose=CarryPose(0);
                    Bowl=Held();
                    break;
                case Visit.Carry:
                    Pose=CarryPose(elapsed);
                    Bowl=Held();
                    if (motion.Arrived)
                    {
                        anchor=BesideFeet();
                        food.Remember(anchor);
                        Begin(Visit.SetDown);
                    }
                    break;
            }
            return true;
        }

        void WaitForRecoveryFood()
        {
            if (Collapsed) RestoreCollapse();
            else Begin(Visit.Waiting);
        }

        public static string CarryPose(double time)
        {
            int i=(int)(time%Clip.WalkPeriod*4/Clip.WalkPeriod);
            return i==0 ? "StepA" : i==2 ? "StepB" : i==3 ? "Pass" : "Hold";
        }
    }
}
