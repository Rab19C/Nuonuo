using System;
using System.IO;
using System.Globalization;

namespace Nuonuo
{
    // Keep the v4 energy scale regardless of the selected interval.
    // Below zero we always count real milliseconds since the last meal ran out.
    sealed class Hunger
    {
        const double Capacity=600000;
        const double Limit=3600000;
        internal const int DefaultMinutes=60, MaxMinutes=1440;
        internal const double SleepRate=2;
        readonly string path, intervalPath;
        public int IntervalMinutes { get; private set; }
        internal long SavedTicks { get; private set; }
        internal double UntilEmpty { get { return Math.Max(0,reserve)/Capacity*IntervalMinutes*60000; } }
        double reserve=Capacity;
        public bool CheckedEmpty;
        public int RecoveryLeft;
        public bool Collapsed { get { return reserve<=-Limit; } }
        public double Fullness { get { return Math.Max(0,reserve)*100/Capacity; } }
        public int MinutesEmpty { get { return (int)Math.Max(0,-reserve/60000); } }

        // A read-only projection for callers without a bowl. Loading the pet
        // itself starts at the checkpoint and accounts for meals first.
        public Hunger(string root, DateTime now) : this(root)
        {
            Advance(Elapsed(now),Activity.Idle);
        }

        internal Hunger(string root)
        {
            path=Path.Combine(root,"hunger-v4.txt");
            intervalPath=Path.Combine(root,"hunger-interval.txt");
            int minutes;
            IntervalMinutes=File.Exists(intervalPath) && Int32.TryParse(File.ReadAllText(intervalPath),out minutes)
                && Valid(minutes) ? minutes : DefaultMinutes;
            if (!File.Exists(path)) return;
            string[] parts=File.ReadAllText(path).Split('|');
            long saved,since;
            double energy;
            if ((parts.Length!=4 && parts.Length!=5) || !Int64.TryParse(parts[0],out saved) || saved<0 ||
                saved>DateTime.MaxValue.Ticks || !Double.TryParse(parts[1],NumberStyles.Float,
                CultureInfo.InvariantCulture,out energy) || !(energy>=0 && energy<=Capacity) ||
                !Int64.TryParse(parts[2],out since) || since<0 || since>saved) return;
            CheckedEmpty=parts[3]=="1";
            int left;
            if (parts.Length==5 && Int32.TryParse(parts[4],out left) && left>0 && left<Dining.MealSize)
                RecoveryLeft=left;
            reserve=energy>0 ? energy : -(saved-since)/(double)TimeSpan.TicksPerMillisecond;
            SavedTicks=saved;
        }

        internal double Elapsed(DateTime now)
        {
            return SavedTicks==0 ? 0 : Math.Max(0,(now.Ticks-SavedTicks)/(double)TimeSpan.TicksPerMillisecond);
        }

        static bool Valid(int minutes) { return minutes>=1 && minutes<=MaxMinutes; }

        public void SetInterval(int minutes)
        {
            if (!Valid(minutes)) throw new ArgumentOutOfRangeException("minutes");
            Storage.Write(intervalPath,minutes.ToString(CultureInfo.InvariantCulture));
            IntervalMinutes=minutes;
        }

        public void Advance(double ms,Activity activity)
        {
            if (ms<=0) return;
            if (reserve<=0) { reserve-=ms; return; }
            double multiplier=activity==Activity.Sleep ? SleepRate : 1;
            double rate=Capacity*multiplier/(IntervalMinutes*60000.0);
            double untilEmpty=reserve/rate;
            // Split at zero. Round away sub-millisecond drift across many frames.
            if (Math.Abs(ms-untilEmpty)<0.001) reserve=0;
            else if (ms>untilEmpty) reserve=untilEmpty-ms;
            else reserve-=ms*rate;
        }

        public void EmptyNow()
        {
            if (reserve>0) reserve=0;
            CheckedEmpty=false;
        }

        public void Swallow(int portions=1)
        {
            reserve=Math.Min(Capacity,Math.Max(0,reserve)+portions*(Capacity/Dining.MealSize));
            CheckedEmpty=false;
        }

        public void Save(DateTime now)
        {
            long since=reserve>0 ? 0 : now.Ticks+(long)Math.Round(reserve*TimeSpan.TicksPerMillisecond);
            Storage.Write(path,now.Ticks+"|"+Math.Max(0,reserve).ToString("R",CultureInfo.InvariantCulture)+
                "|"+since+"|"+(CheckedEmpty?"1":"0")+(RecoveryLeft>0 ? "|"+RecoveryLeft : ""));
            SavedTicks=now.Ticks;
        }
    }
}
