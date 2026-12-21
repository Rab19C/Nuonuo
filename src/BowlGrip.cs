using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Nuonuo
{
    // The bowl is a separate layered window in front of the pet. Leave the
    // near paw transparent in that window, so the actual paw shows through
    // and mouse events at the paw still reach the pet.
    internal struct BowlGrip
    {
        readonly string pose;
        readonly bool right;
        readonly Rectangle pet;

        public BowlGrip(string pose, bool right, Rectangle petBounds, Point bowlOrigin)
        {
            this.pose = pose;
            this.right = right;
            pet = new Rectangle(petBounds.X-bowlOrigin.X, petBounds.Y-bowlOrigin.Y,
                petBounds.Width, petBounds.Height);
        }

        public bool Active { get { return pose != null; } }

        // Contours in the original left-facing meal sprites, from the
        // upper sleeve around the mitten and back to the lower sleeve.
        Size Outline(GraphicsPath path)
        {
            switch (pose)
            {
                case "StepA":
                    path.AddBezier(154,378, 113,377, 72,376, 54,386);
                    path.AddBezier(54,386, 34,397, 35,418, 51,429);
                    path.AddBezier(51,429, 67,442, 128,447, 157,447);
                    path.AddBezier(157,447, 191,448, 187,379, 154,378);
                    return new Size(503,710);
                case "StepB":
                    path.AddBezier(158,379, 122,377, 71,377, 52,386);
                    path.AddBezier(52,386, 29,398, 31,419, 46,431);
                    path.AddBezier(46,431, 63,445, 124,449, 160,449);
                    path.AddBezier(160,449, 195,450, 191,382, 158,379);
                    return new Size(514,710);
                case "Hold":
                    path.AddBezier(160,384, 114,383, 74,383, 57,394);
                    path.AddBezier(57,394, 39,406, 41,424, 56,437);
                    path.AddBezier(56,437, 70,448, 125,452, 162,454);
                    path.AddBezier(162,454, 200,455, 195,386, 160,384);
                    return new Size(515,720);
                case "Pass":
                    path.AddBezier(158,384, 113,383, 71,383, 53,394);
                    path.AddBezier(53,394, 34,407, 36,427, 53,441);
                    path.AddBezier(53,441, 74,453, 125,454, 163,455);
                    path.AddBezier(163,455, 205,456, 196,387, 158,384);
                    return new Size(525,720);
                default: throw new InvalidOperationException("Unknown grip pose: "+pose);
            }
        }

        public Bitmap Render(Bitmap bowl)
        {
            using (var mask = new GraphicsPath(FillMode.Alternate))
            {
                Size original = Outline(mask);
                mask.CloseFigure();
                float sx = (float)pet.Width/original.Width, sy = (float)pet.Height/original.Height;
                using (var transform = new Matrix(right ? -sx : sx, 0, 0, sy,
                    right ? pet.Right : pet.Left, pet.Top))
                    mask.Transform(transform);
                // The even-odd fill keeps the bowl everywhere except the paw.
                mask.AddRectangle(new Rectangle(Point.Empty,bowl.Size));
                var result = new Bitmap(bowl.Width,bowl.Height,PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(result))
                using (var texture = new TextureBrush(bowl))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.FillPath(texture,mask);
                }
                return result;
            }
        }
    }
}
