using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SsqLottoPet
{
    public sealed class MicroPinButton
    {
        public string Id;
        public string Symbol;
        public string Tooltip;
        public Point Center;
        public double Radius;
    }

    /// <summary>
    /// Lightweight, Photorealistic 3D Spherical Stainless-Steel & Brass Wire-Cage Renderer.
    /// Zero heavy UI cards or flat panels: renders a true 3D perspective wire cage (back wires -> depth-sorted
    /// ray-traced 3D spheres -> front specular wires + 3D catch ring + 3D wooden crank handle + 3D tubular chrome stand & dual-rod ball track).
    /// </summary>
    public sealed class MachineRenderer
    {
        public readonly BallTextureAtlas Atlas = new BallTextureAtlas();
        public readonly List<MicroPinButton> MicroPins = new List<MicroPinButton>(4);

        private readonly Typeface _pinFont = new Typeface(new FontFamily("Segoe UI Symbol, Segoe UI, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

        // Frozen metallic brushes & pens
        private readonly Brush _cageHitFillBrush;
        private readonly Brush _standHitFillBrush;
        private readonly Brush _basePlateBrush;
        private readonly Brush _brassHubBrush;
        private readonly Brush _chromeHubBrush;
        private readonly Brush _woodKnobBrush;
        private readonly Brush _depthShadeBrush1;
        private readonly Brush _depthShadeBrush2;
        private readonly Brush _pinBgBrush;
        private readonly Brush _pinHoverBrush;
        private readonly Brush _tipBgBrush;

        private readonly Pen _backWirePen;
        private readonly Pen _backEquatorPen;
        private readonly Pen _frontWireDarkPen;
        private readonly Pen _frontWireBrightPen;
        private readonly Pen _frontEquatorDarkPen;
        private readonly Pen _frontEquatorGoldPen;
        private readonly Pen _ribBackPen;
        private readonly Pen _ribFrontDarkPen;
        private readonly Pen _ribFrontGoldPen;
        private readonly Pen _catchCupBackPen;
        private readonly Pen _catchCupFrontPen;

        private readonly Pen _standTubeShadowPen;
        private readonly Pen _standTubeBodyPen;
        private readonly Pen _standTubeSpecPen;
        private readonly Pen _railRodDarkPen;
        private readonly Pen _railRodSpecPen;
        private readonly Pen _crankArmDarkPen;
        private readonly Pen _crankArmSpecPen;
        private readonly Pen _baseRimPen;
        private readonly Pen _redDividerPen;
        private readonly Pen _blueDividerPen;
        private readonly Pen _pinBorderPen;

        private struct ProjectedBall
        {
            public Ball3D Ball;
            public double Sx;
            public double Sy;
            public double Scale;
            public double DepthZ;
        }

        private readonly List<ProjectedBall> _sortList = new List<ProjectedBall>(40);

        public MachineRenderer()
        {
            // Almost-invisible interior alpha (alpha=14/255) so desktop shows right through the open wire cage
            // while mouse clicks anywhere on the cage never fall through wire gaps!
            RadialGradientBrush cageHit = new RadialGradientBrush();
            cageHit.GradientOrigin = new Point(0.36, 0.30);
            cageHit.GradientStops.Add(new GradientStop(Color.FromArgb(16, 220, 230, 245), 0.0));
            cageHit.GradientStops.Add(new GradientStop(Color.FromArgb(26, 12, 16, 24), 0.78));
            cageHit.GradientStops.Add(new GradientStop(Color.FromArgb(40, 8, 10, 16), 1.0));
            cageHit.Freeze();
            _cageHitFillBrush = cageHit;

            SolidColorBrush standHit = new SolidColorBrush(Color.FromArgb(6, 0, 0, 0));
            standHit.Freeze();
            _standHitFillBrush = standHit;

            // Sleek brushed dark-titanium metallic base plinth under the 3D chrome ball rail
            LinearGradientBrush basePlate = new LinearGradientBrush();
            basePlate.StartPoint = new Point(0, 0);
            basePlate.EndPoint = new Point(0, 1);
            basePlate.GradientStops.Add(new GradientStop(Color.FromArgb(228, 54, 60, 72), 0.0));
            basePlate.GradientStops.Add(new GradientStop(Color.FromArgb(240, 28, 32, 40), 0.45));
            basePlate.GradientStops.Add(new GradientStop(Color.FromArgb(245, 16, 19, 25), 1.0));
            basePlate.Freeze();
            _basePlateBrush = basePlate;

            RadialGradientBrush brassHub = new RadialGradientBrush();
            brassHub.GradientOrigin = new Point(0.32, 0.30);
            brassHub.GradientStops.Add(new GradientStop(Color.FromRgb(255, 236, 186), 0.0));
            brassHub.GradientStops.Add(new GradientStop(Color.FromRgb(204, 158, 84), 0.58));
            brassHub.GradientStops.Add(new GradientStop(Color.FromRgb(118, 84, 34), 1.0));
            brassHub.Freeze();
            _brassHubBrush = brassHub;

            RadialGradientBrush chromeHub = new RadialGradientBrush();
            chromeHub.GradientOrigin = new Point(0.32, 0.30);
            chromeHub.GradientStops.Add(new GradientStop(Color.FromRgb(248, 250, 255), 0.0));
            chromeHub.GradientStops.Add(new GradientStop(Color.FromRgb(148, 158, 174), 0.55));
            chromeHub.GradientStops.Add(new GradientStop(Color.FromRgb(58, 64, 76), 1.0));
            chromeHub.Freeze();
            _chromeHubBrush = chromeHub;

            // Turned walnut / mahogany 3D wooden crank handle
            RadialGradientBrush woodKnob = new RadialGradientBrush();
            woodKnob.GradientOrigin = new Point(0.32, 0.28);
            woodKnob.GradientStops.Add(new GradientStop(Color.FromRgb(220, 146, 94), 0.0));
            woodKnob.GradientStops.Add(new GradientStop(Color.FromRgb(138, 68, 32), 0.54));
            woodKnob.GradientStops.Add(new GradientStop(Color.FromRgb(64, 26, 10), 1.0));
            woodKnob.Freeze();
            _woodKnobBrush = woodKnob;

            _depthShadeBrush1 = MakeBrush(Color.FromArgb(30, 6, 9, 16));
            _depthShadeBrush2 = MakeBrush(Color.FromArgb(56, 6, 9, 16));
            _pinBgBrush = MakeBrush(Color.FromArgb(190, 34, 39, 48));
            _pinHoverBrush = MakeBrush(Color.FromArgb(240, 66, 76, 94));
            _tipBgBrush = MakeBrush(Color.FromArgb(228, 18, 21, 28));

            // 3D Wire pens (back vs front metallic sheen)
            _backWirePen = MakePen(Color.FromArgb(118, 124, 134, 150), 1.15);
            _backEquatorPen = MakePen(Color.FromArgb(145, 164, 136, 88), 2.0);

            _frontWireDarkPen = MakePen(Color.FromArgb(215, 76, 84, 98), 2.15);
            _frontWireBrightPen = MakePen(Color.FromArgb(235, 232, 240, 252), 0.95);

            _frontEquatorDarkPen = MakePen(Color.FromArgb(235, 96, 70, 30), 3.4);
            _frontEquatorGoldPen = MakePen(Color.FromArgb(248, 248, 216, 148), 1.5);

            _ribBackPen = MakePen(Color.FromArgb(145, 150, 120, 72), 3.4);
            _ribFrontDarkPen = MakePen(Color.FromArgb(230, 112, 82, 36), 4.8);
            _ribFrontGoldPen = MakePen(Color.FromArgb(245, 246, 212, 142), 2.1);

            _catchCupBackPen = MakePen(Color.FromArgb(180, 188, 148, 78), 2.6);
            _catchCupFrontPen = MakePen(Color.FromArgb(250, 255, 224, 150), 3.0);

            // 3D Tubular Stainless-Steel Stand & Chrome Dual-Rail Pens
            _standTubeShadowPen = MakePen(Color.FromArgb(115, 0, 0, 0), 11.5);
            _standTubeBodyPen = MakePen(Color.FromRgb(86, 94, 108), 8.2);
            _standTubeSpecPen = MakePen(Color.FromRgb(228, 236, 248), 2.4);

            _railRodDarkPen = MakePen(Color.FromArgb(235, 68, 76, 90), 4.4);
            _railRodSpecPen = MakePen(Color.FromArgb(245, 234, 242, 255), 1.45);

            _crankArmDarkPen = MakePen(Color.FromRgb(78, 86, 98), 7.5);
            _crankArmSpecPen = MakePen(Color.FromRgb(236, 242, 252), 2.3);

            _baseRimPen = MakePen(Color.FromArgb(165, 204, 176, 122), 1.3);
            _redDividerPen = MakePen(Color.FromArgb(150, 224, 82, 96), 1.8);
            _blueDividerPen = MakePen(Color.FromArgb(180, 82, 160, 255), 2.0);
            _pinBorderPen = MakePen(Color.FromArgb(155, 214, 194, 152), 1.0);

            // Ultra-minimal metallic pin controls integrated neatly inside the lower-right bevel of the base plinth
            AddPin("reset", "↻", "重置装球 (33红+16蓝)", 324.0, 449.0);
            AddPin("copy", "⧉", "复制开奖号码", 350.0, 449.0);
            AddPin("close", "×", "关闭桌宠", 376.0, 449.0);
        }

        private void AddPin(string id, string sym, string tip, double x, double y)
        {
            MicroPinButton b = new MicroPinButton();
            b.Id = id;
            b.Symbol = sym;
            b.Tooltip = tip;
            b.Center = new Point(x, y);
            b.Radius = 10.5;
            MicroPins.Add(b);
        }

        public string HitTestPin(Point pt)
        {
            for (int i = 0; i < MicroPins.Count; i++)
            {
                double dx = pt.X - MicroPins[i].Center.X;
                double dy = pt.Y - MicroPins[i].Center.Y;
                if (dx * dx + dy * dy <= (MicroPins[i].Radius + 2.5) * (MicroPins[i].Radius + 2.5))
                {
                    return MicroPins[i].Id;
                }
            }
            return null;
        }

        private static SolidColorBrush MakeBrush(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static Pen MakePen(Color c, double w)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            Pen p = new Pen(b, w);
            p.StartLineCap = PenLineCap.Round;
            p.EndLineCap = PenLineCap.Round;
            p.LineJoin = PenLineJoin.Round;
            p.Freeze();
            return p;
        }

        public void Render(
            DrawingContext dc,
            PhysicsDrumEngine engine,
            bool isMouseOverWindow,
            string hoveredPinId)
        {
            // 0. Soft realistic desktop ground contact shadow beneath base stand
            if (Atlas.ContactShadow != null)
            {
                dc.DrawImage(Atlas.ContactShadow, new Rect(22, 412, 376, 62));
            }

            // 1. Draggable Stand Hit Envelope (invisible alpha=6/255 connecting stand & tray for smooth window dragging outside cage)
            dc.DrawRoundedRectangle(_standHitFillBrush, null, new Rect(24, 305, 376, 172), 24, 24);

            // 2. Rear 3D Tubular Steel Yoke Arm & Rear Axle Bearing (behind the 3D cage!)
            DrawRearStandArm(dc);

            // 3. Subtle 3D Spherical Cage Interior Hit-Volume & Back Hemisphere Wires (depthZ > 0)
            dc.DrawEllipse(_cageHitFillBrush, null,
                new Point(PhysicsDrumEngine.CageCenterX, PhysicsDrumEngine.CageCenterY),
                PhysicsDrumEngine.CageRadius + 2.0, PhysicsDrumEngine.CageRadius + 2.0);

            Draw3DCageHemisphere(dc, engine, true);

            // 4. 3D Depth-Sorted Ray-Traced Glossy Resin Lottery Balls (Back-to-Front, ZERO self-rotation!)
            DrawDepthSorted3DBalls(dc, engine);

            // 5. Front Hemisphere 3D Specular Steel & Brass Wires + Catch Ring (depthZ <= 0, IN FRONT of balls!)
            Draw3DCageHemisphere(dc, engine, false);

            // 6. Front 3D Tubular Steel Yoke Arm, Front Axle Bearing & 3D Wooden Hand-Crank Handle
            DrawFrontStandAnd3DCrank(dc, engine);

            // 7. 3D Curved Dual-Rod Stainless-Steel Chute & 6+1 Ball Display Plinth + Rolling/Settled 3D Balls
            Draw3DChromeChuteAndTray(dc, engine, isMouseOverWindow, hoveredPinId);
        }

        private void DrawRearStandArm(DrawingContext dc)
        {
            // Rear axle at (0, 0, +CageRadius + 8) curving down to rear base foot
            double ax, ay, sc, dz;
            PhysicsDrumEngine.Project3D(0.0, 0.0, PhysicsDrumEngine.CageRadius + 10.0, out ax, out ay, out sc, out dz);

            StreamGeometry rearArm = new StreamGeometry();
            using (StreamGeometryContext ctx = rearArm.Open())
            {
                ctx.BeginFigure(new Point(ax, ay), false, false);
                ctx.BezierTo(
                    new Point(ax - 95.0, ay + 18.0),
                    new Point(68.0, 305.0),
                    new Point(96.0, 408.0),
                    true, true);
            }
            rearArm.Freeze();

            dc.DrawGeometry(null, _standTubeBodyPen, rearArm);
            dc.DrawEllipse(_chromeHubBrush, null, new Point(ax, ay), 10.5 * sc, 10.5 * sc);
            dc.DrawEllipse(_chromeHubBrush, null, new Point(96.0, 408.0), 7.5, 4.2);
        }

        private void DrawFrontStandAnd3DCrank(DrawingContext dc, PhysicsDrumEngine engine)
        {
            // Front-left support arm curving from front axle (0, 0, -CageRadius - 10) down to base plinth
            double fx, fy, fsc, fdz;
            PhysicsDrumEngine.Project3D(0.0, 0.0, -PhysicsDrumEngine.CageRadius - 8.0, out fx, out fy, out fsc, out fdz);

            // Right support pillar under the right crank bearing (CageRadius + 12, 0, 0)
            double rx, ry, rsc, rdz;
            PhysicsDrumEngine.Project3D(PhysicsDrumEngine.CageRadius + 10.0, 0.0, 0.0, out rx, out ry, out rsc, out rdz);

            double lx, ly, lsc, ldz;
            PhysicsDrumEngine.Project3D(-PhysicsDrumEngine.CageRadius - 10.0, 0.0, 0.0, out lx, out ly, out lsc, out ldz);

            StreamGeometry cradleU = new StreamGeometry();
            using (StreamGeometryContext ctx = cradleU.Open())
            {
                ctx.BeginFigure(new Point(lx, ly), false, false);
                ctx.BezierTo(
                    new Point(lx - 18.0, ly + 145.0),
                    new Point(108.0, 378.0),
                    new Point(152.0, 408.0),
                    true, true);

                ctx.BeginFigure(new Point(rx, ry), false, false);
                ctx.BezierTo(
                    new Point(rx + 18.0, ry + 145.0),
                    new Point(302.0, 378.0),
                    new Point(258.0, 408.0),
                    true, true);
            }
            cradleU.Freeze();

            dc.DrawGeometry(null, _standTubeShadowPen, cradleU);
            dc.DrawGeometry(null, _standTubeBodyPen, cradleU);
            dc.DrawGeometry(null, _standTubeSpecPen, cradleU);
            // Welded 3D chrome mounting flanges onto base plinth
            dc.DrawEllipse(_chromeHubBrush, null, new Point(152.0, 408.0), 8.5, 4.5);
            dc.DrawEllipse(_chromeHubBrush, null, new Point(258.0, 408.0), 8.5, 4.5);

            // Left & Right 3D Brushed-Brass Axle Bearings
            dc.DrawEllipse(_brassHubBrush, null, new Point(lx, ly), 9.5 * lsc, 12.0 * lsc);
            dc.DrawEllipse(_brassHubBrush, null, new Point(rx, ry), 10.5 * rsc, 13.0 * rsc);

            // Front Center Brass Collar on Wire Sphere
            dc.DrawEllipse(_brassHubBrush, null, new Point(fx, fy), 11.5 * fsc, 11.5 * fsc);
            dc.DrawEllipse(_chromeHubBrush, null, new Point(fx, fy), 5.2 * fsc, 5.2 * fsc);

            // 3D Hand-Crank Arm & Turned Wooden Handle on Right Bearing!
            double crankR = 36.0;
            double ang = engine.WheelAngle;
            double shaftX, shaftY, ssc, sdz;
            PhysicsDrumEngine.Project3D(PhysicsDrumEngine.CageRadius + 22.0, 0.0, 0.0, out shaftX, out shaftY, out ssc, out sdz);

            double armEndX, armEndY, asc, adz;
            PhysicsDrumEngine.Project3D(PhysicsDrumEngine.CageRadius + 22.0, Math.Sin(ang) * crankR, Math.Cos(ang) * crankR, out armEndX, out armEndY, out asc, out adz);

            double knobTipX, knobTipY, ksc, kdz;
            PhysicsDrumEngine.Project3D(PhysicsDrumEngine.CageRadius + 46.0, Math.Sin(ang) * crankR, Math.Cos(ang) * crankR, out knobTipX, out knobTipY, out ksc, out kdz);

            // Horizontal axle stub
            dc.DrawLine(_crankArmDarkPen, new Point(rx, ry), new Point(shaftX, shaftY));
            dc.DrawLine(_crankArmSpecPen, new Point(rx, ry - 1.2), new Point(shaftX, shaftY - 1.2));

            // Rotating crank arm
            dc.DrawLine(_crankArmDarkPen, new Point(shaftX, shaftY), new Point(armEndX, armEndY));
            dc.DrawLine(_crankArmSpecPen, new Point(shaftX - 0.8, shaftY - 0.8), new Point(armEndX - 0.8, armEndY - 0.8));

            // 3D Turned Walnut Wooden Handle Grip protruding outward in X!
            Pen woodGripPen = MakePen(Color.FromRgb(126, 60, 26), 11.5 * ksc);
            Pen woodHiPen = MakePen(Color.FromRgb(212, 138, 86), 3.6 * ksc);
            dc.DrawLine(woodGripPen, new Point(armEndX, armEndY), new Point(knobTipX, knobTipY));
            dc.DrawLine(woodHiPen, new Point(armEndX, armEndY - 2.0 * ksc), new Point(knobTipX, knobTipY - 2.0 * ksc));
            dc.DrawEllipse(_woodKnobBrush, null, new Point(knobTipX, knobTipY), 7.5 * ksc, 7.5 * ksc);
            dc.DrawEllipse(_brassHubBrush, null, new Point(knobTipX, knobTipY), 3.0 * ksc, 3.0 * ksc);
        }

        private void Draw3DCageHemisphere(DrawingContext dc, PhysicsDrumEngine engine, bool backHalf)
        {
            double R = PhysicsDrumEngine.CageRadius;
            double ang0 = engine.WheelAngle;

            // 1. 12 Rotating Longitudinal Wire Meridians (spanning from front pole Z=-R to back pole Z=+R)
            const int Meridians = 12;
            const int Segs = 20;
            for (int m = 0; m < Meridians; m++)
            {
                double theta = ang0 + m * (Math.PI * 2.0 / Meridians);
                double cosT = Math.Cos(theta);
                double sinT = Math.Sin(theta);

                for (int s = 0; s < Segs; s++)
                {
                    // phi from 0 (front pole Z=-R) to PI (back pole Z=+R)
                    double phi1 = (s / (double)Segs) * Math.PI;
                    double phi2 = ((s + 1) / (double)Segs) * Math.PI;

                    double rxy1 = Math.Sin(phi1) * R;
                    double z1 = -Math.Cos(phi1) * R;
                    double rxy2 = Math.Sin(phi2) * R;
                    double z2 = -Math.Cos(phi2) * R;

                    double sx1, sy1, sc1, dz1;
                    double sx2, sy2, sc2, dz2;
                    PhysicsDrumEngine.Project3D(cosT * rxy1, sinT * rxy1, z1, out sx1, out sy1, out sc1, out dz1);
                    PhysicsDrumEngine.Project3D(cosT * rxy2, sinT * rxy2, z2, out sx2, out sy2, out sc2, out dz2);

                    double midDz = (dz1 + dz2) * 0.5;
                    bool isBack = (midDz > 0.0);
                    if (isBack != backHalf) continue;

                    Point p1 = new Point(sx1, sy1);
                    Point p2 = new Point(sx2, sy2);
                    if (backHalf)
                    {
                        dc.DrawLine(_backWirePen, p1, p2);
                    }
                    else
                    {
                        dc.DrawLine(_frontWireDarkPen, p1, p2);
                        dc.DrawLine(_frontWireBrightPen, new Point(sx1 - 0.4, sy1 - 0.4), new Point(sx2 - 0.4, sy2 - 0.4));
                    }
                }
            }

            // 2. 5 Latitudinal 3D Hoop Rings parallel to XY plane at Z = [-82, -44, 0 (Brass Equator!), +44, +82]
            double[] hoopZs = new double[] { -82.0, -44.0, 0.0, 44.0, 82.0 };
            const int HoopSegs = 32;
            for (int h = 0; h < hoopZs.Length; h++)
            {
                double hz = hoopZs[h];
                double hr = Math.Sqrt(Math.Max(1.0, R * R - hz * hz));
                bool isEquator = (h == 2);

                for (int s = 0; s < HoopSegs; s++)
                {
                    double a1 = ang0 + (s / (double)HoopSegs) * Math.PI * 2.0;
                    double a2 = ang0 + ((s + 1) / (double)HoopSegs) * Math.PI * 2.0;

                    // Leave physical exit mouth opening on the equator ring right at the Catch Cup (a == ang0)!
                    if (isEquator && (s == 0 || s == HoopSegs - 1)) continue;

                    double sx1, sy1, sc1, dz1;
                    double sx2, sy2, sc2, dz2;
                    PhysicsDrumEngine.Project3D(Math.Cos(a1) * hr, Math.Sin(a1) * hr, hz, out sx1, out sy1, out sc1, out dz1);
                    PhysicsDrumEngine.Project3D(Math.Cos(a2) * hr, Math.Sin(a2) * hr, hz, out sx2, out sy2, out sc2, out dz2);

                    bool isBack = ((dz1 + dz2) * 0.5 > 0.0);
                    if (isBack != backHalf) continue;

                    Point p1 = new Point(sx1, sy1);
                    Point p2 = new Point(sx2, sy2);
                    if (backHalf)
                    {
                        dc.DrawLine(isEquator ? _backEquatorPen : _backWirePen, p1, p2);
                    }
                    else if (isEquator)
                    {
                        dc.DrawLine(_frontEquatorDarkPen, p1, p2);
                        dc.DrawLine(_frontEquatorGoldPen, p1, p2);
                    }
                    else
                    {
                        dc.DrawLine(_frontWireDarkPen, p1, p2);
                        dc.DrawLine(_frontWireBrightPen, p1, p2);
                    }
                }
            }

            // 3. 4 Internal 3D Brushed-Brass Lifter Ribs spanning front-to-back inside the cage
            for (int rIdx = 0; rIdx < 4; rIdx++)
            {
                double rAng = ang0 + (rIdx + 0.5) * (Math.PI * 0.5);
                double cosR = Math.Cos(rAng);
                double sinR = Math.Sin(rAng);
                double innerR = R - 26.0;

                // Front half of rib (Z: -78 .. 0) vs Back half of rib (Z: 0 .. +78)
                double zStart = backHalf ? 0.0 : -78.0;
                double zEnd = backHalf ? 78.0 : 0.0;

                double sx1, sy1, sc1, dz1;
                double sx2, sy2, sc2, dz2;
                PhysicsDrumEngine.Project3D(cosR * innerR, sinR * innerR, zStart, out sx1, out sy1, out sc1, out dz1);
                PhysicsDrumEngine.Project3D(cosR * innerR, sinR * innerR, zEnd, out sx2, out sy2, out sc2, out dz2);

                if (backHalf)
                {
                    dc.DrawLine(_ribBackPen, new Point(sx1, sy1), new Point(sx2, sy2));
                }
                else
                {
                    dc.DrawLine(_ribFrontDarkPen, new Point(sx1, sy1), new Point(sx2, sy2));
                    dc.DrawLine(_ribFrontGoldPen, new Point(sx1, sy1), new Point(sx2, sy2));
                }
            }

            // 4. 3D Rotating Single-Ball Brass Catch Ring mounted on the cage equator at WheelAngle!
            double cupCenterR = R - PhysicsDrumEngine.BallRadius3D;
            double cupX = Math.Cos(ang0) * cupCenterR;
            double cupY = Math.Sin(ang0) * cupCenterR;
            double csx, csy, csc, cdz;
            PhysicsDrumEngine.Project3D(cupX, cupY, 0.0, out csx, out csy, out csc, out cdz);
            bool cupInBack = (cdz > 0.0);
            if (cupInBack == backHalf)
            {
                double ringRad = (PhysicsDrumEngine.BallRadius3D + 3.2) * csc;
                dc.DrawEllipse(null, backHalf ? _catchCupBackPen : _catchCupFrontPen, new Point(csx, csy), ringRad, ringRad);
            }
        }

        private void DrawDepthSorted3DBalls(DrawingContext dc, PhysicsDrumEngine engine)
        {
            _sortList.Clear();
            for (int i = 0; i < engine.ActiveBalls.Count; i++)
            {
                Ball3D b = engine.ActiveBalls[i];
                ProjectedBall pb = new ProjectedBall();
                pb.Ball = b;
                PhysicsDrumEngine.Project3D(b.X, b.Y, b.Z, out pb.Sx, out pb.Sy, out pb.Scale, out pb.DepthZ);
                _sortList.Add(pb);
            }

            // Painter's sort: largest DepthZ (deepest into screen) rendered FIRST, smallest DepthZ (closest to viewer) rendered LAST!
            _sortList.Sort(delegate(ProjectedBall a, ProjectedBall b)
            {
                return b.DepthZ.CompareTo(a.DepthZ);
            });

            for (int i = 0; i < _sortList.Count; i++)
            {
                ProjectedBall pb = _sortList[i];
                Ball3D b = pb.Ball;
                double drawR = b.Radius * pb.Scale * 1.06; // Match baked 0.468 sphere margin in 96x96 texture
                Rect imgRect = new Rect(pb.Sx - drawR, pb.Sy - drawR, drawR * 2.0, drawR * 2.0);

                // Subtle contact shadow offset down-right
                if (Atlas.ContactShadow != null)
                {
                    dc.DrawImage(Atlas.ContactShadow, new Rect(pb.Sx - drawR * 0.9, pb.Sy - drawR * 0.72, drawR * 1.9, drawR * 1.9));
                }

                BitmapSource sprite = b.IsBlue
                    ? Atlas.BlueBalls[Math.Max(1, Math.Min(16, b.Number))]
                    : Atlas.RedBalls[Math.Max(1, Math.Min(33, b.Number))];

                if (sprite != null)
                {
                    dc.DrawImage(sprite, imgRect);
                }

                // Subtle 3D atmospheric depth shading on balls far in the back hemisphere
                if (pb.DepthZ > 52.0)
                {
                    dc.DrawEllipse(_depthShadeBrush2, null, new Point(pb.Sx, pb.Sy), drawR * 0.94, drawR * 0.94);
                }
                else if (pb.DepthZ > 18.0)
                {
                    dc.DrawEllipse(_depthShadeBrush1, null, new Point(pb.Sx, pb.Sy), drawR * 0.94, drawR * 0.94);
                }
            }
        }

        private void Draw3DChromeChuteAndTray(
            DrawingContext dc,
            PhysicsDrumEngine engine,
            bool isMouseOverWindow,
            string hoveredPinId)
        {
            double ex, ey;
            PhysicsDrumEngine.GetExitPortScreenPos(out ex, out ey);
            double railY = PhysicsDrumEngine.TrayRailY;

            // 1. Compact Sleek Brushed-Metal Base Plinth beneath the 3D Ball Rail (Draggable!)
            Rect plinthRect = new Rect(30.0, railY - 10.0, 368.0, 62.0);
            dc.DrawRoundedRectangle(_basePlateBrush, _baseRimPen, plinthRect, 18.0, 18.0);

            // 2. Curved 3D Dual-Rod Stainless-Steel Chute from 4-o'clock Cage Exit Port down onto Display Rail
            for (int rod = 0; rod < 2; rod++)
            {
                // Twin parallel 3D chrome rails separated vertically by 9px for 3D perspective depth!
                double dy = (rod == 0) ? -3.0 : 8.5;
                StreamGeometry railGeo = new StreamGeometry();
                using (StreamGeometryContext ctx = railGeo.Open())
                {
                    ctx.BeginFigure(new Point(ex, ey + dy), false, false);
                    ctx.QuadraticBezierTo(
                        new Point(394.0, 326.0 + dy),
                        new Point(386.0, railY + dy),
                        true, true);
                    ctx.LineTo(new Point(38.0, railY + dy), true, true);
                }
                railGeo.Freeze();

                dc.DrawGeometry(null, _railRodDarkPen, railGeo);
                dc.DrawGeometry(null, _railRodSpecPen, railGeo);
            }

            // Brass Exit Port Ring Collar on 4-o'clock Outer Guard Chute
            dc.DrawEllipse(null, _frontEquatorDarkPen, new Point(ex, ey), 17.5, 17.5);
            dc.DrawEllipse(null, _frontEquatorGoldPen, new Point(ex, ey), 17.5, 17.5);

            // Subtle realistic metallic cradle notches along the rail for 6 Red Slots + 1 Blue Slot
            for (int k = 0; k < 7; k++)
            {
                double sx = PhysicsDrumEngine.GetTraySlotX(k);
                Pen notchPen = (k == 6) ? _blueDividerPen : _redDividerPen;
                dc.DrawEllipse(MakeBrush(Color.FromArgb(65, 10, 12, 18)), notchPen, new Point(sx, railY + 2.5), 14.5, 6.2);
            }

            // Tiny brushed-brass separator stud between Red #6 and Blue #1
            dc.DrawEllipse(_brassHubBrush, null, new Point(320.0, railY + 2.5), 3.6, 3.6);

            // 3. Render Physical Rolling & Settled 3D Photorealistic Balls on the Chrome Rail!
            for (int i = 0; i < engine.RailBalls.Count; i++)
            {
                RailBall rb = engine.RailBalls[i];
                double rDraw = 18.2;
                if (Atlas.ContactShadow != null)
                {
                    dc.DrawImage(Atlas.ContactShadow, new Rect(rb.ScreenX - rDraw * 0.9, rb.ScreenY - rDraw * 0.55, rDraw * 1.85, rDraw * 1.65));
                }

                BitmapSource sprite = rb.IsBlue
                    ? Atlas.BlueBalls[Math.Max(1, Math.Min(16, rb.Number))]
                    : Atlas.RedBalls[Math.Max(1, Math.Min(33, rb.Number))];

                if (sprite != null)
                {
                    dc.DrawImage(sprite, new Rect(rb.ScreenX - rDraw, rb.ScreenY - rDraw, rDraw * 2.0, rDraw * 2.0));
                }
            }

            // 4. Ultra-Lightweight Hover-Reveal Micro Metallic Pins (Reset / Copy / Close)
            double pinOpacity = isMouseOverWindow ? 1.0 : 0.22;
            dc.PushOpacity(pinOpacity);
            MicroPinButton hoveredPin = null;
            for (int i = 0; i < MicroPins.Count; i++)
            {
                MicroPinButton p = MicroPins[i];
                bool isHov = (p.Id == hoveredPinId);
                if (isHov) hoveredPin = p;

                dc.DrawEllipse(isHov ? _pinHoverBrush : _pinBgBrush, _pinBorderPen, p.Center, p.Radius, p.Radius);
                FormattedText ft = new FormattedText(
                    p.Symbol,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    _pinFont,
                    11.0,
                    MakeBrush(Color.FromRgb(238, 232, 220)),
                    1.25);
                dc.DrawText(ft, new Point(p.Center.X - ft.Width * 0.5, p.Center.Y - ft.Height * 0.5 - 0.5));
            }
            dc.Pop();

            // Minimal micro tooltip only when hovering a pin button
            if (hoveredPin != null)
            {
                FormattedText tip = new FormattedText(
                    hoveredPin.Tooltip,
                    CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    _pinFont,
                    10.2,
                    MakeBrush(Color.FromRgb(242, 236, 224)),
                    1.25);
                Rect tr = new Rect(hoveredPin.Center.X - tip.Width - 8.0, hoveredPin.Center.Y - 30.0, tip.Width + 14.0, 20.0);
                dc.DrawRoundedRectangle(_tipBgBrush, _pinBorderPen, tr, 6.0, 6.0);
                dc.DrawText(tip, new Point(tr.X + 7.0, tr.Y + (tr.Height - tip.Height) * 0.5));
            }
        }
    }
}
