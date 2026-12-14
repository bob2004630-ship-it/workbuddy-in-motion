// ============================================================================
//  WorkBuddy In Motion  ·  默契伙伴 · Better Together
//  A native WPF (C# 5.0) cinematic launcher for the WorkBuddy desktop client.
//
//  Build:  powershell -ExecutionPolicy Bypass -File build.ps1
//  Run  :  WorkBuddyLauncher.exe             (play then start WorkBuddy)
//          WorkBuddyLauncher.exe --preview   (play only, never touch target)
//          WorkBuddyLauncher.exe --capture   (offscreen PNG frames, no window)
//
//  Art direction: Apple-like soft paper white canvas, brand teal-green system,
//  modern rounded sans typography (Microsoft YaHei UI / Segoe UI),
//  four acts: 初见 · 并肩 · 行动 · 就绪.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using IOPath = System.IO.Path;
using System.Windows.Threading;

namespace WorkBuddy.InMotion
{
    // ------------------------------------------------------------------ options
    internal sealed class Opts
    {
        public bool Preview;
        public bool Loop;
        public bool Skip;
        public bool ReducedMotion;
        public bool Debug;
        public bool Capture;
        public string Target;
        public string CaptureDir;

        public static Opts Parse(string[] args)
        {
            Opts o = new Opts();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == null) continue;
                string low = a.ToLowerInvariant();
                if (low == "--preview") o.Preview = true;
                else if (low == "--loop") o.Loop = true;
                else if (low == "--skip") o.Skip = true;
                else if (low == "--reduced-motion") o.ReducedMotion = true;
                else if (low == "--debug") o.Debug = true;
                else if (low == "--capture") { o.Capture = true; o.Preview = true; }
                else if (low == "--target")
                {
                    if (i + 1 < args.Length) { o.Target = args[i + 1].Trim('"'); i++; }
                }
                else if (low == "--capture-dir")
                {
                    if (i + 1 < args.Length) { o.CaptureDir = args[i + 1].Trim('"'); i++; }
                }
                else if (a.StartsWith("--target=", StringComparison.OrdinalIgnoreCase))
                {
                    o.Target = a.Substring(9).Trim('"');
                }
            }
            if (o.ReducedMotion) o.ReducedMotion = true;
            return o;
        }
    }

    // ------------------------------------------------------------------ palette
    internal static class Pal
    {
        // 所有颜色都在 Texts.Palette 里改
        public const string Ink = Palette.Ink;
        public const string Muted = Palette.Muted;
        public const string Faint = Palette.Faint;
        public const string Teal = Palette.Teal;
        public const string Emerald = Palette.Emerald;
        public const string Leaf = Palette.Leaf;
        public const string Mint = Palette.Mint;
        public const string PaperEdge = Palette.PaperEdge;

        public static Color C(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        public static SolidColorBrush SB(string hex, double opacity)
        {
            SolidColorBrush b = new SolidColorBrush(C(hex));
            b.Opacity = opacity;
            b.Freeze();
            return b;
        }

        public static RadialGradientBrush Paper()
        {
            RadialGradientBrush b = new RadialGradientBrush();
            b.Center = new Point(0.5, 0.46);
            b.GradientOrigin = new Point(0.5, 0.46);
            b.RadiusX = 0.82;
            b.RadiusY = 0.88;
            b.GradientStops.Add(new GradientStop(C(Palette.PaperCenter), 0.00));
            b.GradientStops.Add(new GradientStop(C(Palette.PaperMid), 0.52));
            b.GradientStops.Add(new GradientStop(C(PaperEdge), 1.00));
            b.Freeze();
            return b;
        }

        public static RadialGradientBrush Halo()
        {
            RadialGradientBrush b = new RadialGradientBrush();
            b.Center = new Point(0.5, 0.5);
            b.GradientOrigin = new Point(0.5, 0.5);
            b.RadiusX = 0.5;
            b.RadiusY = 0.5;
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x2E, 0x0B, 0xC4, 0xAA), 0.00));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x16, 0x00, 0xC5, 0x8E), 0.42));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x06, 0x80, 0xD7, 0x6D), 0.68));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x80, 0xD7, 0x6D), 1.00));
            b.Freeze();
            return b;
        }
    }

    // --------------------------------------------------------------------- math
    internal static class Fx
    {
        public static double Clamp01(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }

        public static double Range(double t, double a, double b)
        {
            if (b <= a) return t >= b ? 1.0 : 0.0;
            return Clamp01((t - a) / (b - a));
        }

        public static double Smooth(double p)
        {
            p = Clamp01(p);
            return p * p * (3.0 - 2.0 * p);
        }

        public static double OutCubic(double p)
        {
            p = Clamp01(p);
            double q = 1.0 - p;
            return 1.0 - q * q * q;
        }

        public static double InCubic(double p)
        {
            p = Clamp01(p);
            return p * p * p;
        }

        public static double InOutSine(double p)
        {
            p = Clamp01(p);
            return -(Math.Cos(Math.PI * p) - 1.0) * 0.5;
        }

        public static double Mix(double a, double b, double p)
        {
            return a + (b - a) * p;
        }
    }

    // --------------------------------------------------------------- geometry
    internal static class Geo
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // Catmull-Rom -> cubic bezier StreamGeometry (frozen), zero per-frame cost.
        public static StreamGeometry Spline(Point[] pts, bool closed)
        {
            StreamGeometry sg = new StreamGeometry();
            if (pts == null || pts.Length < 2) { sg.Freeze(); return sg; }
            using (StreamGeometryContext ctx = sg.Open())
            {
                ctx.BeginFigure(pts[0], false, closed);
                int n = pts.Length;
                int last = closed ? n : n - 1;
                for (int i = 0; i < last; i++)
                {
                    Point p0 = pts[closed ? (i - 1 + n) % n : Math.Max(0, i - 1)];
                    Point p1 = pts[i];
                    Point p2 = pts[(i + 1) % n];
                    Point p3 = pts[closed ? (i + 2) % n : Math.Min(n - 1, i + 2)];
                    Point c1 = new Point(p1.X + (p2.X - p0.X) / 6.0, p1.Y + (p2.Y - p0.Y) / 6.0);
                    Point c2 = new Point(p2.X - (p3.X - p1.X) / 6.0, p2.Y - (p3.Y - p1.Y) / 6.0);
                    ctx.BezierTo(c1, c2, p2, true, false);
                }
            }
            sg.Freeze();
            return sg;
        }

        public static StreamGeometry RoundRect(double w, double h, double r)
        {
            StreamGeometry sg = new StreamGeometry();
            using (StreamGeometryContext ctx = sg.Open())
            {
                ctx.BeginFigure(new Point(r, 0), true, true);
                ctx.LineTo(new Point(w - r, 0), true, false);
                ctx.ArcTo(new Point(w, r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(w, h - r), true, false);
                ctx.ArcTo(new Point(w - r, h), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(r, h), true, false);
                ctx.ArcTo(new Point(0, h - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(0, r), true, false);
                ctx.ArcTo(new Point(r, 0), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            }
            sg.Freeze();
            return sg;
        }

        // Sheet of paper with a clipped (folded) top-right corner - one figure only,
        // so StrokeDashOffset reveals it as a single continuous pen movement.
        public static StreamGeometry Sheet()
        {
            double x0 = 16, y0 = 10, x1 = 48, y1 = 54, r = 2.2, fold = 13;
            StreamGeometry sg = new StreamGeometry();
            using (StreamGeometryContext ctx = sg.Open())
            {
                ctx.BeginFigure(new Point(x0 + r, y0), false, true);
                ctx.LineTo(new Point(x1 - fold, y0), true, false);
                ctx.LineTo(new Point(x1, y0 + fold), true, false);
                ctx.LineTo(new Point(x1, y1 - r), true, false);
                ctx.ArcTo(new Point(x1 - r, y1), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(x0 + r, y1), true, false);
                ctx.ArcTo(new Point(x0, y1 - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(x0, y0 + r), true, false);
                ctx.ArcTo(new Point(x0 + r, y0), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            }
            sg.Freeze();
            return sg;
        }

        public static StreamGeometry Axis()
        {
            StreamGeometry sg = new StreamGeometry();
            using (StreamGeometryContext ctx = sg.Open())
            {
                ctx.BeginFigure(new Point(16, 10), false, false);
                ctx.LineTo(new Point(16, 52), true, false);
                ctx.ArcTo(new Point(19, 55), new Size(3, 3), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(48, 55), true, false);
            }
            sg.Freeze();
            return sg;
        }

        public static StreamGeometry Check()
        {
            // two crisp strokes, not a spline: a spline end-tangent turns the
            // long arm into a hook at this size
            StreamGeometry sg = new StreamGeometry();
            using (StreamGeometryContext ctx = sg.Open())
            {
                ctx.BeginFigure(new Point(17, 35), false, false);
                ctx.LineTo(new Point(28, 46), true, false);
                ctx.LineTo(new Point(50, 19), true, false);
            }
            sg.Freeze();
            return sg;
        }

        // Cat face line-art for Act I: derived from the official WorkBuddy ear
        // angles (the mark is tilted -30 deg, ears are sharp rounded cones).
        public static StreamGeometry Face()
        {
            Point[] p = new Point[]
            {
                new Point(60, 101),
                new Point(74, 98), new Point(86, 90), new Point(95, 79), new Point(99, 66),
                new Point(97, 52), new Point(105, 13),
                new Point(76, 40), new Point(66, 38), new Point(60, 37), new Point(54, 38),
                new Point(44, 40), new Point(15, 13),
                new Point(23, 52), new Point(21, 66), new Point(25, 79), new Point(34, 90),
                new Point(46, 98)
            };
            return Spline(p, true);
        }

        public static StreamGeometry Thread()
        {
            Point[] p = new Point[]
            {
                new Point(330, 336), new Point(392, 358), new Point(456, 365),
                new Point(520, 366), new Point(584, 365), new Point(648, 358),
                new Point(710, 336)
            };
            return Spline(p, false);
        }

        // Flatten every figure of a geometry into polylines (one entry per figure).
        // Handles every PathSegment type, so arc/bezier based icons measure exactly.
        public static List<Point[]> Flatten(Geometry g)
        {
            List<Point[]> res = new List<Point[]>();
            PathGeometry pg = PathGeometry.CreateFromGeometry(g);
            if (pg == null) return res;
            foreach (PathFigure fig in pg.Figures)
            {
                List<Point> acc = new List<Point>(96);
                Point cur = fig.StartPoint;
                acc.Add(cur);
                foreach (PathSegment seg in fig.Segments) cur = Emit(acc, seg, cur);
                res.Add(acc.ToArray());
            }
            return res;
        }

        private static Point Emit(List<Point> acc, PathSegment seg, Point cur)
        {
            LineSegment ls = seg as LineSegment;
            if (ls != null) { acc.Add(ls.Point); return ls.Point; }

            PolyLineSegment pls = seg as PolyLineSegment;
            if (pls != null)
            {
                for (int i = 0; i < pls.Points.Count; i++) acc.Add(pls.Points[i]);
                return pls.Points.Count > 0 ? pls.Points[pls.Points.Count - 1] : cur;
            }

            BezierSegment bs = seg as BezierSegment;
            if (bs != null) { SampleCubic(acc, cur, bs.Point1, bs.Point2, bs.Point3, 20); return bs.Point3; }

            PolyBezierSegment pbs = seg as PolyBezierSegment;
            if (pbs != null)
            {
                Point c = cur;
                for (int i = 0; i + 2 < pbs.Points.Count; i += 3)
                {
                    SampleCubic(acc, c, pbs.Points[i], pbs.Points[i + 1], pbs.Points[i + 2], 20);
                    c = pbs.Points[i + 2];
                }
                return c;
            }

            QuadraticBezierSegment qs = seg as QuadraticBezierSegment;
            if (qs != null) { SampleQuad(acc, cur, qs.Point1, qs.Point2, 16); return qs.Point2; }

            PolyQuadraticBezierSegment pqs = seg as PolyQuadraticBezierSegment;
            if (pqs != null)
            {
                Point c = cur;
                for (int i = 0; i + 1 < pqs.Points.Count; i += 2)
                {
                    SampleQuad(acc, c, pqs.Points[i], pqs.Points[i + 1], 16);
                    c = pqs.Points[i + 1];
                }
                return c;
            }

            ArcSegment ars = seg as ArcSegment;
            if (ars != null)
            {
                // small decorative radii: chord subdivision is accurate enough here
                for (int i = 1; i <= 8; i++)
                {
                    double u = (double)i / 8.0;
                    acc.Add(new Point(cur.X + (ars.Point.X - cur.X) * u,
                                      cur.Y + (ars.Point.Y - cur.Y) * u));
                }
                return ars.Point;
            }

            return cur;
        }

        private static void SampleCubic(List<Point> acc, Point p0, Point c1, Point c2, Point p3, int n)
        {
            for (int i = 1; i <= n; i++)
            {
                double t = (double)i / (double)n;
                double mt = 1.0 - t;
                double a = mt * mt * mt, b = 3.0 * mt * mt * t, c = 3.0 * mt * t * t, d = t * t * t;
                acc.Add(new Point(a * p0.X + b * c1.X + c * c2.X + d * p3.X,
                                  a * p0.Y + b * c1.Y + c * c2.Y + d * p3.Y));
            }
        }

        private static void SampleQuad(List<Point> acc, Point p0, Point c1, Point p2, int n)
        {
            for (int i = 1; i <= n; i++)
            {
                double t = (double)i / (double)n;
                double mt = 1.0 - t;
                double a = mt * mt, b = 2.0 * mt * t, c = t * t;
                acc.Add(new Point(a * p0.X + b * c1.X + c * p2.X,
                                  a * p0.Y + b * c1.Y + c * p2.Y));
            }
        }

        public static double Length(Geometry g)
        {
            double total = 0.0;
            List<Point[]> figs = Flatten(g);
            foreach (Point[] pts in figs)
            {
                for (int i = 1; i < pts.Length; i++)
                {
                    double dx = pts[i].X - pts[i - 1].X;
                    double dy = pts[i].Y - pts[i - 1].Y;
                    total += Math.Sqrt(dx * dx + dy * dy);
                }
            }
            return total;
        }
    }

    // Arc-length track over a static geometry: constant memory, no alloc per call.
    internal sealed class Track
    {
        public Point[] Pts;
        public double[] Cum;
        public double Length;

        public Track(Geometry g) : this(g, 1.0, 0.0, 0.0) { }

        public Track(Geometry g, double scale, double ox, double oy)
        {
            List<Point> all = new List<Point>(256);
            List<Point[]> figs = Geo.Flatten(g);
            for (int f = 0; f < figs.Count; f++)
            {
                Point[] pts = figs[f];
                for (int i = 0; i < pts.Length; i++)
                    all.Add(new Point(pts[i].X * scale + ox, pts[i].Y * scale + oy));
            }
            Pts = all.ToArray();
            Cum = new double[Pts.Length];
            double acc = 0.0;
            for (int i = 1; i < Pts.Length; i++)
            {
                double dx = Pts[i].X - Pts[i - 1].X;
                double dy = Pts[i].Y - Pts[i - 1].Y;
                acc += Math.Sqrt(dx * dx + dy * dy);
                Cum[i] = acc;
            }
            Length = acc;
        }

        public Point At(double frac)
        {
            if (Pts.Length == 0) return new Point(0, 0);
            if (Pts.Length == 1) return Pts[0];
            if (frac <= 0.0) return Pts[0];
            if (frac >= 1.0) return Pts[Pts.Length - 1];
            double d = frac * Length;
            int lo = 0, hi = Cum.Length - 1;
            while (lo < hi - 1)
            {
                int mid = (lo + hi) >> 1;
                if (Cum[mid] <= d) lo = mid; else hi = mid;
            }
            double segLen = Cum[hi] - Cum[lo];
            double u = segLen > 1e-9 ? (d - Cum[lo]) / segLen : 0.0;
            return new Point(Pts[lo].X + (Pts[hi].X - Pts[lo].X) * u,
                             Pts[lo].Y + (Pts[hi].Y - Pts[lo].Y) * u);
        }

        public static Point[] Uniform(Geometry g, int n)
        {
            Track t = new Track(g);
            Point[] res = new Point[n];
            for (int i = 0; i < n; i++)
            {
                double f = n == 1 ? 0.5 : (double)i / (double)(n - 1);
                res[i] = t.At(f);
            }
            return res;
        }
    }

    // A gradient whose colours drift slowly sideways (breathing brands, not RGB).
    internal sealed class Flow
    {
        public readonly LinearGradientBrush Brush;
        public readonly TranslateTransform Shift;
        private readonly double _amp;
        private readonly double _speed;
        private readonly double _phase;

        public Flow(Color a, Color b, Color c, double amp, double speed, double phase)
            : this(a, b, c, amp, speed, phase, false) { }

        public Flow(Color a, Color b, Color c, double amp, double speed, double phase, bool vertical)
        {
            Brush = new LinearGradientBrush();
            Brush.StartPoint = new Point(0, 0);
            Brush.EndPoint = vertical ? new Point(0, 1) : new Point(1, 0);
            Brush.GradientStops.Add(new GradientStop(a, 0.00));
            Brush.GradientStops.Add(new GradientStop(b, 0.52));
            Brush.GradientStops.Add(new GradientStop(c, 1.00));
            Shift = new TranslateTransform(0, 0);
            Brush.RelativeTransform = Shift;
            _amp = amp; _speed = speed; _phase = phase;
        }

        public void Tick(double t)
        {
            double v = _amp * Math.Sin(t * _speed + _phase);
            if (Brush.EndPoint.X == 0 && Brush.EndPoint.Y == 1) Shift.Y = v; else Shift.X = v;
        }
    }

    // ------------------------------------------------------------------- scene
    internal sealed class Scene
    {
        public const double W = 1040.0;
        public const double H = 640.0;
        public const double IconScale = 1.30;
        public const double IconY = 252.0;
        public const double LogoCY = 262.0;
        public const double LogoScale = 2.34;

        public Grid Root;
        public Canvas Stage;

        private Opts _o;
        private Canvas _act1, _act2, _act3, _act4;
        private Canvas _motifCanvas;
        private Canvas _stageInner;

        // act I
        private Path[] _faceLayers = new Path[3];
        private Canvas _faceEyes;
        private ScaleTransform _faceEyeScale;
        private TextBlock _hey;
        private TextBlock _heySub;
        private TranslateTransform _act1Shift = new TranslateTransform();
        private ScaleTransform _act1Scale = new ScaleTransform(1, 1);
        private double _faceDash;

        // act II
        private TextBlock _greeting;
        private TextBlock _companion;
        private Path _breathCurve;
        private double _breathDash;
        private TranslateTransform _act2Shift = new TranslateTransform();
        private ScaleTransform _act2Scale = new ScaleTransform(1, 1);

        // act III
        private Path _thread;
        private Path _doc;
        private Path _axis;
        private Path _trend;
        private Canvas _chartDots;
        private Path _check;
        private TextBlock _act3Caption;
        private TextBlock _act3En;
        private Canvas _iconLayer;
        private ScaleTransform _act3Scale = new ScaleTransform(1, 1);
        private TranslateTransform _act3Shift = new TranslateTransform();
        private double _threadDash, _docDash, _axisDash, _trendDash, _checkDash;

        // act IV
        private Canvas _logoLayer;
        private Canvas _tileClipHost;
        private Path _tile;
        private Path _cat;
        private Canvas _catEyes;
        private ScaleTransform _catEyeScale;
        private Ellipse _halo;
        private TextBlock _brand;
        private TextBlock _brandEn;
        private ScaleTransform _logoScale = new ScaleTransform(1, 1);
        private TranslateTransform _logoShift = new TranslateTransform();
        private Flow _tileFlow;

        // particles
        internal sealed class Mote
        {
            public Ellipse Dot;
            public TranslateTransform Move;
            public ScaleTransform Size;
            public Track Track;
            public double Lag, Dx, Dy, Bend, Delay;
            public Point Start, End;
            public double Half;
            public int Kind;   // 0 = pen dust, 1 = gather
        }

        private List<Mote> _dust = new List<Mote>();
        private List<Mote> _gather = new List<Mote>();

        private Point[] _catOutline;
        private Point[] _gatherStarts;

        // ------------------------------------------------------------ build
        public Scene(Opts o, string greeting, string companion)
        {
            _o = o;

            Root = new Grid();
            Root.Background = Pal.Paper();
            Root.ClipToBounds = true;

            Stage = new Canvas();
            Stage.Width = W;
            Stage.Height = H;
            Viewbox vb = new Viewbox();
            vb.Stretch = Stretch.Uniform;
            vb.Child = Stage;
            vb.HorizontalAlignment = HorizontalAlignment.Center;
            vb.VerticalAlignment = VerticalAlignment.Center;
            Root.Children.Add(vb);

            _stageInner = new Canvas();
            _stageInner.Width = W;
            _stageInner.Height = H;
            Stage.Children.Add(_stageInner);

            // ---------------- layer order (back to front) ----------------
            _act4 = MakeAct();
            _act3 = MakeAct();
            _act2 = MakeAct();
            _act1 = MakeAct();
            _motifCanvas = new Canvas();
            _motifCanvas.Width = W;
            _motifCanvas.Height = H;
            _motifCanvas.IsHitTestVisible = false;

            _stageInner.Children.Add(_act4);
            _stageInner.Children.Add(_act3);
            _stageInner.Children.Add(_act2);
            _stageInner.Children.Add(_act1);
            _stageInner.Children.Add(_motifCanvas);

            _act1.RenderTransformOrigin = new Point(0.5, 0.55);
            _act2.RenderTransformOrigin = new Point(0.5, 0.55);
            _act3.RenderTransformOrigin = new Point(0.5, 0.60);
            TransformGroup g1 = new TransformGroup();
            g1.Children.Add(_act1Scale); g1.Children.Add(_act1Shift);
            _act1.RenderTransform = g1;
            TransformGroup g2 = new TransformGroup();
            g2.Children.Add(_act2Scale); g2.Children.Add(_act2Shift);
            _act2.RenderTransform = g2;
            TransformGroup g3 = new TransformGroup();
            g3.Children.Add(_act3Scale); g3.Children.Add(_act3Shift);
            _act3.RenderTransform = g3;

            BuildAct1();
            BuildAct2(greeting, companion);
            BuildAct3();
            BuildAct4();

            // ---------------- particles ----------------
            _catOutline = TracedCatOutline(56);
            _gatherStarts = BuildGatherStarts(55);
            BuildDust();
            BuildGather();

            Update(0.0);
        }

        private Canvas MakeAct()
        {
            Canvas c = new Canvas();
            c.Width = W;
            c.Height = H;
            return c;
        }

        private static TextBlock Text(string s, FontFamily family, double size, FontWeight weight,
                                      Brush fg, double opacity, bool spaced)
        {
            TextBlock tb = new TextBlock();
            tb.Text = spaced ? Spaced(s) : s;
            tb.FontFamily = family;
            tb.FontSize = size;
            tb.FontWeight = weight;
            tb.Foreground = fg;
            tb.Opacity = opacity;
            tb.TextAlignment = TextAlignment.Center;
            tb.Width = W;
            tb.IsHitTestVisible = false;
            TextOptions.SetTextFormattingMode(tb, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(tb, TextRenderingMode.Grayscale);
            return tb;
        }

        private static string Spaced(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length * 2);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == ' ')
                {
                    sb.Append('\u2002');
                    continue;
                }
                if (i > 0 && s[i - 1] != ' ')
                    sb.Append('\u2009');
                sb.Append(c);
            }
            return sb.ToString();
        }

        private static void Cache(UIElement e)
        {
            BitmapCache bc = new BitmapCache(2.0);
            e.CacheMode = bc;
            RenderOptions.SetBitmapScalingMode(e, BitmapScalingMode.HighQuality);
        }

        // WPF dashes are expressed in multiples of the stroke thickness. A dash that
        // ends exactly on the path start leaves a visible round-cap dot, so the dash
        // runs 0.5% longer than the path and the offset starts just past it.
        private static DoubleCollection DashUnits(double dU)
        {
            return new DoubleCollection { dU * 1.005, dU * 1.25 };
        }

        private static double DashPhase(double dU, double progress)
        {
            return dU * 1.005 * (1.0 - progress) + dU * 0.005;
        }

        private Path Stroke(Geometry g, double thickness, Brush brush)
        {
            Path p = new Path();
            p.Data = g;
            p.Stroke = brush;
            p.StrokeThickness = thickness;
            p.StrokeStartLineCap = PenLineCap.Round;
            p.StrokeEndLineCap = PenLineCap.Round;
            p.StrokeLineJoin = PenLineJoin.Round;
            p.IsHitTestVisible = false;
            return p;
        }

        private void BuildAct1()
        {
            StreamGeometry face = Geo.Face();
            _faceDash = Math.Max(1.0, Geo.Length(face));

            double sc = 1.62, ox = W * 0.5 - 60.0 * sc, oy = 158.0 - 13.0 * sc;
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(sc, sc));
            tg.Children.Add(new TranslateTransform(ox, oy));

            double[] th = new double[] { 9.0, 4.6, 2.2 };
            double[] op = new double[] { 0.13, 0.34, 1.0 };
            for (int i = 0; i < 3; i++)
            {
                Path p = Stroke(face, th[i], Pal.SB(i == 2 ? Pal.Teal : Pal.Emerald, op[i]));
                p.RenderTransform = tg;
                p.StrokeDashArray = DashUnits(_faceDash / th[i]);
                p.StrokeDashOffset = DashPhase(_faceDash / th[i], 0.0);
                _faceLayers[i] = p;
                _act1.Children.Add(p);
            }

            _faceEyes = new Canvas();
            _faceEyes.Width = 160;
            _faceEyes.Height = 110;
            _faceEyeScale = new ScaleTransform(1, 1);
            _faceEyeScale.CenterX = 70;
            _faceEyeScale.CenterY = 64;
            _faceEyes.RenderTransform = _faceEyeScale;

            Ellipse e1 = new Ellipse();
            e1.Width = 12.0; e1.Height = 7.8;
            e1.Fill = Pal.SB(Pal.Teal, 1.0);
            Canvas.SetLeft(e1, 47 - 6.0); Canvas.SetTop(e1, 64 - 3.9);
            Ellipse e2 = new Ellipse();
            e2.Width = 12.0; e2.Height = 7.8;
            e2.Fill = Pal.SB(Pal.Teal, 1.0);
            Canvas.SetLeft(e2, 73 - 6.0); Canvas.SetTop(e2, 64 - 3.9);
            _faceEyes.Children.Add(e1);
            _faceEyes.Children.Add(e2);

            TransformGroup eg = new TransformGroup();
            eg.Children.Add(_faceEyeScale);
            eg.Children.Add(new ScaleTransform(sc, sc));
            eg.Children.Add(new TranslateTransform(ox, oy));
            _faceEyes.RenderTransform = eg;
            _faceEyes.Opacity = 0.0;
            _act1.Children.Add(_faceEyes);

            Flow f = new Flow(Pal.C(Pal.Teal), Pal.C(Pal.Emerald), Pal.C(Pal.Leaf), 0.055, 0.62, 0.4);
            _heyFlow = f;
            _hey = Text(string.Format(Texts.HeyFormat, Texts.OwnerNameLatin),
                        Fonts.En, 46, FontWeights.SemiBold, f.Brush, 0.0, false);
            Canvas.SetTop(_hey, 348);
            _act1.Children.Add(_hey);

            _heySub = Text(Texts.Act1Subtitle, Fonts.Cn,
                           17.5, FontWeights.Normal, Pal.SB(Pal.Muted, 1.0), 0.0, false);
            Canvas.SetTop(_heySub, 414);
            Cache(_heySub);
            _act1.Children.Add(_heySub);
        }

        private Flow _heyFlow;

        private void BuildAct2(string greeting, string companion)
        {
            Flow f = new Flow(Pal.C(Pal.Teal), Pal.C(Pal.Emerald), Pal.C(Pal.Leaf), 0.06, 0.52, 1.7);
            _act2Flow = f;
            _greeting = Text(greeting, Fonts.Cn,
                             37, FontWeights.Normal, f.Brush, 0.0, false);
            Canvas.SetTop(_greeting, 262);
            _act2.Children.Add(_greeting);

            _companion = Text(companion, Fonts.Cn,
                              18, FontWeights.Normal, Pal.SB(Pal.Muted, 1.0), 0.0, false);
            Canvas.SetTop(_companion, 320);
            Cache(_companion);
            _act2.Children.Add(_companion);

            StreamGeometry curve = Geo.Spline(new Point[]
            {
                new Point(W * 0.5 - 190, 402), new Point(W * 0.5 - 120, 418),
                new Point(W * 0.5 - 40, 424), new Point(W * 0.5 + 40, 424),
                new Point(W * 0.5 + 120, 418), new Point(W * 0.5 + 190, 402)
            }, false);
            _breathDash = Math.Max(1.0, Geo.Length(curve));

            Path glow = Stroke(curve, 9.0, Pal.SB(Pal.Emerald, 0.10));
            _act2.Children.Add(glow);
            _breathGlow = glow;

            _breathCurve = Stroke(curve, 1.9, Pal.SB(Pal.Teal, 0.75));
            _breathCurve.StrokeDashArray = DashUnits(_breathDash / 1.7);
            _breathCurve.StrokeDashOffset = DashPhase(_breathDash / 1.7, 0.0);
            _act2.Children.Add(_breathCurve);

            Path head = new Path();
            head.Data = new EllipseGeometry(new Point(W * 0.5, 424), 2.6, 2.6);
            head.Fill = Pal.SB(Pal.Teal, 0.9);
            head.Opacity = 0.0;
            _breathDot = head;
            _act2.Children.Add(head);
        }

        private Flow _act2Flow;
        private Path _breathGlow, _breathDot;

        private void BuildAct3()
        {
            _iconLayer = new Canvas();
            _iconLayer.Width = W;
            _iconLayer.Height = H;
            _act3.Children.Add(_iconLayer);

            StreamGeometry thread = Geo.Thread();
            _threadDash = Math.Max(1.0, Geo.Length(thread));
            Path tGlow = Stroke(thread, 7.0, Pal.SB(Pal.Leaf, 0.10));
            tGlow.StrokeDashArray = DashUnits(_threadDash / 7.0);
            tGlow.StrokeDashOffset = DashPhase(_threadDash / 7.0, 0.0);
            _iconLayer.Children.Add(tGlow);
            _threadGlow = tGlow;

            _thread = Stroke(thread, 1.7, Pal.SB(Pal.Teal, 0.30));
            _thread.StrokeDashArray = DashUnits(_threadDash / 1.7);
            _thread.StrokeDashOffset = DashPhase(_threadDash / 1.7, 0.0);
            _iconLayer.Children.Add(_thread);

            double[] cx = new double[] { 390, 520, 650 };
            double sc = IconScale;

            // document
            StreamGeometry docG = Geo.Sheet();
            _docDash = Math.Max(1.0, Geo.Length(docG));
            _doc = MakeIcon(docG, cx[0], sc, 2.6, 1.0);
            _doc.StrokeDashArray = DashUnits(_docDash / 2.6);
            _doc.StrokeDashOffset = DashPhase(_docDash / 2.6, 0.0);
            _iconLayer.Children.Add(_doc);

            // chart axis + trend
            StreamGeometry axG = Geo.Axis();
            _axisDash = Math.Max(1.0, Geo.Length(axG));
            _axis = MakeIcon(axG, cx[1], sc, 2.4, 0.85);
            _axis.StrokeDashArray = DashUnits(_axisDash / 2.4);
            _axis.StrokeDashOffset = DashPhase(_axisDash / 2.4, 0.0);
            _iconLayer.Children.Add(_axis);

            StreamGeometry trG = Geo.Spline(new Point[]
            {
                new Point(19, 45), new Point(25, 39), new Point(31, 42),
                new Point(38, 30), new Point(45, 33), new Point(51, 21)
            }, false);
            _trendDash = Math.Max(1.0, Geo.Length(trG));
            _trend = MakeIcon(trG, cx[1], sc, 2.4, 1.0);
            _trend.StrokeDashArray = DashUnits(_trendDash / 2.4);
            _trend.StrokeDashOffset = DashPhase(_trendDash / 2.4, 0.0);
            _iconLayer.Children.Add(_trend);

            _chartDots = new Canvas();
            _chartDots.Width = W;
            _chartDots.Height = H;
            _chartDots.Opacity = 0.0;
            double[] dotX = new double[] { 25, 38, 51 };
            double[] dotY = new double[] { 39, 30, 21 };
            for (int i = 0; i < 3; i++)
            {
                Ellipse d = new Ellipse();
                d.Width = 5.2; d.Height = 5.2;
                d.Fill = Pal.SB(Pal.Emerald, 0.95);
                Canvas.SetLeft(d, cx[1] + (dotX[i] - 32) * sc - 2.6);
                Canvas.SetTop(d, IconY + dotY[i] * sc - 2.6);
                _chartDots.Children.Add(d);
            }
            _act3.Children.Add(_chartDots);

            StreamGeometry ckG = Geo.Check();
            _checkDash = Math.Max(1.0, Geo.Length(ckG));
            _check = MakeIcon(ckG, cx[2], sc, 2.8, 1.0);
            _check.StrokeDashArray = DashUnits(_checkDash / 2.8);
            _check.StrokeDashOffset = DashPhase(_checkDash / 2.8, 0.0);
            _iconLayer.Children.Add(_check);

            Flow f = new Flow(Pal.C(Pal.Teal), Pal.C(Pal.Emerald), Pal.C(Pal.Leaf), 0.055, 0.46, 2.4);
            _act3Flow = f;
            _act3Caption = Text(Texts.Act3Caption, Fonts.Cn,
                               29, FontWeights.Normal, f.Brush, 0.0, false);
            Canvas.SetTop(_act3Caption, 404);
            _act3.Children.Add(_act3Caption);

            _act3En = Text(Texts.Act3CaptionEn, Fonts.En, 12.5, FontWeights.Normal,
                           Pal.SB(Pal.Faint, 1.0), 0.0, true);
            Canvas.SetTop(_act3En, 452);
            Cache(_act3En);
            _act3.Children.Add(_act3En);
        }

        private Flow _act3Flow;
        private Path _threadGlow;

        private Path MakeIcon(Geometry g, double cx, double sc, double thickness, double opacity)
        {
            Path p = Stroke(g, thickness, Pal.SB(Pal.Teal, opacity));
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(sc, sc));
            tg.Children.Add(new TranslateTransform(cx - 32.0 * sc, IconY));
            p.RenderTransform = tg;
            return p;
        }

        private void BuildAct4()
        {
            _halo = new Ellipse();
            _halo.Width = 430; _halo.Height = 430;
            _halo.Fill = Pal.Halo();
            _halo.Opacity = 0.0;
            Canvas.SetLeft(_halo, W * 0.5 - 215);
            Canvas.SetTop(_halo, LogoCY - 215);
            _act4.Children.Add(_halo);

            _tileClipHost = new Canvas();
            _tileClipHost.Width = 400;
            _tileClipHost.Height = 400;
            RectangleGeometry clip = new RectangleGeometry(new Rect(0, 0, 64, 64), 13.81, 13.81);
            clip.Freeze();
            _tileClipHost.Clip = clip;

            _tileFlow = new Flow(Pal.C(Palette.LogoTop), Pal.C(Palette.LogoMid),
                                 Pal.C(Palette.LogoBottom), 0.09, 0.38, 0.0, true);
            _tile = new Path();
            _tile.Data = Geo.RoundRect(64.0003, 64, 13.8106);
            _tile.Fill = _tileFlow.Brush;
            _tileClipHost.Children.Add(_tile);

            _cat = new Path();
            _cat.Data = StreamGeometry.Parse(CatPathData);
            _cat.Fill = Brushes.White;
            _tileClipHost.Children.Add(_cat);

            _catEyes = new Canvas();
            _catEyes.Width = 64;
            _catEyes.Height = 64;
            _catEyeScale = new ScaleTransform(1, 1);
            _catEyeScale.CenterX = 44;
            _catEyeScale.CenterY = 48;
            _catEyes.RenderTransform = _catEyeScale;
            Path eyes = new Path();
            eyes.Data = StreamGeometry.Parse(EyePathData);
            eyes.Fill = Brushes.White;
            _catEyes.Children.Add(eyes);
            _tileClipHost.Children.Add(_catEyes);

            _logoLayer = new Canvas();
            _logoLayer.Width = W;
            _logoLayer.Height = H;
            _logoLayer.Opacity = 0.0;

            // 64x64 official mark space -> stage. Breathing scale pivots on the
            // tile centre inside the 64-space, then the whole thing is fitted.
            Canvas inner = new Canvas();
            inner.Width = 64;
            inner.Height = 64;
            inner.Children.Add(_tileClipHost);
            _logoScale.CenterX = 32;
            _logoScale.CenterY = 32;
            TransformGroup fit = new TransformGroup();
            fit.Children.Add(_logoScale);
            fit.Children.Add(new ScaleTransform(LogoScale, LogoScale, 32, 32));
            fit.Children.Add(new TranslateTransform(W * 0.5 - 32.0, LogoCY - 32.0));
            fit.Children.Add(_logoShift);
            inner.RenderTransform = fit;
            _logoLayer.Children.Add(inner);
            _act4.Children.Add(_logoLayer);

            Flow f = new Flow(Pal.C(Pal.Teal), Pal.C(Pal.Emerald), Pal.C(Pal.Leaf), 0.05, 0.40, 3.1);
            _act4Flow = f;
            _brand = Text(Texts.Act4Brand, Fonts.Cn,
                          30, FontWeights.Normal, f.Brush, 0.0, false);
            Canvas.SetTop(_brand, 372);
            _act4.Children.Add(_brand);

            _brandEn = Text(Texts.Act4BrandEn, Fonts.En, 13, FontWeights.Normal,
                            Pal.SB(Pal.Muted, 0.85), 0.0, true);
            Canvas.SetTop(_brandEn, 424);
            Cache(_brandEn);
            _act4.Children.Add(_brandEn);
        }

        private Flow _act4Flow;

        // ---------------------------------------------------------- particles
        private static readonly string[] MotePalette = new string[]
        {
            Pal.Teal, Pal.Emerald, Pal.Leaf, "#5FD3B4", "#A8E39B", Pal.Mint
        };

        private Mote NewMote(double size, string hex, double opacity)
        {
            Mote m = new Mote();
            m.Dot = new Ellipse();
            m.Half = size * 0.5;
            m.Dot.Width = size;
            m.Dot.Height = size;
            m.Dot.Fill = Pal.SB(hex, opacity);
            m.Dot.Opacity = 0.0;
            m.Dot.IsHitTestVisible = false;
            m.Move = new TranslateTransform(0, 0);
            m.Size = new ScaleTransform(1, 1);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(m.Size);
            tg.Children.Add(m.Move);
            m.Dot.RenderTransform = tg;
            m.Move.X = -500; m.Move.Y = -500;
            _motifCanvas.Children.Add(m.Dot);
            return m;
        }

        private static Track IconTrack(Geometry g, double cx)
        {
            return new Track(g, IconScale, cx - 32.0 * IconScale, IconY);
        }

        private void BuildDust()
        {
            Track docT = IconTrack(_doc.Data, 390);
            Track trT = IconTrack(_trend.Data, 520);
            Track ckT = IconTrack(_check.Data, 650);
            Random rnd = new Random(20261214);
            int[] counts = new int[] { 9, 8, 9 };
            Track[] tracks = new Track[] { docT, trT, ckT };
            for (int k = 0; k < 3; k++)
            {
                for (int i = 0; i < counts[k]; i++)
                {
                    Mote m = NewMote(2.6 + rnd.NextDouble() * 1.6, MotePalette[rnd.Next(MotePalette.Length)], 0.55);
                    m.Kind = 0;
                    m.Track = tracks[k];
                    m.Lag = 0.02 + rnd.NextDouble() * 0.05;
                    m.Dx = (rnd.NextDouble() - 0.5) * 9.0;
                    m.Dy = -(6.0 + rnd.NextDouble() * 12.0);
                    _dust.Add(m);
                }
            }
        }

        private Point[] BuildGatherStarts(int n)
        {
            List<Point> list = new List<Point>();
            Track docT = IconTrack(_doc.Data, 390);
            Track trT = IconTrack(_trend.Data, 520);
            Track ckT = IconTrack(_check.Data, 650);
            Track thT = new Track(_thread.Data);
            Track[] tracks = new Track[] { docT, trT, ckT, thT };
            int[] share = new int[] { 15, 12, 13, 15 };
            int idx = 0;
            for (int k = 0; k < 4; k++)
            {
                for (int i = 0; i < share[k] && idx < n; i++)
                {
                    double f = (i + 0.5) / share[k];
                    list.Add(tracks[k].At(f));
                    idx++;
                }
            }
            while (list.Count < n) list.Add(new Point(W * 0.5, 300));
            return list.ToArray();
        }

        private void BuildGather()
        {
            Random rnd = new Random(5150);
            int total = _o.ReducedMotion ? 22 : 55;
            for (int i = 0; i < total; i++)
            {
                Mote m = NewMote(3.4 + rnd.NextDouble() * 2.0, MotePalette[rnd.Next(MotePalette.Length)], 0.72);
                m.Kind = 1;
                m.Start = _gatherStarts[i % _gatherStarts.Length];
                m.End = _catOutline[i % _catOutline.Length];
                m.Delay = (i / (double)total) * 0.30 + rnd.NextDouble() * 0.08;
                m.Bend = (rnd.NextDouble() - 0.5) * 90.0;
                _gather.Add(m);
            }
        }

        // Where the 55 gathering particles come to rest: the real tile edge
        // (rounded square) plus the official cat contour inside it.
        private static Point[] TracedCatOutline(int n)
        {
            Geometry catGeo = Geometry.Parse(CatPathData);
            Geometry tileGeo = Geo.RoundRect(64.0003, 64, 13.8106);

            int edgeCount = (int)(n * 0.62);
            Point[] edge = Track.Uniform(tileGeo, edgeCount);
            Point[] inner = Track.Uniform(catGeo, 120);

            List<Point> keep = new List<Point>();
            for (int i = 0; i < inner.Length; i++)
            {
                Point p = inner[i];
                if (p.X > 3.0 && p.X < 61.0 && p.Y > 3.0 && p.Y < 61.0) keep.Add(p);
            }
            Point[] src = keep.ToArray();

            Point[] res = new Point[n];
            for (int i = 0; i < n; i++)
            {
                double qx, qy;
                if (i < edgeCount)
                {
                    qx = edge[i].X; qy = edge[i].Y;
                }
                else
                {
                    int k = (int)((double)(i - edgeCount) / (double)Math.Max(1, n - edgeCount) * src.Length) % src.Length;
                    qx = src[k].X; qy = src[k].Y;
                }
                res[i] = new Point(W * 0.5 - 32.0 + qx * LogoScale, LogoCY - 32.0 + qy * LogoScale);
            }
            return res;
        }

        // ------------------------------------------------------------- update
        public void Update(double t)
        {
            bool reduced = _o.ReducedMotion;

            // ================= ACT I · 初见 (0.05 - 1.72) =================
            double a1In = Fx.OutCubic(Fx.Range(t, 0.05, 0.40));
            double a1Out = Fx.Smooth(Fx.Range(t, 1.38, 1.72));
            _act1.Opacity = a1In * (1.0 - a1Out);
            _act1Shift.Y = 7.0 * (1.0 - a1In) - 6.0 * a1Out;
            double s1 = 0.992 + 0.008 * a1In + (reduced ? 0.0 : 0.016 * a1Out);
            _act1Scale.ScaleX = s1; _act1Scale.ScaleY = s1;

            double faceP = Fx.Smooth(Fx.Range(t, 0.12, 0.82));
            double eyeIn = Fx.OutCubic(Fx.Range(t, 0.62, 0.82));
            for (int i = 0; i < 3; i++)
            {
                Path p = _faceLayers[i];
                p.StrokeDashOffset = DashPhase(_faceDash / p.StrokeThickness, faceP);
            }
            double blink1 = Blink(t, 0.98, 0.20);
            _faceEyeScale.ScaleY = Math.Max(0.06, 1.0 - blink1);
            _faceEyes.Opacity = eyeIn * 0.92;

            double heyIn = Fx.OutCubic(Fx.Range(t, 0.96, 1.28));
            _hey.Opacity = heyIn;
            _heySub.Opacity = Fx.OutCubic(Fx.Range(t, 1.06, 1.38)) * 0.95;
            _heyFlow.Tick(t);

            // ================= ACT II · 并肩 (1.62 - 3.30) =================
            double a2In = Fx.OutCubic(Fx.Range(t, 1.64, 2.00));
            double a2Out = Fx.Smooth(Fx.Range(t, 2.96, 3.30));
            _act2.Opacity = a2In * (1.0 - a2Out);
            _act2Shift.Y = 7.0 * (1.0 - a2In) - 6.0 * a2Out;
            double s2 = 0.992 + 0.008 * a2In + (reduced ? 0.0 : 0.016 * a2Out);
            _act2Scale.ScaleX = s2; _act2Scale.ScaleY = s2;

            _greeting.Opacity = 1.0;
            _companion.Opacity = Fx.OutCubic(Fx.Range(t, 1.90, 2.26)) * 0.95;
            _act2Flow.Tick(t);

            double curveP = Fx.Smooth(Fx.Range(t, 2.04, 2.74));
            _breathCurve.StrokeDashOffset = DashPhase(_breathDash / 1.7, curveP);
            _breathGlow.StrokeDashOffset = DashPhase(_breathDash / 7.0, curveP);
            double breathe = 0.5 + 0.5 * Math.Sin((t - 2.74) * 1.55);
            double glowOp = curveP * (0.55 + 0.45 * breathe);
            _breathGlow.Opacity = glowOp * 0.70;
            _breathCurve.Opacity = 0.58 + 0.30 * breathe;
            _breathDot.Opacity = curveP * 0.7;
            double dotP = 0.5 + 0.5 * Math.Sin((t - 2.74) * 1.55 - 0.6);
            _breathDot.Opacity = curveP * (0.25 + 0.5 * dotP);

            // ================= ACT III · 行动 (3.26 - 5.62) =================
            double a3In = Fx.OutCubic(Fx.Range(t, 3.26, 3.62));
            double a3Out = Fx.Smooth(Fx.Range(t, 5.52, 5.90));
            _act3.Opacity = a3In * (1.0 - a3Out);
            _act3Shift.Y = 6.0 * (1.0 - a3In) - 5.0 * a3Out;
            double s3 = 0.994 + 0.006 * a3In + (reduced ? 0.0 : 0.012 * a3Out);
            _act3Scale.ScaleX = s3; _act3Scale.ScaleY = s3;

            double threadP = Fx.Smooth(Fx.Range(t, 3.34, 4.96));
            _thread.StrokeDashOffset = DashPhase(_threadDash / 1.7, threadP);
            _threadGlow.StrokeDashOffset = DashPhase(_threadDash / 7.0, threadP);

            double docP = Fx.Smooth(Fx.Range(t, 3.40, 4.02));
            double axisP = Fx.Smooth(Fx.Range(t, 4.06, 4.30));
            double trendP = Fx.Smooth(Fx.Range(t, 4.10, 4.70));
            double checkP = Fx.Smooth(Fx.Range(t, 4.70, 5.14));
            _doc.StrokeDashOffset = DashPhase(_docDash / 2.6, docP);
            _axis.StrokeDashOffset = DashPhase(_axisDash / 2.4, axisP);
            _trend.StrokeDashOffset = DashPhase(_trendDash / 2.4, trendP);
            _check.StrokeDashOffset = DashPhase(_checkDash / 2.8, checkP);

            // a finished symbol quietly steps back while its neighbour takes the pen
            double docDim = Fx.Smooth(Fx.Range(t, 4.20, 4.60)) * Fx.Smooth(Fx.Range(t, 4.30, 4.70));
            _doc.Opacity = 1.0 - 0.55 * Fx.Smooth(Fx.Range(t, 4.34, 4.74));
            _axis.Opacity = 0.60 + 0.40 * axisP - 0.25 * Fx.Smooth(Fx.Range(t, 4.78, 5.06));
            _trend.Opacity = 0.75 + 0.25 * trendP - 0.30 * Fx.Smooth(Fx.Range(t, 4.92, 5.14));
            _chartDots.Opacity = Fx.OutCubic(Fx.Range(t, 4.34, 4.66)) * 0.9;

            double capIn = Fx.OutCubic(Fx.Range(t, 4.44, 4.80));
            _act3Caption.Opacity = capIn;
            _act3En.Opacity = Fx.OutCubic(Fx.Range(t, 4.64, 4.96)) * 0.9;
            _act3Flow.Tick(t);

            // pen dust: short-lived motes riding each stroke as it is drawn
            for (int i = 0; i < _dust.Count; i++)
            {
                Mote m = _dust[i];
                int kind = i < 9 ? 0 : (i < 17 ? 1 : 2);
                double srcP = kind == 0 ? docP : (kind == 1 ? trendP : checkP);
                double lagged = srcP - m.Lag;
                if (lagged > 0.02 && srcP < 1.0 && !_o.ReducedMotion)
                {
                    Point pt = m.Track.At(lagged);
                    double age = Fx.Clamp01(m.Lag / 0.06);
                    m.Move.X = pt.X + m.Dx * age - m.Half;
                    m.Move.Y = pt.Y + m.Dy * age - m.Half;
                    m.Dot.Opacity = (1.0 - age) * 0.5 * (1.0 - Fx.Smooth(Fx.Range(srcP, 0.92, 1.0)));
                }
                else if (m.Dot.Opacity > 0.0)
                {
                    m.Dot.Opacity = 0.0;
                }
            }

            // ================= ACT IV · 就绪 (5.42 - 8.0+) =================
            double logoIn = Fx.OutCubic(Fx.Range(t, 6.56, 6.98));
            _logoLayer.Opacity = logoIn;
            double pop = Fx.Mix(0.93, 1.0, Fx.OutCubic(Fx.Range(t, 6.56, 7.06)));
            if (!reduced && t > 6.56)
            {
                double over = Math.Sin(Fx.Clamp01(Fx.Range(t, 6.78, 7.26)) * Math.PI) * 0.013;
                pop += over;
            }
            double breathe2 = Math.Sin((t - 5.4) / 5.6 * Math.PI * 2.0);
            _logoScale.ScaleX = pop;
            _logoScale.ScaleY = pop;

            double haloIn = Fx.OutCubic(Fx.Range(t, 6.66, 7.28));
            _halo.Opacity = haloIn * (0.72 + 0.28 * (0.5 + 0.5 * breathe2));
            _tileFlow.Tick(t);

            if (!reduced)
            {
                double floatY = -2.5 * breathe2;
                double br = 1.0 + 0.015 * breathe2 * Fx.Smooth(Fx.Range(t, 7.0, 7.6));
                _logoShift.Y = floatY * Fx.Smooth(Fx.Range(t, 7.0, 7.6));
                _logoScale.ScaleX = pop * br;
                _logoScale.ScaleY = pop * br;
            }

            double blink4 = Blink(t, 7.46, 0.23) + Blink(t, 11.06, 0.23) + Blink(t, 14.66, 0.23) + Blink(t, 18.26, 0.23);
            _catEyeScale.ScaleY = Math.Max(0.08, 1.0 - Fx.Clamp01(blink4));

            _brand.Opacity = Fx.OutCubic(Fx.Range(t, 6.74, 7.10));
            _brandEn.Opacity = Fx.OutCubic(Fx.Range(t, 6.94, 7.28)) * 0.9;
            _act4Flow.Tick(t);

            // gather particles: symbols -> real logo silhouette
            for (int i = 0; i < _gather.Count; i++)
            {
                Mote m = _gather[i];
                double gs = 5.40 + m.Delay;
                double ge = gs + (reduced ? 0.55 : 0.72);
                if (t < gs - 0.10)
                {
                    m.Dot.Opacity = 0.0;
                    continue;
                }
                double p = Fx.Smooth(Fx.Range(t, gs, ge));
                double arc = Math.Sin(p * Math.PI);
                double bend = reduced ? 0.0 : m.Bend;
                m.Move.X = Fx.Mix(m.Start.X, m.End.X, p) + bend * arc - m.Half;
                m.Move.Y = Fx.Mix(m.Start.Y, m.End.Y, p) + bend * arc * 0.55 - m.Half;
                double op = Fx.OutCubic(Fx.Range(t, gs - 0.06, gs + 0.14)) * (1.0 - Fx.Smooth(Fx.Range(t, 6.56, 6.96)));
                m.Dot.Opacity = op * 0.85;
                double sc = Fx.Mix(1.0, 0.62, p);
                m.Size.ScaleX = sc; m.Size.ScaleY = sc;
            }
        }

        private static double Blink(double t, double at, double dur)
        {
            double p = Fx.Range(t, at, at + dur);
            if (p <= 0.0 || p >= 1.0) return 0.0;
            return Math.Sin(p * Math.PI);
        }

        public void SetExitFade(double p)
        {
            double e = Fx.Smooth(p);
            _stageInner.Opacity = 1.0 - e;
            double sc = 1.0 + 0.028 * e;
            _stageInner.RenderTransformOrigin = new Point(0.5, 0.5);
            _stageInner.RenderTransform = new ScaleTransform(sc, sc, W * 0.5, H * 0.5);
        }

        public void Reset()
        {
            _stageInner.Opacity = 1.0;
            _stageInner.RenderTransform = null;
            for (int i = 0; i < _dust.Count; i++) _dust[i].Dot.Opacity = 0.0;
            for (int i = 0; i < _gather.Count; i++) _gather[i].Dot.Opacity = 0.0;
            Update(0.0);
        }

        // ---- official WorkBuddy mark path data (extracted read-only from app.asar,
        // ---- renderer/assets/logo-workbuddy-*.svg, transformed to the 64x64 tile)
        public const string CatPathData =
            "M3.18 34.40 C2.82 32.67 2.85 31.91 3.28 31.34 C3.55 31.00 4.42 30.65 5.48 30.45 C8.13 29.99 13.91 30.41 20.34 31.55 L21.01 31.66 L22.48 30.36 C24.92 28.20 26.54 26.99 29.52 25.13 C32.64 23.18 36.15 21.58 40.10 20.31 L41.37 19.91 L42.07 18.07 C44.57 11.48 47.13 6.62 48.95 5.00 C49.58 4.44 49.61 4.42 50.07 4.39 C50.82 4.34 51.50 4.70 52.67 5.75 C55.38 8.22 59.16 13.29 61.51 17.63 L62.42 19.31 L63.70 19.95 C64.94 20.57 66.98 21.86 67.82 22.54 C68.21 22.86 68.26 22.87 68.66 22.71 C70.46 22.01 73.04 22.94 75.32 25.12 C77.37 27.09 79.33 30.44 80.08 33.24 C80.19 33.69 80.33 34.66 80.39 35.38 C80.56 37.91 79.75 39.94 78.18 40.85 C77.86 41.04 77.84 41.09 77.85 41.88 C77.90 44.64 77.38 47.39 76.30 50.11 L59.33 20.72 L12.97 47.49 L30.32 77.54 C30.31 77.54 30.30 77.54 30.29 77.54 C27.10 77.15 23.48 75.90 21.34 74.46 C20.78 74.07 20.69 74.04 20.26 74.17 C17.97 74.83 14.97 73.47 12.43 70.65 C11.41 69.52 9.77 66.74 9.24 65.25 C8.01 61.78 8.25 58.64 9.89 56.77 C10.31 56.29 10.33 56.27 10.24 55.45 C10.08 54.13 10.01 52.16 10.08 50.89 L10.14 49.71 L8.36 46.56 C5.60 41.66 3.85 37.54 3.18 34.40 Z M30.45 77.56 C35.77 78.17 41.89 76.83 49.50 73.40 C52.71 71.95 59.81 67.82 62.81 65.63 C68.40 61.59 72.53 57.30 74.85 53.16 C75.17 52.58 75.46 52.00 75.73 51.41 L30.45 77.56 Z";

        public const string EyePathData =
            "M36.75 49.71 L40.21 55.69 Q40.87 56.84 40.53 58.12 Q40.18 59.41 39.03 60.07 L39.03 60.07 Q37.88 60.73 36.60 60.39 Q35.32 60.05 34.65 58.90 L31.20 52.91 Q30.53 51.76 30.88 50.48 Q31.22 49.20 32.37 48.53 L32.37 48.53 Q33.52 47.87 34.80 48.21 Q36.09 48.56 36.75 49.71 Z M54.06 39.71 L57.51 45.70 Q58.18 46.85 57.83 48.13 Q57.49 49.41 56.34 50.08 L56.34 50.08 Q55.19 50.74 53.91 50.40 Q52.62 50.05 51.96 48.90 L48.50 42.92 Q47.84 41.77 48.18 40.49 Q48.53 39.20 49.68 38.54 L49.68 38.54 Q50.83 37.88 52.11 38.22 Q53.39 38.56 54.06 39.71 Z";
    }

    // ------------------------------------------------------------- target I/O
    internal static class Win32
    {
        public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumProc cb, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder s, int max);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder s, int max);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp,
                                                      uint flags, uint timeout, out IntPtr result);
    }

    internal sealed class Probe
    {
        private readonly Win32.EnumProc _cb;
        private readonly StringBuilder _sb = new StringBuilder(512);
        private readonly Dictionary<int, string> _nameCache = new Dictionary<int, string>();

        public Probe()
        {
            _cb = new Win32.EnumProc(OnWindow);
        }

        public int Matches;
        public int SelfPid = Process.GetCurrentProcess().Id;

        public bool AnyReady()
        {
            Matches = 0;
            Win32.EnumWindows(_cb, IntPtr.Zero);
            return Matches > 0;
        }

        private bool OnWindow(IntPtr h, IntPtr l)
        {
            if (!Win32.IsWindowVisible(h)) return true;
            Win32.RECT r;
            if (!Win32.GetWindowRect(h, out r)) return true;
            int w = r.Right - r.Left;
            int hh = r.Bottom - r.Top;
            if (w < 700 || hh < 460) return true;

            _sb.Length = 0;
            int len = Win32.GetWindowTextLength(h);
            if (len <= 2 || len > 400) return true;
            Win32.GetWindowText(h, _sb, 512);
            string title = _sb.ToString();
            if (title.IndexOf("WorkBuddy", StringComparison.OrdinalIgnoreCase) < 0) return true;

            uint pid;
            Win32.GetWindowThreadProcessId(h, out pid);
            if ((int)pid == SelfPid) return true;
            if (!IsWorkBuddyProcess((int)pid)) return true;

            IntPtr res;
            Win32.SendMessageTimeout(h, 0x0000, IntPtr.Zero, IntPtr.Zero, 0x0002, 220, out res);
            Matches++;
            return true;
        }

        private bool IsWorkBuddyProcess(int pid)
        {
            string name;
            if (_nameCache.TryGetValue(pid, out name)) return name.Length > 0;
            name = "";
            try
            {
                Process p = Process.GetProcessById(pid);
                name = p.ProcessName;
                if (name.IndexOf("WorkBuddy", StringComparison.OrdinalIgnoreCase) < 0) name = "";
                if (name.IndexOf("Launcher", StringComparison.OrdinalIgnoreCase) >= 0) name = "";
            }
            catch { name = ""; }
            _nameCache[pid] = name;
            return name.Length > 0;
        }
    }

    internal static class Target
    {
        public static string Resolve(Opts o, Log log)
        {
            if (!string.IsNullOrEmpty(o.Target))
            {
                if (File.Exists(o.Target)) return o.Target;
                log.W("--target path not found: " + o.Target);
            }

            string stored = IOPath.Combine(Paths.Base, "target.txt");
            try
            {
                if (File.Exists(stored))
                {
                    string s = File.ReadAllText(stored).Trim();
                    if (Valid(s)) return s;
                    log.W("stored target invalid: " + s);
                }
            }
            catch { }

            string[] cands = new string[]
            {
                @"D:\WorkBuddy\WorkBuddy.exe",
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\Programs\WorkBuddy\WorkBuddy.exe",
                @"C:\Program Files\WorkBuddy\WorkBuddy.exe",
                @"C:\Program Files (x86)\WorkBuddy\WorkBuddy.exe",
                @"D:\Program Files\WorkBuddy\WorkBuddy.exe"
            };
            for (int i = 0; i < cands.Length; i++)
            {
                if (Valid(cands[i]))
                {
                    try { File.WriteAllText(stored, cands[i]); } catch { }
                    log.I("target resolved: " + cands[i]);
                    return cands[i];
                }
            }

            // last resort: newest versioned electron host under D:\WorkBuddy\versions
            try
            {
                string ver = @"D:\WorkBuddy\versions";
                if (Directory.Exists(ver))
                {
                    string[] dirs = Directory.GetDirectories(ver);
                    Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                    for (int i = dirs.Length - 1; i >= 0; i--)
                    {
                        string exe = IOPath.Combine(dirs[i], "WorkBuddy-app.exe");
                        if (Valid(exe))
                        {
                            log.I("target resolved (versioned): " + exe);
                            return exe;
                        }
                    }
                }
            }
            catch { }

            log.E("no valid WorkBuddy target found");
            return null;
        }

        public static bool Valid(string p)
        {
            if (string.IsNullOrEmpty(p)) return false;
            if (!p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
            if (!File.Exists(p)) return false;
            string low = p.ToLowerInvariant();
            if (low.IndexOf("workbuddylauncher") >= 0) return false;
            if (low.IndexOf("unins") >= 0) return false;
            return true;
        }
    }

    // 运行期数据（日志 / 字体缓存 / target.txt）优先放在 EXE 同目录，便于整包搬走；
    // 该目录不可写（例如被放进 Program Files）时回退到 %LOCALAPPDATA%。
    internal static class Paths
    {
        private static readonly string _base = ResolveBase();

        public static string Base
        {
            get { return _base; }
        }

        public static string Logs
        {
            get { return IOPath.Combine(_base, "logs"); }
        }

        private static string ResolveBase()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(dir))
                {
                    string probe = IOPath.Combine(dir, ".wb-write-probe");
                    File.WriteAllText(probe, "1");
                    File.Delete(probe);
                    return dir.TrimEnd('\\');
                }
            }
            catch { }
            return IOPath.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"KangLaunchers\WorkBuddy");
        }
    }

    // Chinese display face: 仓耳舒圆体 W05 (TsangerShuYuanT W05). Embedded in the EXE
    // and released into the launcher's own cache folder at first run, so nothing is
    // installed system-wide and the deliverable stays a single file.
    internal static class Fonts
    {
        private const string ResName = "WB.Font.CangerW05.ttf";
        private const string FileName = "CangerShuYuanW05.ttf";

        public static FontFamily Cn;
        public static FontFamily En;
        public static string Resolved = "(none)";

        public static void Init(Log log)
        {
            En = new FontFamily("Segoe UI");

            string dir = IOPath.Combine(Paths.Base, "cache");
            string path = IOPath.Combine(dir, FileName);
            try
            {
                Directory.CreateDirectory(dir);
                Stream src = typeof(Fonts).Assembly.GetManifestResourceStream(ResName);
                if (src == null)
                {
                    log.E("embedded font resource not found: " + ResName);
                }
                else
                {
                    bool fresh = File.Exists(path) && new FileInfo(path).Length == src.Length;
                    if (fresh)
                    {
                        src.Dispose();
                    }
                    else
                    {
                        using (FileStream dst = new FileStream(path, FileMode.Create, FileAccess.Write))
                        {
                            byte[] buf = new byte[65536];
                            int n;
                            while ((n = src.Read(buf, 0, buf.Length)) > 0) dst.Write(buf, 0, n);
                        }
                        src.Dispose();
                        log.I("font released to " + path);
                    }
                }
            }
            catch (Exception ex)
            {
                log.E("font release failed: " + ex.Message);
            }

            if (!File.Exists(path))
            {
                Cn = new FontFamily("Microsoft YaHei UI");
                Resolved = "(fallback) Microsoft YaHei UI";
                log.E("font file missing, using YaHei");
                return;
            }

            Uri baseUri = new Uri("file:///" + dir.Replace('\\', '/') + "/");
            string[] cand = new string[] { "仓耳舒圆体 W05", "TsangerShuYuanT W05", "仓耳舒圆体" };
            for (int i = 0; i < cand.Length; i++)
            {
                FontFamily ff = new FontFamily(baseUri, "./#" + cand[i]);
                if (UsesFile(ff, FileName))
                {
                    Cn = ff;
                    Resolved = cand[i];
                    log.I("font loaded: " + cand[i]);
                    return;
                }
            }
            Cn = new FontFamily("Microsoft YaHei UI");
            Resolved = "(fallback) Microsoft YaHei UI";
            log.E("font family not resolved, using YaHei");
        }

        private static bool UsesFile(FontFamily ff, string fileName)
        {
            try
            {
                foreach (Typeface tf in ff.GetTypefaces())
                {
                    GlyphTypeface gt;
                    if (!tf.TryGetGlyphTypeface(out gt) || gt.FontUri == null) continue;
                    string u = gt.FontUri.ToString();
                    if (u.IndexOf(fileName, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
            }
            catch { }
            return false;
        }
    }

    // ----------------------------------------------------------------- running
    internal sealed class Log
    {
        private readonly string _path;
        private readonly bool _on;

        public Log(bool on)
        {
            _on = on;
            if (!_on) return;
            try
            {
                Directory.CreateDirectory(Paths.Logs);
                _path = IOPath.Combine(Paths.Logs,
                    "launcher-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".log");
                W("WorkBuddy In Motion launcher start");
            }
            catch { }
        }

        public void W(string s) { Line("INFO ", s); }
        public void I(string s) { Line("INFO ", s); }
        public void E(string s) { Line("ERROR", s); }

        private void Line(string level, string s)
        {
            if (!_on || _path == null) return;
            try
            {
                File.AppendAllText(_path, DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)
                    + " [" + level + "] " + s + Environment.NewLine);
            }
            catch { }
        }
    }

    internal sealed class AppWindow : Window
    {
        private readonly Opts _o;
        private readonly Log _log;
        private readonly string _target;
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Probe _probe = new Probe();
        private readonly Scene _scene;

        private bool _launched;
        private bool _fadeRequested;
        private bool _closing;
        private double _fadeStart = -1.0;
        private double _timeBase;
        private bool _readyAtStart;
        private double _lastReadyCheck;
        private int _readyStreak;
        private bool _ready;

        // 节奏统一在 Texts.Timer 里改
        private const double LaunchAt = Rhythm.LaunchAt;
        private const double MinHold = Rhythm.MinHold;
        private const double MaxWait = Rhythm.MaxWait;
        private const double FadeDur = 0.44;

        private readonly List<double> _frames = new List<double>(2048);
        private double _lastFrameStamp = -1.0;
        private double _launchStamp = -1.0;
        private int _framesAfterLaunch;
        private double _sumAfterLaunch;

        public AppWindow(Opts o, Log log)
        {
            _o = o;
            _log = log;
            _target = Target.Resolve(o, log);

            Title = "In Motion";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = 0; Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
            Background = Pal.Paper();
            UseLayoutRounding = true;
            SnapsToDevicePixels = false;

            string greeting, companion;
            PickCopy(out greeting, out companion);
            _scene = new Scene(o, greeting, companion);
            Content = _scene.Root;

            _probe.AnyReady();
            _readyAtStart = _probe.Matches > 0;
            _log.I("animation start; target=" + (_target == null ? "(none)" : _target)
                   + "; readyAtStart=" + _readyAtStart + "; reduced=" + o.ReducedMotion);

            Loaded += OnLoaded;
            Closed += OnClosed;
            KeyDown += OnKeyDown;
            PreviewMouseDown += OnMouseDown;
        }

        private static void PickCopy(out string greeting, out string companion)
        {
            int hour = DateTime.Now.Hour;
            string head;
            if (hour < 5) head = Texts.GreetingNight;
            else if (hour < 11) head = Texts.GreetingMorning;
            else if (hour < 14) head = Texts.GreetingNoon;
            else if (hour < 18) head = Texts.GreetingAfternoon;
            else head = Texts.GreetingEvening;
            greeting = head + "  " + Texts.OwnerName;

            List<string> pool = new List<string>(Texts.DayLines);
            if (hour < 5 || hour >= 22)
            {
                pool.Clear();
                pool.AddRange(Texts.NightLines);
            }
            companion = pool[new Random().Next(pool.Count)];
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _clock.Start();
            CompositionTarget.Rendering += OnFrame;
            Activate();
        }

        private void OnClosed(object sender, EventArgs e)
        {
            CompositionTarget.Rendering -= OnFrame;
            _clock.Stop();
            _scene.Reset();
            Report();
        }

        private void OnKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape || e.Key == System.Windows.Input.Key.Space)
            {
                RequestExit("key");
                e.Handled = true;
            }
        }

        private void OnMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            RequestExit("click");
        }

        private void RequestExit(string why)
        {
            if (_fadeRequested || _closing) return;
            _fadeRequested = true;
            _fadeStart = _clock.Elapsed.TotalSeconds;
            _log.I("skip by " + why + " at " + _fadeStart.ToString("F2", CultureInfo.InvariantCulture) + "s");
            if (!_o.Preview) LaunchOnce();
        }

        private void LaunchOnce()
        {
            if (_launched) return;
            _launched = true;
            if (_target == null)
            {
                _log.E("launch skipped: no target");
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = _target;
                psi.WorkingDirectory = IOPath.GetDirectoryName(_target);
                psi.UseShellExecute = true;
                Process.Start(psi);
                _launchStamp = _clock.Elapsed.TotalSeconds;
                _log.I("launched target at " + _launchStamp.ToString("F2", CultureInfo.InvariantCulture) + "s");
            }
            catch (Exception ex)
            {
                _log.E("launch failed: " + ex.Message);
            }
        }

        private void OnFrame(object sender, EventArgs e)
        {
            if (_closing) return;

            double now = _clock.Elapsed.TotalSeconds;

            // frame statistics (monitor refresh independent)
            if (_lastFrameStamp >= 0)
            {
                double dt = (now - _lastFrameStamp) * 1000.0;
                if (dt > 0.05 && dt < 400.0 && _frames.Count < 24000) _frames.Add(dt);
                if (_launched && _launchStamp > 0)
                {
                    _framesAfterLaunch++;
                    _sumAfterLaunch += dt;
                }
            }
            _lastFrameStamp = now;

            if (_fadeRequested)
            {
                double p = Fx.Clamp01((now - _fadeStart) / (_o.Preview ? 0.42 : 0.19));
                _scene.Update(_timeBase + (now - _fadeStart) * 0.15);
                _scene.SetExitFade(p);
                if (p >= 1.0) CloseNow();
                return;
            }

            if (_o.Loop)
            {
                double total = now - _timeBase;
                if (total > 9.1)
                {
                    _timeBase = now;
                    _scene.Reset();
                }
            }

            double t = _o.Loop ? (now - _timeBase) : now;

            // staggered launch keeps the Chromium cold start away from the pen work
            if (!_o.Preview && !_launched && t >= LaunchAt) LaunchOnce();

            // readiness polling: cheap window enumeration, ~5 Hz
            if (!_o.Preview && !_ready && t > 4.0 && now - _lastReadyCheck > 0.20)
            {
                _lastReadyCheck = now;
                if (_probe.AnyReady()) _readyStreak++;
                else _readyStreak = 0;
                if (_readyStreak >= 2)
                {
                    _ready = true;
                    _log.I("client ready at " + t.ToString("F2", CultureInfo.InvariantCulture) + "s");
                }
            }

            _scene.Update(t);

            double holdEnd = MinHold;
            if (_readyAtStart) holdEnd = Rhythm.AlreadyReadyHold;
            bool done = _o.Preview && !_o.Loop
                ? t >= Rhythm.PreviewHold
                : (t >= MaxWait || (t >= holdEnd && _ready));
            if (done)
            {
                _fadeRequested = true;
                _fadeStart = now;
                _log.I("natural dissolve at " + t.ToString("F2", CultureInfo.InvariantCulture)
                       + "s (ready=" + _ready + ")");
                _scene.Update(t);
                _scene.SetExitFade(0.0);
            }
        }

        private void CloseNow()
        {
            if (_closing) return;
            _closing = true;
            CompositionTarget.Rendering -= OnFrame;
            Topmost = false;
            Close();
        }

        private void Report()
        {
            if (!_o.Debug || _frames.Count == 0) return;
            double[] a = _frames.ToArray();
            Array.Sort(a);
            double sum = 0.0;
            for (int i = 0; i < a.Length; i++) sum += a[i];
            double avg = sum / a.Length;
            double med = a[a.Length / 2];
            double p95 = a[(int)(a.Length * 0.95)];
            double p99 = a[(int)(a.Length * 0.99)];
            double max = a[a.Length - 1];
            double fps = avg > 0 ? 1000.0 / avg : 0.0;

            double over = 0.0;
            for (int i = 0; i < a.Length; i++) if (a[i] > 16.67) over++;
            over = over / a.Length * 100.0;

            Process me = Process.GetCurrentProcess();
            me.Refresh();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("frames=" + a.Length);
            sb.AppendLine("avg_ms=" + avg.ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine("fps=" + fps.ToString("F1", CultureInfo.InvariantCulture));
            sb.AppendLine("median_ms=" + med.ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine("p95_ms=" + p95.ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine("p99_ms=" + p99.ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine("max_ms=" + max.ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine("frames_over_16_67=" + over.ToString("F1", CultureInfo.InvariantCulture) + "%");
            if (_framesAfterLaunch > 0)
                sb.AppendLine("post_launch_avg_ms=" + (_sumAfterLaunch / _framesAfterLaunch).ToString("F2", CultureInfo.InvariantCulture));
            sb.AppendLine("workingset_mb=" + (me.WorkingSet64 / 1048576).ToString("F1", CultureInfo.InvariantCulture));
            sb.AppendLine("peak_workingset_mb=" + (me.PeakWorkingSet64 / 1048576).ToString("F1", CultureInfo.InvariantCulture));
            try
            {
                File.AppendAllText(IOPath.Combine(Paths.Logs, "perf-last.txt"), sb.ToString());
            }
            catch { }
            _log.I("perf " + sb.ToString().Replace(Environment.NewLine, " | "));
        }
    }

    // -------------------------------------------------------------------- main
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            Opts o = Opts.Parse(args);
            Log log = new Log(o.Debug);
            AppDomain.CurrentDomain.UnhandledException += delegate(object s0, UnhandledExceptionEventArgs e0)
            {
                Exception ex0 = e0.ExceptionObject as Exception;
                log.E("unhandled: " + (ex0 == null ? "unknown" : ex0.ToString()));
            };

            Fonts.Init(log);
            if (o.Capture) return Capture(o, log);

            Mutex mutex = null;
            try
            {
                bool created;
                mutex = new Mutex(true, "Local\\WorkBuddyInMotion_v1", out created);
                if (!created)
                {
                    log.W("another animation instance is running; exiting quietly");
                    return 0;
                }
            }
            catch (Exception ex) { log.E("mutex: " + ex.Message); }

            try
            {
                if (o.Skip)
                {
                    string tp = Target.Resolve(o, log);
                    if (tp != null)
                    {
                        ProcessStartInfo psi = new ProcessStartInfo();
                        psi.FileName = tp;
                        psi.WorkingDirectory = IOPath.GetDirectoryName(tp);
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                        log.I("--skip launched target directly");
                    }
                    return 0;
                }

                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.DispatcherUnhandledException += delegate(object s,
                    DispatcherUnhandledExceptionEventArgs e)
                {
                    log.E("dispatcher: " + e.Exception.Message);
                    e.Handled = true;
                    LaunchFallback(o, log);
                    Application.Current.Shutdown(1);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
                {
                    Exception ex = e.ExceptionObject as Exception;
                    log.E("fatal: " + (ex == null ? "unknown" : ex.Message));
                    LaunchFallback(o, log);
                };

                AppWindow w = new AppWindow(o, log);
                app.Run(w);
                return 0;
            }
            catch (Exception ex)
            {
                log.E("main: " + ex.Message);
                LaunchFallback(o, log);
                return 1;
            }
            finally
            {
                if (mutex != null)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                    mutex.Dispose();
                }
            }
        }

        private static void LaunchFallback(Opts o, Log log)
        {
            if (o.Preview) return;
            try
            {
                string tp = o.Target;
                if (string.IsNullOrEmpty(tp)) tp = Target.Resolve(o, log);
                if (tp == null) return;
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = tp;
                psi.WorkingDirectory = IOPath.GetDirectoryName(tp);
                psi.UseShellExecute = true;
                Process.Start(psi);
                log.I("fallback launch performed");
            }
            catch (Exception ex) { log.E("fallback failed: " + ex.Message); }
        }

        // Offscreen frame renderer used for design review: no window, no target.
        private static int Capture(Opts o, Log log)
        {
            int W = 1560, H = 960;
            double[] times = new double[] { 0.35, 0.75, 1.10, 1.45, 1.95, 2.50, 3.05, 3.55, 4.05, 4.55, 5.05, 5.30, 5.75, 6.20, 6.55, 6.95, 7.60, 8.30 };
            string dir = o.CaptureDir;
            if (string.IsNullOrEmpty(dir)) dir = IOPath.Combine(Paths.Base, "preview-frames");
            try { Directory.CreateDirectory(dir); } catch { }

            Scene s = new Scene(o, "早上好  康", "今天的工作  我们一起完成");
            s.Root.Width = W; s.Root.Height = H;
            s.Root.Measure(new Size(W, H));
            s.Root.Arrange(new Rect(0, 0, W, H));
            s.Root.UpdateLayout();

            for (int i = 0; i < times.Length; i++)
            {
                try
                {
                    log.I("frame begin " + times[i].ToString("F2", CultureInfo.InvariantCulture));
                    s.Update(times[i]);
                    s.Root.UpdateLayout();
                    RenderTargetBitmap bmp = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
                    bmp.Render(s.Root);
                    PngBitmapEncoder enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(bmp));
                    string f = IOPath.Combine(dir, "frame-" + times[i].ToString("00.00", CultureInfo.InvariantCulture) + ".png");
                    using (FileStream fs = new FileStream(f, FileMode.Create, FileAccess.Write))
                    {
                        enc.Save(fs);
                    }
                }
                catch (Exception ex)
                {
                    log.E("capture " + times[i].ToString("F2", CultureInfo.InvariantCulture) + ": "
                          + ex.GetType().Name + " " + ex.Message + " @ " + ex.StackTrace);
                }
            }
            log.I("capture complete: " + dir);
            return 0;
        }
    }
}
