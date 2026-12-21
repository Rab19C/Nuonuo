using System;

namespace Nuonuo
{
    enum PhonePose
    {
        Sit, Draw, Look, Touch, Swipe, Smile, Grin, Laugh, Chuckle, KickLeft, KickRight, Doze, Stretch
    }

    enum Reaction { Smile, Laugh, Kicks }

    // Each swipe is followed by exactly one complete reaction. Keep the
    // frames at performance speed even during a fast demonstration.
    static class Phone
    {
        public const int Opening = 850, Closing = 1100;

        public static PhonePose Start(double t)
        {
            return t < 360 ? PhonePose.Sit : PhonePose.Draw;
        }

        public static PhonePose Finish(double t, bool tired)
        {
            if (t < 460) return PhonePose.Draw;
            return tired ? PhonePose.Doze : PhonePose.Sit;
        }

        public static int Duration(Reaction reaction)
        {
            return reaction == Reaction.Smile ? 2250 : reaction == Reaction.Laugh ? 2750 : 3450;
        }

        public static PhonePose Video(double t, Reaction reaction)
        {
            if (t < 150) return PhonePose.Touch;
            if (t < 350) return PhonePose.Swipe;
            if (t < 480) return PhonePose.Touch;
            if (t < 960) return PhonePose.Look;
            if (t < 1230) return PhonePose.Smile;
            if (reaction == Reaction.Smile)
                return t < 1710 ? PhonePose.Grin : PhonePose.Smile;
            if (reaction == Reaction.Kicks && t >= 1530 && t < 2920)
                return ((int)((t - 1530) / 155) % 2 == 0) ? PhonePose.KickLeft : PhonePose.KickRight;
            if (t < Duration(reaction) - 360)
                return ((int)((t - 1230) / 210) % 2 == 0) ? PhonePose.Laugh : PhonePose.Chuckle;
            return PhonePose.Grin;
        }
    }
}
