using System;
using System.Drawing;
using System.Collections.Generic;

namespace Nuonuo
{
    enum Crossing { Fetch, Lift, Carry, HitEdge, Bump, Hurt, Climb, SetDown, Done }

    // A temporary actor owns travel. The seated meal, inventory and home
    // position remain untouched until the bowl is safely on the new screen.
    sealed class Relocation
    {
        readonly Motion actor=new Motion();
        int height,width;
        Size size;
        bool sideWall,positive,turnBack;
        Display[] screens;
        Display source;
        Point drop,original,from;
        double elapsed;
        Queue<Point> route;
        public Display Target { get; private set; }
        public Crossing State { get; private set; }
        public bool Right { get; private set; }
        public Point Feet { get { return new Point((int)Math.Round(actor.X),actor.Floor); } }
        Point Center { get { return new Point(Feet.X,Feet.Y-height/2); } }
        public Point Bowl { get; private set; }
        public bool BowlVisible { get { return State!=Crossing.Climb && State!=Crossing.HitEdge &&
            State!=Crossing.Hurt && (State!=Crossing.Bump || turnBack); } }
        public bool Holding { get { return State==Crossing.Lift || State==Crossing.Carry || State==Crossing.SetDown; } }
        public string Grip { get { return !Holding ? null : State==Crossing.Carry ? Dining.CarryPose(actor.Elapsed) : "Hold"; } }
        public int BowlWidth
        {
            get
            {
                double lift=State==Crossing.Lift ? elapsed/520 : State==Crossing.SetDown ? 1-(elapsed-250)/550 :
                    State==Crossing.Carry || (State==Crossing.Bump && turnBack) ? 1 : 0;
                return width-(int)(Math.Max(0,Math.Min(1,lift))*(width-Math.Min(width,(int)(height*.6))));
            }
        }

        public Relocation(Display[] screens,Display source,Display target,Point drop,Point bowl,Size size,int width)
        {
            this.screens=screens;
            this.size=size;
            this.height=size.Height;
            this.width=width;
            this.source=source;
            Target=target;
            this.drop=target.Clamp(drop,size);
            Bowl=original=bowl;
            Place(this.drop,target);
            if (source==null)
            {
                Begin(Crossing.Climb);
                return;
            }
            Fetch();
        }

        void Place(Point position,Display screen)
        {
            actor.Place(position.X,position.Y,screen.Area,size);
        }

        void Begin(Crossing phase)
        {
            elapsed=0;
            State=phase;
            from=Bowl;
            actor.Change(Activity.Idle);
        }

        void Travel(Crossing phase,Display start,Display end,Point goal)
        {
            Begin(phase);
            route=Display.Route(screens,start,end,goal,size);
            actor.Change(Activity.Walk);
            actor.WalkTo(route.Dequeue());
            Right=!actor.FacesLeft;
        }

        int Gap { get { return Dining.Spacing(height,width); } }

        void Fetch()
        {
            Bowl=original;
            bool leftOfBowl=Target.Area.Left>=source.Area.Left;
            if (original.X-Gap<source.Area.Left+size.Width/2) leftOfBowl=false;
            else if (original.X+Gap>source.Area.Right-(size.Width+1)/2) leftOfBowl=true;
            var goal=new Point(original.X+(leftOfBowl?-Gap:Gap),original.Y);
            Travel(Crossing.Fetch,Display.At(screens,Center),source,goal);
        }

        Point Held()
        {
            var offset=Dining.CarryOffset(height,Math.Min(width,(int)(height*.6)));
            var held=new Point(Feet.X+(Right?1:-1)*offset.X,Feet.Y-offset.Y);
            if (turnBack)
                held.X=Math.Max(Target.Area.Left+BowlWidth/2,Math.Min(Target.Area.Right-(BowlWidth+1)/2,held.X));
            return held;
        }

        Point Resting()
        {
            var a=Target.Area;
            int x=Feet.X+(Right?Gap:-Gap);
            return new Point(Math.Max(a.Left+width/2,Math.Min(a.Right-(width+1)/2,x)),Feet.Y);
        }

        void PutDown(bool fresh)
        {
            var area=Target.Area;
            bool room=Right ? Feet.X+Gap+width/2<area.Right : Feet.X-Gap-width/2>area.Left;
            if (fresh || !room)
            {
                Right=Feet.X<area.Left+area.Width/2;
                Bowl=Held();
            }
            Begin(Crossing.SetDown);
        }

        void Carry()
        {
            Travel(Crossing.Carry,Display.At(screens,Center),Target,turnBack ? Wall() : drop);
            Bowl=Held();
        }

        void WallDirection(Display here,Display lost)
        {
            sideWall=lost.Bounds.Right<=here.Bounds.Left || lost.Bounds.Left>=here.Bounds.Right;
            positive=sideWall ? lost.Bounds.Left>here.Bounds.Left : lost.Bounds.Top>here.Bounds.Top;
        }

        Point Wall()
        {
            var area=Target.Area;
            var wall=sideWall ? new Point(positive?area.Right:area.Left,drop.Y)
                : new Point(drop.X,positive?area.Bottom:area.Top);
            return Target.Clamp(wall,size);
        }

        // If the destination vanishes while she is back on the original
        // monitor, she hits its edge with the dish and settles there again.
        public Display RemainingSource(Display[] connected)
        {
            if (source==null || (State!=Crossing.Fetch && State!=Crossing.Lift && State!=Crossing.Carry)
                || Display.At(screens,Center)!=source) return null;
            return Display.Find(connected,source.Id);
        }

        public void ReturnToSource(Display[] connected,Display remaining,Size updatedSize,Point landing)
        {
            WallDirection(source,Target);
            turnBack=true;
            Reflow(connected,remaining,updatedSize,landing);
        }

        void LostSource(bool onTarget)
        {
            source=null;
            var edge=Wall();
            if (State==Crossing.Carry)
            {
                if (!onTarget) Place(edge,Target);
                Carry();
            }
            else
            {
                if (!onTarget) Place(drop,Target);
                Travel(Crossing.HitEdge,Target,Target,edge);
                Right=sideWall && positive;
            }
        }

        public void Reflow(Display[] connected,Display target,Size updatedSize,Point? landing=null)
        {
            var oldTarget=Target;
            var oldLocation=Display.At(screens,Center);
            size=updatedSize;
            height=size.Height;
            width=Dining.DishWidth(target.Area,height);
            var current=Display.Find(connected,oldLocation.Id);
            var mapped=current==null ? target.Clamp(Feet,size) : oldLocation.Map(Feet,current);
            drop=target.Clamp(landing ?? Target.Map(drop,target),size);
            Target=target;
            screens=connected;
            if (State==Crossing.Climb) mapped.Y=target.Area.Bottom;
            Place(mapped,current ?? target);
            if (source!=null)
            {
                var updated=Display.Find(screens,source.Id);
                if (updated==null && State!=Crossing.SetDown)
                {
                    WallDirection(oldTarget,source);
                    LostSource(current==target);
                    return;
                }
                if (updated!=null) original=source.Map(original,updated);
                source=updated;
            }
            if (State==Crossing.Fetch) Fetch();
            else if (State==Crossing.Lift)
            {
                from=original;
                Bowl=Between(from,Held(),elapsed/520);
            }
            else if (State==Crossing.Carry) Carry();
            else if (State==Crossing.Bump && turnBack) Bowl=Held();
            else if (State==Crossing.SetDown) PutDown(true);
            else if (State==Crossing.HitEdge) Begin(Crossing.Bump);
        }

        static Point Between(Point a,Point b,double t)
        {
            t=Math.Max(0,Math.Min(1,t));
            t=t*t*(3-2*t);
            return new Point(a.X+(int)Math.Round((b.X-a.X)*t),a.Y+(int)Math.Round((b.Y-a.Y)*t));
        }

        public void Advance(double ms)
        {
            elapsed+=ms;
            switch(State)
            {
                case Crossing.Fetch: case Crossing.Carry: case Crossing.HitEdge:
                    int pace=State==Crossing.Carry ? 2 : 3;
                    actor.Advance(ms*pace,Math.Max(350,height),size,Target.Area);
                    if (State==Crossing.Carry) Bowl=Held();
                    if (!actor.Arrived) return;
                    if (route.Count!=0)
                    {
                        actor.WalkTo(route.Dequeue());
                        if (State==Crossing.Carry) Right=!actor.FacesLeft;
                    }
                    else if (State==Crossing.HitEdge) Begin(Crossing.Bump);
                    else if (State==Crossing.Fetch)
                    {
                        Right=original.X>Feet.X;
                        Begin(Crossing.Lift);
                    }
                    else if (turnBack)
                    {
                        if (sideWall) Right=positive;
                        Begin(Crossing.Bump);
                        Bowl=Held();
                    }
                    else PutDown(false);
                    break;
                case Crossing.Lift:
                    Bowl=Between(from,Held(),elapsed/520);
                    if (elapsed>=640) Carry();
                    break;
                case Crossing.Bump:
                    if (elapsed>=360)
                    {
                        if (turnBack) { turnBack=false; Carry(); }
                        else Begin(Crossing.Hurt);
                    }
                    break;
                case Crossing.Hurt:
                    if (elapsed>=1280) PutDown(true);
                    break;
                case Crossing.Climb:
                    if (elapsed>=2720) PutDown(true);
                    break;
                case Crossing.SetDown:
                    Bowl=Between(from,Resting(),(elapsed-250)/550);
                    if (elapsed>=930) Begin(Crossing.Done);
                    break;
            }
        }

        public Bitmap Frame(Clip clip,out Point position)
        {
            Bitmap frame;
            if (State==Crossing.Climb) frame=clip.Climb(elapsed);
            else if (State==Crossing.Bump || State==Crossing.Hurt)
                frame=clip.Moving(State==Crossing.Bump ? "Bump" : "Hurt",Right);
            else if (Holding) frame=clip.Meal(Grip,Right);
            else frame=clip.Get(actor.State,actor.Elapsed,actor.FacesLeft);
            position=actor.TopLeft(frame.Size);
            if (State==Crossing.Bump && sideWall)
            {
                int contact=Right ? Target.Area.Right-frame.Width : Target.Area.Left;
                double recoil=Math.Sin(elapsed*Math.PI/500);
                position.X=contact+(Right?-1:1)*(int)(height*.09*recoil);
            }
            return frame;
        }
    }
}
