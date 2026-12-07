using System;
using System.Collections.Generic;
using System.Linq;

namespace StairDrawer.Models
{
    internal enum RouteRailingStyle { Ramp, Stair }

    // Route vertices describe the post centreline and optional finished-floor elevations.
    internal sealed class RailingRoute
    {
        private readonly double[] _stations;
        private readonly double[] _elevations;
        private readonly RailingRouteSegment[] _segments;
        private const double Tolerance = 1e-6;

        public RailingRoute(IEnumerable<Point2> vertices, IEnumerable<double> bulges = null, bool closed = false,
            IEnumerable<double> elevations = null)
        {
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            Point2[] points = vertices.ToArray();
            if (points.Length < 2)
                throw new ArgumentException("Cần ít nhất hai điểm khác nhau để vẽ lan can.");
            double[] arcs = bulges?.ToArray() ?? new double[points.Length];
            _elevations = elevations?.ToArray() ?? new double[points.Length];
            if (arcs.Length != points.Length || _elevations.Length != points.Length)
                throw new ArgumentException("Dữ liệu cung hoặc cao độ không khớp với các điểm tuyến.");
            if (points.Any(p => !NumericValidation.IsFinite(p.X) || !NumericValidation.IsFinite(p.Y))
                || arcs.Any(b => !NumericValidation.IsFinite(b)) || _elevations.Any(z => !NumericValidation.IsFinite(z)))
                throw new ArgumentException("Tọa độ, cao độ và độ cong của tuyến phải hữu hạn.");
            if (!closed && Math.Abs(arcs.Last()) > 1e-9)
                throw new ArgumentException("Điểm cuối của tuyến hở không được có cung nối tiếp.");
            if (closed && points.Length == 2 && arcs.All(b => Math.Abs(b) <= 1e-9))
                throw new ArgumentException("Tuyến kín hai điểm phải có cung cong.");

            Closed = closed;
            _segments = new RailingRouteSegment[closed ? points.Length : points.Length - 1];
            _stations = new double[_segments.Length + 1];
            for (int i = 0; i < _segments.Length; i++)
            {
                Point2 a = points[i], b = points[(i + 1) % points.Length];
                if ((b - a).Length <= Tolerance)
                    throw new ArgumentException("Tuyến có hai điểm liên tiếp trùng nhau trong mặt bằng.");
                _segments[i] = RailingRouteSegment.FromBulge(a, b, arcs[i]);
                _stations[i + 1] = _stations[i] + _segments[i].Length;
            }
            if (!NumericValidation.IsFinite(Length))
                throw new ArgumentException("Chiều dài tuyến lan can phải hữu hạn.");
            Segments = Array.AsReadOnly(_segments);
            Stations = Array.AsReadOnly(_stations);
        }

        public bool Closed { get; }
        public double Length => _stations.Last();
        public IReadOnlyList<RailingRouteSegment> Segments { get; }
        public IReadOnlyList<double> Stations { get; }

        public Point2 At(double distance)
        {
            int i = FindSegment(Math.Max(0, Math.Min(distance, Length)));
            return _segments[i].At(Fraction(i, distance));
        }

        public Point2 TangentAt(double distance)
        {
            int i = FindSegment(Math.Max(0, Math.Min(distance, Length)));
            return _segments[i].Tangent(Fraction(i, distance));
        }

        // Extrapolate the end slopes by a small amount when sampling a post beside the route boundary.
        public double FloorAt(double distance)
        {
            if (Closed) distance = ((distance % Length) + Length) % Length;
            int i = FindSegment(Math.Max(0, Math.Min(distance, Length)));
            double previous = _elevations[i];
            double next = _elevations[(i + 1) % _elevations.Length];
            return (previous - _elevations[0]) + (next - previous) * Fraction(i, distance);
        }

        public List<RailingRouteSegment> Slice(double start, double end)
        {
            if (start < 0 || end > Length || end <= start)
                throw new ArgumentOutOfRangeException(nameof(end));
            var result = new List<RailingRouteSegment>();
            for (int i = FindSegment(start); i < _segments.Length && _stations[i] < end - Tolerance; i++)
            {
                double from = Math.Max(0, Fraction(i, start)), to = Math.Min(1, Fraction(i, end));
                if ((to - from) * _segments[i].Length > Tolerance)
                    result.Add(_segments[i].Subcurve(from, to));
            }
            return result;
        }

        public IEnumerable<double> IntermediateStations(double from, double to)
        {
            int i = from < 0 ? 0 : FindSegment(Math.Min(from, Length));
            for (; i < _stations.Length && _stations[i] < to - Tolerance; i++)
                if (_stations[i] > from + Tolerance) yield return _stations[i];
        }

        private double Fraction(int i, double distance) => (distance - _stations[i]) / _segments[i].Length;

        private int FindSegment(double distance)
        {
            int i = Array.BinarySearch(_stations, distance);
            return i >= 0 ? Math.Min(i, _segments.Length - 1) : ~i - 1;
        }
    }

    internal readonly struct RailingRouteSegment
    {
        private RailingRouteSegment(Point2 start, Point2 end, Point2 center, double sweep)
        {
            Start = start; End = end; Center = center; Sweep = sweep;
        }

        public Point2 Start { get; }
        public Point2 End { get; }
        public Point2 Center { get; }
        public double Sweep { get; }
        public bool IsArc => Sweep != 0;
        public double Bulge => Math.Tan(Sweep / 4);
        public double Radius => (Start - Center).Length;
        public double Length => IsArc ? Math.Abs(Sweep) * Radius : (End - Start).Length;

        public static RailingRouteSegment Line(Point2 start, Point2 end) => new RailingRouteSegment(start, end, default(Point2), 0);

        public static RailingRouteSegment FromBulge(Point2 start, Point2 end, double bulge)
        {
            if (Math.Abs(bulge) <= 1e-9) return Line(start, end);
            Point2 chord = end - start;
            Point2 center = (start + end) * .5 + Left(chord) * ((1 / bulge - bulge) / 4);
            return new RailingRouteSegment(start, end, center, 4 * Math.Atan(bulge));
        }

        public Point2 At(double t)
        {
            if (t == 0) return Start;
            if (t == 1) return End;
            if (!IsArc) return Start + (End - Start) * t;
            return Center + Rotate(Start - Center, Sweep * t);
        }

        public Point2 Tangent(double t) => IsArc
            ? Left((At(t) - Center).Normalize()) * Math.Sign(Sweep) : (End - Start).Normalize();

        public RailingRouteSegment Subcurve(double from, double to) =>
            new RailingRouteSegment(At(from), At(to), Center, (to - from) * Sweep);

        public RailingRouteSegment Offset(double offset)
        {
            if (IsArc && Radius - Math.Sign(Sweep) * offset <= 1e-6)
                throw new ArgumentException("Bán kính cung quá nhỏ so với bề rộng tay vịn.");
            return new RailingRouteSegment(Start + Left(Tangent(0)) * offset,
                End + Left(Tangent(1)) * offset, Center, Sweep);
        }

        public RailingRouteSegment Reverse() => new RailingRouteSegment(End, Start, Center, -Sweep);

        public RailingRouteSegment WithEnd(Point2 point) =>
            new RailingRouteSegment(Start, point, Center, IsArc ? Sweep + Angle(End - Center, point - Center) : 0);

        public RailingRouteSegment WithStart(Point2 point) =>
            new RailingRouteSegment(point, End, Center, IsArc ? Sweep - Angle(Start - Center, point - Center) : 0);

        public static Point2 Left(Point2 vector) => new Point2(-vector.Y, vector.X);
        public static double Dot(Point2 a, Point2 b) => a.X * b.X + a.Y * b.Y;
        public static double Cross(Point2 a, Point2 b) => a.X * b.Y - a.Y * b.X;
        private static double Angle(Point2 a, Point2 b) => Math.Atan2(Cross(a, b), Dot(a, b));
        private static Point2 Rotate(Point2 point, double angle) =>
            new Point2(point.X * Math.Cos(angle) - point.Y * Math.Sin(angle), point.X * Math.Sin(angle) + point.Y * Math.Cos(angle));
    }
}
