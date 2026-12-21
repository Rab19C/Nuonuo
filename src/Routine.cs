using System;
using System.Drawing;

namespace Nuonuo
{
    // Time is in milliseconds. Holding pauses the routine but not the animation.
    sealed class Routine
    {
        const int PhoneDuration=10*60000, GameDuration=15*60000;
        const double FatigueInterval=60*60000, PlayFatigueRate=1.3;
        readonly Random random;
        readonly Motion motion;
        readonly Reaction[] reactions = { Reaction.Smile, Reaction.Laugh, Reaction.Kicks };
        int nextReaction = 3;
        int walksLeft, demoVideosLeft;
        double until, swipeAt, videoStart;
        bool closing,mealPending,gameNext=true;
        public readonly Play Interaction=new Play();
        public bool Playing { get { return Play.IsPlaying(motion.State); } }
        public bool Settling { get { return motion.State==Activity.Game && closing && motion.AnimationTime-until>=460; } }
        Reaction reaction;

        public bool Automatic { get; private set; }
        public bool Fast { get; private set; }
        public bool Companion { get; private set; }
        public bool Away { get; private set; }
        public bool AtDesk { get { return Companion && !Away; } }
        public Point Seat { get; set; }
        public double Fatigue { get; private set; }
        public PhonePose Pose { get; private set; }
        public double SleepTime { get { return Fast ? 8000 : 60000; } }
        public bool Waking { get { return Automatic && motion.State==Activity.Sleep && Fatigue*SleepTime < 1200; } }
        public Routine(Motion motion, Random random)
        {
            this.motion = motion;
            this.random = random;
            Automatic = true;
            Rest(1);
        }

        internal void RequestMeal() { mealPending=true; }

        public void Accompany(bool enabled,bool busy)
        {
            bool sleeping=Automatic && !Fast && motion.State==Activity.Sleep;
            Companion=enabled;
            Away=false;
            Automatic=true;
            Fast=false;
            if (busy || sleeping) return;
            Interaction.EndSession();
            if (enabled && Fatigue<1) StartGame();
            else Resume(false);
        }

        // The selected window still belongs to this session while minimized.
        // Preserve dining and sleep clocks across both transitions.
        public void SetAway(bool value,bool dining)
        {
            if (!Companion || Away==value) return;
            Away=value;
            if (dining || motion.State==Activity.Sleep) return;
            Resume(false);
        }

        public void ReturnToSeat()
        {
            motion.Change(Activity.Walk);
            motion.WalkTo(Seat);
        }

        public void Tap(double now)
        {
            if (Playing && !closing && !mealPending && (!Automatic || Fatigue<1)) Interaction.Click(now);
        }

        public void Manual(Activity state)
        {
            Automatic = false;
            Fast = false;
            Interaction.EndSession();
            if (state == Activity.Phone) PickUp();
            else if (state == Activity.Game) StartGame();
            else motion.Change(state);
        }

        public void Resume(bool fast, bool restartDemo = false)
        {
            Automatic = true;
            Fast = fast;
            Interaction.EndSession();
            if (fast) gameNext=false;
            if (restartDemo)
            {
                Fatigue = 0;
                nextReaction = reactions.Length;
            }
            if (Fatigue >= 1) motion.Change(Activity.Sleep);
            else if (AtDesk) ReturnToSeat();
            else Rest(1);
        }

        void Rest(int walks)
        {
            walksLeft = walks;
            motion.Change(Activity.Idle);
            until = Fast ? random.Next(600,1200) : random.Next(3000,6500);
        }

        // Walking anywhere in this inset lets her sit down or stand up at
        // the same point without having to jump away from the screen edge.
        public void ChooseTarget(int height, Size envelope, Rectangle area)
        {
            int left = area.Left + envelope.Width/2;
            int top = area.Top + envelope.Height;
            int width = Math.Max(0,area.Width - envelope.Width);
            int depth = Math.Max(0,area.Height - envelope.Height);
            double distance = Math.Min(height * (Fast ? 0.65 : 1.5 + 3*random.NextDouble()),
                (Fast ? 0.23 : 0.65) * Math.Max(width,depth));
            // Choose a heading with room to walk. Prefer a visible horizontal
            // component, since the walk cycle is a side view.
            Point best = new Point((int)motion.X, motion.Floor);
            double bestScore = -1;
            for (int i=0; i<12; ++i)
            {
                double angle = random.NextDouble() * Math.PI * 2;
                int x = (int)Math.Round(motion.X + Math.Cos(angle)*distance);
                int y = (int)Math.Round(motion.Floor + Math.Sin(angle)*distance);
                x = Math.Max(left, Math.Min(x, left+width));
                y = Math.Max(top, Math.Min(y, top+depth));
                double dx = x - motion.X, dy = y - motion.Floor;
                double score = dx*dx + 0.8*dy*dy;
                if (score > bestScore) { best = new Point(x,y); bestScore = score; }
                if (score > distance*distance*0.79 && Math.Abs(dx) > distance*0.36) break;
            }
            motion.WalkTo(best);
        }

        void StartGame()
        {
            motion.Change(Activity.Game);
            closing=mealPending=false;
        }

        void StartPlay()
        {
            Interaction.EndSession();
            if (Away) { PickUp(); return; }
            if (gameNext) StartGame();
            else PickUp();
            gameNext=!gameNext;
        }

        void PickUp()
        {
            motion.Change(Activity.Phone);
            closing=mealPending=false;
            demoVideosLeft=3;
            Pose = PhonePose.Sit;
            swipeAt = Phone.Opening + (Fast ? 450 : 1500);
            until = 0;
        }

        // Shuffle a set of three, to show all the reactions without forcing
        // every phone session to play in exactly the same order.
        Reaction Next()
        {
            if (nextReaction == reactions.Length)
            {
                for (int i=reactions.Length-1; i>0; i--)
                {
                    int j = random.Next(i+1);
                    Reaction temp = reactions[i];
                    reactions[i] = reactions[j];
                    reactions[j] = temp;
                }
                nextReaction = 0;
            }
            return reactions[nextReaction++];
        }

        bool EndOfSession(bool game)
        {
            if (mealPending || Fatigue>=1) return true;
            if (AtDesk && game) return false;
            if (Fast) return game ? motion.Elapsed>=12000 : demoVideosLeft==0;
            return motion.Elapsed>=(game ? GameDuration : PhoneDuration);
        }

        void PlayDevice(double ms,bool held=false)
        {
            double t = motion.AnimationTime;
            bool game=motion.State==Activity.Game;
            if (closing)
            {
                bool sleep=Fatigue>=1 && !mealPending;
                Pose = Phone.Finish(t-until,sleep);
                if (!held && t >= until + Phone.Closing)
                {
                    if (sleep) motion.Change(Activity.Sleep);
                    else Rest(Fast ? 1 : random.Next(1,4));
                }
                return;
            }
            if (!game && t < Phone.Opening) { Pose = Phone.Start(t); return; }
            if (Fast && !held) Fatigue = Math.Min(1, Fatigue + ms / 18000);
            if (!held && Automatic && (game || t>=until) && EndOfSession(game))
            {
                closing = true;
                until = t;
                Pose = PhonePose.Draw;
                return;
            }
            if (game) return;
            if (t >= swipeAt)
            {
                reaction = Next();
                if (Fast && !held) demoVideosLeft--;
                videoStart = t;
                until = t + Phone.Duration(reaction);
                swipeAt = until + (Fast ? 520 : random.Next(2000,4900));
            }
            Pose = t < until ? Phone.Video(t-videoStart,reaction) : PhonePose.Look;
        }

        public void AnimateHeld(double ms)
        {
            if (Playing && Interaction.Active) { Interaction.Advance(ms); return; }
            motion.Animate(ms);
            if (Playing) PlayDevice(ms,true);
        }

        public void Advance(double ms, int height, Size envelope, Rectangle area, double? realMs=null)
        {
            // Use the same active time as hunger even if an animation step is
            // capped or a click reaction has paused the device's animation.
            double elapsed=realMs ?? ms;
            if (Automatic && !Fast && motion.State!=Activity.Sleep)
            {
                double next=Fatigue+elapsed*(Playing ? PlayFatigueRate : 1)/FatigueInterval;
                Fatigue=next>=1-1e-10 ? 1 : next;
                if (Fatigue>=1 && !Playing) { motion.Change(Activity.Sleep); return; }
            }
            // Resume the interrupted video or game at its exact frame.
            if (Playing && Interaction.Active) { Interaction.Advance(ms); return; }
            motion.Advance(ms,height,envelope,area);
            if (Playing) { PlayDevice(ms); return; }
            if (!Automatic) return;
            switch (motion.State)
            {
                case Activity.Idle:
                    if (AtDesk) { ReturnToSeat(); return; }
                    if (motion.Elapsed < until) return;
                    if (walksLeft == 0) StartPlay();
                    else
                    {
                        motion.Change(Activity.Walk);
                        ChooseTarget(height,envelope,area);
                    }
                    break;
                case Activity.Walk:
                    if (motion.Arrived)
                    {
                        if (AtDesk) StartGame();
                        else Rest(walksLeft-1);
                    }
                    break;
                case Activity.Sleep:
                    Fatigue = Math.Max(0,Fatigue - (Fast ? ms : elapsed)/SleepTime);
                    if (Waking) Pose = Fatigue*SleepTime > 360 ? PhonePose.Stretch : PhonePose.Sit;
                    if (Fatigue <= 0.000001)
                    {
                        Fatigue = 0;
                        Fast = false;
                        if (AtDesk) ReturnToSeat();
                        else Rest(1);
                    }
                    break;
            }
        }
    }
}
