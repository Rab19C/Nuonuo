using System;

namespace Nuonuo
{
    // The executable stays closed. Replay only meals that were due between
    // the saved instant and launch, using the base (awake) hunger interval.
    internal static class OfflineMeals
    {
        internal static void Leave(FoodBowl food,Hunger hunger,DateTime now,int remaining=0)
        {
            hunger.Save(now);
            food.Refresh();
            food.RememberMenu(now.Ticks,remaining);
        }

        internal static Hunger Resume(FoodBowl food,DateTime now)
        {
            var hunger=new Hunger(food.Root);
            double elapsed=hunger.Elapsed(now);
            if (elapsed<=0) return hunger;

            var menu=food.LoadMenu(hunger.SavedTicks);
            int meal=Dining.MealSize;
            int pending=hunger.RecoveryLeft>0 ? hunger.RecoveryLeft : menu.Remaining;
            if (!hunger.Collapsed && pending>0)
            {
                int finished=menu.Take(pending);
                if (finished>0) hunger.Swallow(finished);
                if (hunger.RecoveryLeft>0) hunger.RecoveryLeft-=finished;
            }

            // Once empty, she eats immediately. Each complete meal buys one
            // more interval. Only the final plate can be smaller than ten.
            double before=hunger.UntilEmpty;
            if (elapsed+0.0001>=before && menu.Available>=(hunger.Collapsed ? meal : 1))
            {
                hunger.Advance(before,Activity.Idle);
                elapsed=Math.Max(0,elapsed-before);
                double interval=hunger.IntervalMinutes*60000.0;
                double due=(1+Math.Floor((elapsed+0.0001)/interval))*meal;
                int eaten=menu.Take((int)Math.Min(due,menu.Available));
                if (eaten>0)
                {
                    if (hunger.Collapsed) hunger.RecoveryLeft=Math.Max(0,meal-eaten);
                    int prior=(eaten-1)/meal;
                    elapsed=Math.Max(0,elapsed-prior*interval);
                    hunger.Swallow(eaten-prior*meal);
                }
            }
            hunger.Advance(elapsed,Activity.Idle);
            if (hunger.Collapsed) hunger.RecoveryLeft=0;
            // This atomic checkpoint invalidates the old menu. Reopening now
            // cannot charge the same interval a second time.
            hunger.Save(now);
            return hunger;
        }
    }
}
