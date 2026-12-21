using System;

namespace Nuonuo
{
    enum Response { None, Curious, Irritated, Tantrum, Scratch }

    // The click window and cooldown use monotonic time independently of animation frames.
    sealed class Play
    {
        const int Window=30000, Cooldown=300000;
        int taps;
        double deadline, ignoreUntil;
        public Response State { get; private set; }
        public double Elapsed { get; private set; }
        public bool Active { get { return State!=Response.None; } }
        public const int ThrowAt=380, JumpAt=550, LandAt=970, CollectAt=2490, TakeAt=2820;
        public static bool IsPlaying(Activity state) { return state==Activity.Phone || state==Activity.Game; }

        public void EndSession()
        {
            taps=0;
            State=Response.None;
            Elapsed=0;
        }

        public void Click(double now)
        {
            if (State==Response.Tantrum) return;
            if (now<ignoreUntil)
            {
                if (State!=Response.Scratch) Begin(Response.Scratch);
                return;
            }
            if (now>deadline) taps=0;
            deadline=now+Window;
            taps++;
            if (taps<=2) Begin(Response.Curious);
            else if (taps<=4) Begin(Response.Irritated);
            else
            {
                Begin(Response.Tantrum);
                taps=0;
                ignoreUntil=now+Cooldown;
            }
        }

        void Begin(Response state)
        {
            State=state;
            Elapsed=0;
        }

        public void Advance(double ms)
        {
            if (!Active) return;
            Elapsed+=ms;
            int duration=State==Response.Tantrum ? 3100 : State==Response.Scratch ? 1060 :
                State==Response.Curious ? 1570 : 1360;
            if (Elapsed>=duration) State=Response.None;
        }

        public static string GameFrame(double ms)
        {
            // Small steering corrections, two long bends and a rest.
            double t=ms%7200;
            if ((t>=940 && t<1370) || (t>=1610 && t<1870) || (t>=5460 && t<6220)) return "LeanLeft";
            if ((t>=2940 && t<3820) || (t>=4370 && t<4720) || (t>=6400 && t<6690)) return "LeanRight";
            return "Pad";
        }

        public string Pose(bool game)
        {
            double t=Elapsed;
            if (State==Response.Curious || State==Response.Irritated)
            {
                bool curious=State==Response.Curious;
                if (t<150 || t>=(curious?1390:1180)) return game ? "Turn" : "Pause";
                return game ? (curious?"Ask":"Scowl") : (curious?"Wonder":"Glare");
            }
            if (State==Response.Scratch)
            {
                bool up=(int)(t/150)%2==1;
                return game ? (up?"BackHigh":"BackLow") : (up?"BellyDown":"BellyUp");
            }
            if (State!=Response.Tantrum) throw new InvalidOperationException();
            if (t<130) return game?"Scowl":"Glare";
            if (t<ThrowAt) return game?"RaisePad":"RaisePhone";
            if (t<JumpAt) return game?"SpinBack":"Squat";
            if (t<LandAt)
            {
                if (game && t<JumpAt+95) return "SpinBack";
                if (game && t<JumpAt+245) return "SpinSide";
                return "Jump";
            }
            if (t<1120) return "Land";
            if (t<2100) return (t-1120)%330<185 ? "Stamp" : (t-1120)%330<250 ? "Land":"Pout";
            if (t<CollectAt) return "Pout";
            if (t<TakeAt) return game ? "SpinFront" : "Squat";
            return game ? "Turn" : "Pause";
        }
    }
}
