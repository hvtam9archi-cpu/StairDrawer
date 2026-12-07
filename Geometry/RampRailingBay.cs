using System;
using System.Collections.Generic;
using System.Linq;
using StairDrawer.Models;

namespace StairDrawer.Geometry
{
    // Round stainless horizontal tubes, each a separate physical member between two round posts.
    internal sealed class RampRailingBay
    {
        private readonly IReadOnlyList<Point2> _surface;
        public RampRailingBay(Point2 first, Point2 last, IReadOnlyList<Point2> surface = null, bool hasKerb = true)
        {
            if (last.X - first.X <= RampParameters.PostWidth)
                throw new ArgumentException("Khoang lan can quá ngắn cho hai trụ tròn.");
            First = first; Last = last;
            _surface = surface ?? new[] { first, last };
            HasKerb = hasKerb;
            double top = RampParameters.UpperHandrailHeight - RampParameters.HandrailDiameter * ThicknessFactor;
            ClearOpening = (top - (hasKerb ? RampParameters.KerbHeight : RampParameters.LowGuardBottom)
                - RailCount * RampParameters.InfillWidth * ThicknessFactor) / (hasKerb ? RailCount + 1 : RailCount);
        }
        public Point2 First { get; }
        public Point2 Last { get; }
        public bool HasKerb { get; }
        public int RailCount => RampParameters.HorizontalRailCount + (HasKerb ? 0 : 1);
        public double ClearOpening { get; }
        public double Slope => (Last.Y - First.Y) / (Last.X - First.X);
        public double ThicknessFactor => Math.Sqrt(1 + Slope * Slope);
        public double SurfaceAt(double x)
        {
            for (int i = 1; i < _surface.Count; i++)
                if (x <= _surface[i].X || i == _surface.Count - 1)
                    return _surface[i - 1].Y + (_surface[i].Y - _surface[i - 1].Y)
                        * ((x - _surface[i - 1].X) / (_surface[i].X - _surface[i - 1].X));
            throw new InvalidOperationException("Missing bay surface.");
        }
        public double RailBottom(int index) => (HasKerb ? RampParameters.KerbHeight + ClearOpening : RampParameters.LowGuardBottom)
            + index * (ClearOpening + RampParameters.InfillWidth * ThicknessFactor);

        public IReadOnlyList<PolylinePrimitive> Members()
        {
            var result = new List<PolylinePrimitive>();
            double left = First.X + RampParameters.PostWidth * .5;
            double right = Last.X - RampParameters.PostWidth * .5;
            for (int i = 0; i < RailCount; i++)
            {
                double bottom = RailBottom(i), top = bottom + RampParameters.InfillWidth * ThicknessFactor;
                var path = new List<Point2> { new Point2(left, SurfaceAt(left)) };
                path.AddRange(_surface.Where(point => point.X > left && point.X < right));
                path.Add(new Point2(right, SurfaceAt(right)));
                var centers = path.Select(point => point + new Point2(0, (bottom + top) * .5)).ToArray();
                var lower = RampRailingGeometry.Offset(centers, -RampParameters.InfillWidth * .5).ToArray();
                var upper = RampRailingGeometry.Offset(centers, RampParameters.InfillWidth * .5).ToArray();
                lower[0] = new Point2(left, SurfaceAt(left) + bottom); lower[lower.Length - 1] = new Point2(right, SurfaceAt(right) + bottom);
                upper[0] = new Point2(left, SurfaceAt(left) + top); upper[upper.Length - 1] = new Point2(right, SurfaceAt(right) + top);
                result.Add(new PolylinePrimitive(lower.Concat(upper.Reverse()), true, StairLayers.Railing, drawOnTop: true,
                    railingMember: RailingMemberType.HorizontalRail));
            }
            return result.AsReadOnly();
        }
    }
}
