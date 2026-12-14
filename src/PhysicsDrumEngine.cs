using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace SsqLottoPet
{
    public enum LottoPhase
    {
        RedStage = 0,       // 33 Red balls (01..33) in 3D cage; shake out 6 physically (manual OR auto!)
        SwitchingBlue = 1,  // Brief 0.45s physical hopper drop of 16 Blue balls (01..16)
        BlueStage = 2,      // 16 Blue balls (01..16) in 3D cage; shake out 1 physically (manual OR auto!)
        Completed = 3       // All 6 Red + 1 Blue physically drawn!
    }

    public sealed class Ball3D
    {
        public int Number;          // Red: 1..33, Blue: 1..16
        public bool IsBlue;
        public double X;            // Cage-centered 3D coordinates (X right, Y down, Z into screen)
        public double Y;
        public double Z;
        public double Vx;
        public double Vy;
        public double Vz;
        public double Radius;
        public bool InCatchCup;     // True while physically riding inside the cage's 1-ball catch pocket
        public double LastClackAt;
    }

    public sealed class RailBall
    {
        public int Number;
        public bool IsBlue;
        public int DrawOrder;       // 1..6 for red, 7 for blue
        public int SlotIndex;       // 0..5 for red, 6 for blue
        public double S;            // Physical arc-length position along external 3D metal rail (0 .. TargetS)
        public double Vs;           // Tangential rolling speed along rail (px/s)
        public double TargetS;
        public bool Settled;
        public double ScreenX;
        public double ScreenY;
        public double SortFromX;
        public double SortT;
    }

    public sealed class DrawResultRecord
    {
        public string TimeStr;
        public int[] RedSorted;
        public int Blue;

        public string FormatText()
        {
            string[] rs = new string[RedSorted.Length];
            for (int i = 0; i < RedSorted.Length; i++) rs[i] = RedSorted[i].ToString("D2");
            return string.Format("红球 {0} + 蓝球 {1:D2}", string.Join(" ", rs), Blue);
        }
    }

    public struct CollisionSoundEvent
    {
        public double Intensity;    // 0..1
        public int VariantSeed;
    }

    /// <summary>
    /// True 3D Spherical Wire-Cage Rigid-Body Physics Engine.
    /// Zero predetermined winning numbers, zero timers/suction: balls move in 3D (X,Y,Z),
    /// collide with 3D internal lifter ribs and each other, get knocked into the cage's rotating
    /// 1-ball physical catch ring, and drop onto the external curved chrome rail at the exit chute!
    /// Works identically whether manually cranked with mouse OR double-clicked for continuous motor spin.
    /// </summary>
    public sealed class PhysicsDrumEngine
    {
        // Compact, lightweight 3D desktop pet canvas (420 x 490)
        public const double CanvasWidth = 420.0;
        public const double CanvasHeight = 490.0;

        // 3D Cage center on screen & spherical radius
        public const double CageCenterX = 206.0;
        public const double CageCenterY = 196.0;
        public const double CageRadius = 114.0;
        public const double WheelHitRadius = 142.0; // Includes outer 3D crank handle sweep

        // Perspective projection parameters for 3D cage & balls
        public const double CamFov = 540.0;
        public const double CamDist = 540.0;
        public const double ViewYaw = 0.24;   // ~13.8 deg 3D studio angle so hoops & axle have rich 3D depth
        public const double ViewPitch = 0.13; // ~7.5 deg downward studio perspective

        // Ball physical radius in 3D cage units
        public const double BallRadius3D = 14.2;
        public const double Gravity = 980.0;

        // Exit port angle on right-lower rim (~32 deg below horizontal right)
        public const double ExitPortAngle = 0.56;

        // Bottom 3D Chrome Display Rail Y
        public const double TrayRailY = 414.0;

        public LottoPhase Phase { get; private set; }
        public bool AutoMotorRunning { get; private set; }
        public bool IsUserDraggingWheel { get; private set; }

        public double WheelAngle { get; private set; }
        public double WheelOmega { get; private set; }
        public double TimeElapsed { get; private set; }

        public readonly List<Ball3D> ActiveBalls = new List<Ball3D>(36);
        public readonly List<RailBall> RailBalls = new List<RailBall>(8);
        public readonly List<DrawResultRecord> History = new List<DrawResultRecord>(20);
        public readonly List<CollisionSoundEvent> FrameClacks = new List<CollisionSoundEvent>(8);

        private readonly RNGCryptoServiceProvider _rng = new RNGCryptoServiceProvider();
        private readonly byte[] _rngBytes = new byte[4];

        private Ball3D _cuppedBall;
        private bool _cupArmed = true;        // Re-arms once cup rotates away from exit port so 1 ball per pass max
        private double _switchBlueTimer;
        private double _autoSpinDir = 1.0;
        private double _shakeAx;
        private double _shakeAy;
        private bool _redsSorted;

        public PhysicsDrumEngine()
        {
            ResetNewGame();
        }

        private double NextRand01()
        {
            _rng.GetBytes(_rngBytes);
            uint v = BitConverter.ToUInt32(_rngBytes, 0);
            return v / (double)uint.MaxValue;
        }

        private double RandRange(double a, double b)
        {
            return a + NextRand01() * (b - a);
        }

        public static double GetTraySlotX(int slotIndex)
        {
            // 6 Red slots + small divider gap + 1 Blue slot along sleek 3D dual-rod chrome tray
            if (slotIndex < 6)
            {
                return 56.0 + slotIndex * 45.0; // 56, 101, 146, 191, 236, 281
            }
            return 358.0; // Blue ball slot
        }

        public static void Project3D(double x, double y, double z, out double sx, out double sy, out double scale, out double depthZ)
        {
            // Apply subtle 3D studio yaw & pitch so the spherical wire cage looks genuinely 3D
            double cosY = Math.Cos(ViewYaw), sinY = Math.Sin(ViewYaw);
            double cosP = Math.Cos(ViewPitch), sinP = Math.Sin(ViewPitch);

            double x1 = x * cosY + z * sinY;
            double z1 = -x * sinY + z * cosY;

            double y2 = y * cosP - z1 * sinP;
            double z2 = y * sinP + z1 * cosP;

            depthZ = z2;
            double denom = Math.Max(140.0, CamDist + z2);
            scale = CamFov / denom;
            sx = CageCenterX + x1 * scale;
            sy = CageCenterY + y2 * scale;
        }

        public void ResetNewGame()
        {
            AutoMotorRunning = false;
            Phase = LottoPhase.RedStage;
            WheelOmega = 0.0;
            _cuppedBall = null;
            _cupArmed = true;
            _redsSorted = false;
            RailBalls.Clear();
            SpawnBallsIn3DCage(false);
        }

        public void ToggleManualPreviewPool()
        {
            if (AutoMotorRunning) return;
            bool makeBlue = (Phase != LottoPhase.BlueStage || ActiveBalls.Count == 0 || !ActiveBalls[0].IsBlue);
            AutoMotorRunning = false;
            _cuppedBall = null;
            _cupArmed = true;
            if (makeBlue && CountRedInRack() == 0)
            {
                // Pure manual 16-blue preview/draw or reset back to 33-red
                RailBalls.Clear();
                Phase = LottoPhase.BlueStage;
                SpawnBallsIn3DCage(true);
            }
            else
            {
                ResetNewGame();
            }
        }

        private void SpawnBallsIn3DCage(bool isBlue)
        {
            ActiveBalls.Clear();
            _cuppedBall = null;
            int count = isBlue ? 16 : 33;

            // Unbiased initial spatial placement order (winning balls are NOT chosen here — only initial 3D coordinates!)
            int[] nums = new int[count];
            for (int i = 0; i < count; i++) nums[i] = i + 1;
            for (int i = count - 1; i > 0; i--)
            {
                int j = (int)(NextRand01() * (i + 1));
                if (j > i) j = i;
                int t = nums[i]; nums[i] = nums[j]; nums[j] = t;
            }

            double sp = BallRadius3D * 2.12;
            for (int i = 0; i < count; i++)
            {
                int layerY = i / 9;
                int rem = i % 9;
                int gx = (rem % 3) - 1;
                int gz = (rem / 3) - 1;

                double px = gx * sp + RandRange(-3.0, 3.0);
                double py = (isBlue ? -35.0 : 28.0) - layerY * (sp * 0.88) + RandRange(-2.5, 2.5);
                double pz = gz * sp + RandRange(-3.0, 3.0);

                double d = Math.Sqrt(px * px + py * py + pz * pz);
                double maxR = CageRadius - BallRadius3D - 6.0;
                if (d > maxR && d > 0.001)
                {
                    px = (px / d) * maxR;
                    py = (py / d) * maxR;
                    pz = (pz / d) * maxR;
                }

                Ball3D b = new Ball3D();
                b.Number = nums[i];
                b.IsBlue = isBlue;
                b.X = px;
                b.Y = py;
                b.Z = pz;
                b.Vx = RandRange(-50.0, 50.0);
                b.Vy = isBlue ? RandRange(40.0, 140.0) : RandRange(-20.0, 30.0);
                b.Vz = RandRange(-50.0, 50.0);
                b.Radius = BallRadius3D;
                b.InCatchCup = false;
                b.LastClackAt = -1.0;
                ActiveBalls.Add(b);
            }
        }

        /// <summary>
        /// Double-click on cage: continuously spin cage until all remaining winning numbers (up to 6 Red + 1 Blue) physically tumble out!
        /// If previous round already completed, resets 33 red balls and draws a fresh full 6+1 round.
        /// </summary>
        public void StartContinuousAutoRoll()
        {
            IsUserDraggingWheel = false;
            if (Phase == LottoPhase.Completed || (Phase == LottoPhase.BlueStage && CountRedInRack() < 6))
            {
                ResetNewGame();
            }

            AutoMotorRunning = true;
            _autoSpinDir = (Math.Abs(WheelOmega) > 0.4) ? Math.Sign(WheelOmega) : 1.0;
            if (Math.Abs(WheelOmega) < 2.2 || Math.Abs(WheelOmega) > 3.6)
            {
                WheelOmega = _autoSpinDir * 2.75;
            }
        }

        public void BeginManualCrank()
        {
            // Grabbing the cage manually even stops auto-motor if user wants to take over by hand, OR cranks directly!
            AutoMotorRunning = false;
            IsUserDraggingWheel = true;
        }

        public void UpdateManualCrank(double deltaAngle, double dt)
        {
            if (!IsUserDraggingWheel) return;
            if (deltaAngle > 0.50) deltaAngle = 0.50;
            if (deltaAngle < -0.50) deltaAngle = -0.50;

            WheelAngle += deltaAngle;
            double instOmega = deltaAngle / Math.Max(0.004, dt);
            instOmega = Math.Max(-15.0, Math.Min(15.0, instOmega));
            WheelOmega = WheelOmega * 0.38 + instOmega * 0.62;
        }

        public void EndManualCrank()
        {
            IsUserDraggingWheel = false;
        }

        public void ApplyWindowShake(double ax, double ay)
        {
            _shakeAx = Math.Max(-1600.0, Math.Min(1600.0, ax));
            _shakeAy = Math.Max(-1600.0, Math.Min(1600.0, ay));
        }

        public void GetCrankKnobScreenPos(out double kx, out double ky)
        {
            // 3D Hand-crank handle mounted on front-right axle crank arm
            double crankR = 36.0;
            double ang = WheelAngle;
            double lx = CageRadius + 24.0;
            double ly = Math.Sin(ang) * crankR;
            double lz = Math.Cos(ang) * crankR;
            double sc, dz;
            Project3D(lx, ly, lz, out kx, out ky, out sc, out dz);
        }

        public bool IsPointOnCageOrCrank(double sx, double sy)
        {
            double dx = sx - CageCenterX;
            double dy = sy - CageCenterY;
            if (dx * dx + dy * dy <= (CageRadius + 16.0) * (CageRadius + 16.0)) return true;

            double kx, ky;
            GetCrankKnobScreenPos(out kx, out ky);
            double dkx = sx - kx;
            double dky = sy - ky;
            return (dkx * dkx + dky * dky) <= 26.0 * 26.0;
        }

        private int CountRedInRack()
        {
            int c = 0;
            for (int i = 0; i < RailBalls.Count; i++) if (!RailBalls[i].IsBlue) c++;
            return c;
        }

        private bool HasBlueInRack()
        {
            for (int i = 0; i < RailBalls.Count; i++) if (RailBalls[i].IsBlue) return true;
            return false;
        }

        public void Step(double dt)
        {
            if (dt <= 0.0) return;
            if (dt > 0.04) dt = 0.04;
            TimeElapsed += dt;
            FrameClacks.Clear();

            // Handle automatic Red -> Blue pool reload once 6 Red balls have physically exited
            if (Phase == LottoPhase.SwitchingBlue)
            {
                _switchBlueTimer += dt;
                if (_switchBlueTimer >= 0.48)
                {
                    SpawnBallsIn3DCage(true);
                    Phase = LottoPhase.BlueStage;
                    _cupArmed = true;
                }
            }

            // Cage angular velocity dynamics
            if (AutoMotorRunning && Phase != LottoPhase.Completed)
            {
                // Sub-critical physical lottery tumbling speed (~2.75 rad/s < sqrt(g/R)=3.13 rad/s so balls cascade at ~11 o'clock instead of centrifuging!)
                double targetOmega = _autoSpinDir * (2.72 + 0.36 * Math.Sin(TimeElapsed * 2.4));
                WheelOmega += (targetOmega - WheelOmega) * Math.Min(1.0, dt * 5.5);
                WheelAngle += WheelOmega * dt;
            }
            else if (!IsUserDraggingWheel)
            {
                WheelAngle += WheelOmega * dt;
                WheelOmega *= Math.Exp(-1.55 * dt);
                if (Math.Abs(WheelOmega) < 0.012) WheelOmega = 0.0;
            }

            // 8x Sub-stepped 3D rigid-body collisions (480 Hz)
            const int SubSteps = 8;
            double subDt = dt / SubSteps;
            for (int s = 0; s < SubSteps; s++)
            {
                Step3DBalls(subDt);
            }

            _shakeAx *= Math.Exp(-14.0 * dt);
            _shakeAy *= Math.Exp(-14.0 * dt);

            StepExternalRailBalls(dt);
        }

        private static double AngleDiff(double a, double b)
        {
            double d = (a - b) % (Math.PI * 2.0);
            while (d > Math.PI) d -= Math.PI * 2.0;
            while (d < -Math.PI) d += Math.PI * 2.0;
            return d;
        }

        private void Step3DBalls(double dt)
        {
            int n = ActiveBalls.Count;
            if (n == 0) return;

            double omega = WheelOmega;
            double maxBallCenterR = CageRadius - BallRadius3D;

            // Physical position of the 1-Ball Rotary Catch Cup mounted on the rotating cage equator (Z = 0 plane)
            double cupAng = WheelAngle;
            double cupCos = Math.Cos(cupAng);
            double cupSin = Math.Sin(cupAng);
            double cupX = cupCos * maxBallCenterR;
            double cupY = cupSin * maxBallCenterR;
            double cupZ = 0.0;

            // Re-arm rotary airlock once catch cup rotates > 75 deg away from exit port
            if (!_cupArmed && Math.Abs(AngleDiff(cupAng, ExitPortAngle)) > 1.30)
            {
                _cupArmed = true;
            }

            // 4 Physical 3D Internal Lifter Ribs spanning across Z inside the rotating cage
            // Plus subtle V-angled guide wires on the rib edges that naturally deflect balls toward Z=0 equator
            const int RibCount = 4;
            const double RibHeight = 27.0;
            const double RibRadius = 4.2;

            // 1. Update forces, catch-cup carriage, lifter ribs & 3D spherical cage wall
            for (int i = 0; i < n; i++)
            {
                Ball3D b = ActiveBalls[i];

                if (b.InCatchCup)
                {
                    // Ball is physically cradled inside the rotating 1-ball catch ring along the cage wall!
                    b.X = cupX;
                    b.Y = cupY;
                    b.Z = cupZ;
                    b.Vx = -omega * cupY;
                    b.Vy = omega * cupX;
                    b.Vz = 0.0;

                    // If user stops cranking while cup is upside-down near the top (-150..-30 deg) with low centrifugal force,
                    // gravity pulls the ball back out of the open top of the cup into the cage!
                    double centripetal = omega * omega * maxBallCenterR;
                    if (cupSin < -0.35 && centripetal < Gravity * 0.42 && !IsUserDraggingWheel && !AutoMotorRunning)
                    {
                        b.InCatchCup = false;
                        _cuppedBall = null;
                        b.Vy += 45.0;
                        continue;
                    }

                    // Check if the rotating catch cup just aligned with the 4-o'clock physical exit chute!
                    bool canDrawNow = (Phase == LottoPhase.RedStage && CountRedInRack() < 6) ||
                                      (Phase == LottoPhase.BlueStage && !HasBlueInRack());

                    if (canDrawNow && _cupArmed && Math.Abs(AngleDiff(cupAng, ExitPortAngle)) < 0.28 && Math.Abs(omega) > 0.18)
                    {
                        EjectCuppedBallToExternalRail(i);
                        return; // ActiveBalls modified; exit sub-step cleanly
                    }
                    continue;
                }

                // Pure Newtonian 3D Gravity + Desktop Window-Shake Inertia
                b.Vx -= _shakeAx * 0.42 * dt;
                b.Vy += (Gravity - _shakeAy * 0.42) * dt;

                // Subtle air damping
                b.Vx *= (1.0 - 0.18 * dt);
                b.Vy *= (1.0 - 0.18 * dt);
                b.Vz *= (1.0 - 0.22 * dt);

                b.X += b.Vx * dt;
                b.Y += b.Vy * dt;
                b.Z += b.Vz * dt;

                // Collide with 4 rotating 3D internal lifter ribs (cylindrical bars spanning Z in [-82, +82], V-chevron angled toward Z=0)
                double hitDistRib = b.Radius + RibRadius;
                for (int rIdx = 0; rIdx < RibCount; rIdx++)
                {
                    // Offset ribs by 45 deg from catch cup so catch cup sits cleanly between ribs!
                    double rAng = WheelAngle + (rIdx + 0.5) * (Math.PI * 0.5);
                    double rCos = Math.Cos(rAng);
                    double rSin = Math.Sin(rAng);

                    // Radial projection of ball in XY plane onto this rib's radial vane [CageRadius - RibHeight .. CageRadius]
                    double projR = b.X * rCos + b.Y * rSin;
                    double minVaneR = CageRadius - RibHeight;
                    if (projR > minVaneR - hitDistRib)
                    {
                        double clampedR = Math.Max(minVaneR, Math.Min(CageRadius - 2.0, projR));
                        double clampedZ = Math.Max(-86.0, Math.Min(86.0, b.Z));
                        // Slight V-chevron bevel along Z so ribs naturally agitate balls across Z toward center plane
                        double chevronAngleOffset = -Math.Abs(clampedZ) * 0.0018 * Math.Sign(omega == 0 ? 1.0 : omega);
                        double effAng = rAng + chevronAngleOffset;
                        double cx = Math.Cos(effAng) * clampedR;
                        double cy = Math.Sin(effAng) * clampedR;
                        double cz = clampedZ;

                        double nx = b.X - cx;
                        double ny = b.Y - cy;
                        double nz = b.Z - cz;
                        double dSq = nx * nx + ny * ny + nz * nz;

                        if (dSq < hitDistRib * hitDistRib && dSq > 1e-8)
                        {
                            double d = Math.Sqrt(dSq);
                            nx /= d; ny /= d; nz /= d;

                            double overlap = hitDistRib - d;
                            b.X += nx * overlap;
                            b.Y += ny * overlap;
                            b.Z += nz * overlap;

                            // Instantaneous 3D velocity of rib point due to wheel rotation in XY
                            double ribVx = -omega * cy;
                            double ribVy = omega * cx;
                            double rvx = b.Vx - ribVx;
                            double rvy = b.Vy - ribVy;
                            double rvz = b.Vz;

                            double vn = rvx * nx + rvy * ny + rvz * nz;
                            if (vn < 0.0)
                            {
                                const double eRib = 0.60;
                                double jn = -(1.0 + eRib) * vn;
                                b.Vx += nx * jn;
                                b.Vy += ny * jn;
                                b.Vz += nz * jn;

                                // Physical V-baffle Z deflection when hit by moving rib
                                b.Vz -= b.Z * 0.85 * Math.Min(1.0, Math.Abs(omega) * 0.15);

                                RecordClack(-vn, b);
                            }
                        }
                    }
                }

                // Check pure physical collision into the empty 1-Ball Rotary Catch Cup!
                bool drawingActive = (Phase == LottoPhase.RedStage && CountRedInRack() < 6) ||
                                     (Phase == LottoPhase.BlueStage && !HasBlueInRack());

                if (drawingActive && _cuppedBall == null && _cupArmed && Math.Abs(omega) > 0.22)
                {
                    double cdx = b.X - cupX;
                    double cdy = b.Y - cupY;
                    double cdz = b.Z - cupZ;
                    double cupDistSq = cdx * cdx + cdy * cdy + cdz * cdz;
                    // Physical mouth radius of the 1-ball catch funnel
                    double captureMouthR = BallRadius3D * 1.65;
                    if (cupDistSq < captureMouthR * captureMouthR)
                    {
                        b.InCatchCup = true;
                        _cuppedBall = b;
                        RecordClack(210.0, b);
                        continue;
                    }
                }

                // Collide with 3D Spherical Wire Cage Boundary (x^2 + y^2 + z^2 <= maxBallCenterR^2)
                double distCenterSq = b.X * b.X + b.Y * b.Y + b.Z * b.Z;
                if (distCenterSq > maxBallCenterR * maxBallCenterR && distCenterSq > 1e-8)
                {
                    double distCenter = Math.Sqrt(distCenterSq);
                    double nx = b.X / distCenter;
                    double ny = b.Y / distCenter;
                    double nz = b.Z / distCenter;

                    b.X = nx * maxBallCenterR;
                    b.Y = ny * maxBallCenterR;
                    b.Z = nz * maxBallCenterR;

                    // Rotating spherical wire wall velocity at contact point (rotation around Z axis)
                    double contactX = nx * CageRadius;
                    double contactY = ny * CageRadius;
                    double wallVx = -omega * contactY;
                    double wallVy = omega * contactX;

                    double rvx = b.Vx - wallVx;
                    double rvy = b.Vy - wallVy;
                    double rvz = b.Vz;
                    double vn = rvx * nx + rvy * ny + rvz * nz;

                    if (vn > 0.0)
                    {
                        const double eCage = 0.54;
                        b.Vx -= nx * (1.0 + eCage) * vn;
                        b.Vy -= ny * (1.0 + eCage) * vn;
                        b.Vz -= nz * (1.0 + eCage) * vn;

                        // Wire mesh tangential friction carries balls slightly up the rising wall
                        double tx = rvx - nx * vn;
                        double ty = rvy - ny * vn;
                        double tz = rvz - nz * vn;
                        b.Vx -= tx * 0.22;
                        b.Vy -= ty * 0.22;
                        b.Vz -= tz * 0.22;

                        if (vn > 150.0) RecordClack(vn * 0.85, b);
                    }
                }
            }

            // 2. True 3D Sphere-to-Sphere Elastic Collisions (Zero spin on numbers!)
            for (int i = 0; i < n - 1; i++)
            {
                Ball3D a = ActiveBalls[i];
                for (int j = i + 1; j < n; j++)
                {
                    Ball3D b = ActiveBalls[j];
                    double dx = b.X - a.X;
                    double dy = b.Y - a.Y;
                    double dz = b.Z - a.Z;
                    double minDist = a.Radius + b.Radius;
                    double dSq = dx * dx + dy * dy + dz * dz;

                    if (dSq < minDist * minDist)
                    {
                        double d = Math.Sqrt(dSq);
                        double nx, ny, nz;
                        if (d > 0.0001)
                        {
                            nx = dx / d; ny = dy / d; nz = dz / d;
                        }
                        else
                        {
                            nx = 1.0; ny = 0.0; nz = 0.0; d = 0.0001;
                        }

                        double overlap = minDist - d;
                        if (a.InCatchCup && !b.InCatchCup)
                        {
                            b.X += nx * overlap; b.Y += ny * overlap; b.Z += nz * overlap;
                        }
                        else if (b.InCatchCup && !a.InCatchCup)
                        {
                            a.X -= nx * overlap; a.Y -= ny * overlap; a.Z -= nz * overlap;
                        }
                        else
                        {
                            double half = overlap * 0.52;
                            a.X -= nx * half; a.Y -= ny * half; a.Z -= nz * half;
                            b.X += nx * half; b.Y += ny * half; b.Z += nz * half;
                        }

                        double rvx = b.Vx - a.Vx;
                        double rvy = b.Vy - a.Vy;
                        double rvz = b.Vz - a.Vz;
                        double vn = rvx * nx + rvy * ny + rvz * nz;

                        if (vn < 0.0)
                        {
                            const double eBall = 0.70;
                            if (a.InCatchCup)
                            {
                                double jn = -(1.0 + eBall) * vn;
                                b.Vx += nx * jn; b.Vy += ny * jn; b.Vz += nz * jn;
                            }
                            else if (b.InCatchCup)
                            {
                                double jn = -(1.0 + eBall) * vn;
                                a.Vx -= nx * jn; a.Vy -= ny * jn; a.Vz -= nz * jn;
                            }
                            else
                            {
                                double jn = -(1.0 + eBall) * vn * 0.5;
                                a.Vx -= nx * jn; a.Vy -= ny * jn; a.Vz -= nz * jn;
                                b.Vx += nx * jn; b.Vy += ny * jn; b.Vz += nz * jn;
                            }

                            RecordClack(-vn, a.Number > b.Number ? a : b);
                        }
                    }
                }
            }
        }

        private void EjectCuppedBallToExternalRail(int activeIdx)
        {
            Ball3D b = ActiveBalls[activeIdx];
            ActiveBalls.RemoveAt(activeIdx);
            _cuppedBall = null;
            _cupArmed = false;

            int redCountBefore = CountRedInRack();
            int slotIdx = b.IsBlue ? 6 : redCountBefore;
            int drawOrd = b.IsBlue ? 7 : (redCountBefore + 1);

            RailBall rb = new RailBall();
            rb.Number = b.Number;
            rb.IsBlue = b.IsBlue;
            rb.DrawOrder = drawOrd;
            rb.SlotIndex = slotIdx;
            rb.S = 0.0;
            rb.Vs = 185.0; // Initial exit momentum onto sloped external rail
            rb.TargetS = 1.0;
            rb.Settled = false;
            rb.SortT = 1.0;
            UpdateRailBallScreenCoords(rb);
            RailBalls.Add(rb);

            // Physical drop clack onto external metal chute
            AddRawClack(0.72, b.Number);

            // Check stage transition according to official Shuangseqiu rules (6 Red -> 16 Blue -> 1 Blue)
            if (!b.IsBlue && CountRedInRack() >= 6)
            {
                Phase = LottoPhase.SwitchingBlue;
                _switchBlueTimer = 0.0;
                ActiveBalls.Clear(); // Clear remaining 27 red balls to load 16 blue balls
            }
            else if (b.IsBlue)
            {
                FinalizeCompletedDraw(b.Number);
            }
        }

        private void FinalizeCompletedDraw(int blueNum)
        {
            Phase = LottoPhase.Completed;
            AutoMotorRunning = false;

            List<int> reds = new List<int>(6);
            for (int i = 0; i < RailBalls.Count; i++)
            {
                if (!RailBalls[i].IsBlue) reds.Add(RailBalls[i].Number);
            }
            reds.Sort();

            DrawResultRecord rec = new DrawResultRecord();
            rec.TimeStr = DateTime.Now.ToString("HH:mm:ss");
            rec.RedSorted = reds.ToArray();
            rec.Blue = blueNum;
            History.Insert(0, rec);
            if (History.Count > 15) History.RemoveAt(History.Count - 1);
        }

        private void StepExternalRailBalls(double dt)
        {
            bool allRedsSettled = (CountRedInRack() == 6);

            for (int i = 0; i < RailBalls.Count; i++)
            {
                RailBall rb = RailBalls[i];
                if (!rb.Settled)
                {
                    // Physical gravity acceleration down curved external rail + clink bounce at end stop!
                    rb.Vs += 460.0 * dt;
                    rb.S += rb.Vs * dt * 0.0085;
                    if (rb.S >= 1.0)
                    {
                        rb.S = 1.0;
                        if (rb.Vs > 115.0)
                        {
                            // Realistic physical clink bounce against previous ball / rail stopper!
                            AddRawClack(Math.Min(0.82, rb.Vs / 360.0), rb.Number + 7);
                            rb.Vs = -rb.Vs * 0.22;
                            rb.S = 0.995;
                        }
                        else
                        {
                            rb.Settled = true;
                            rb.Vs = 0.0;
                        }
                    }
                }
                if (!rb.IsBlue && !rb.Settled) allRedsSettled = false;

                UpdateRailBallScreenCoords(rb);
            }

            // Once all 6 Red balls have physically rolled down and settled on the rail, smoothly slide-sort ascending
            if (allRedsSettled && !_redsSorted)
            {
                _redsSorted = true;
                List<RailBall> reds = new List<RailBall>(6);
                for (int i = 0; i < RailBalls.Count; i++) if (!RailBalls[i].IsBlue) reds.Add(RailBalls[i]);
                reds.Sort(delegate(RailBall a, RailBall b) { return a.Number.CompareTo(b.Number); });
                for (int i = 0; i < reds.Count; i++)
                {
                    reds[i].SortFromX = reds[i].ScreenX;
                    reds[i].SlotIndex = i;
                    reds[i].SortT = 0.0;
                }
            }

            for (int i = 0; i < RailBalls.Count; i++)
            {
                RailBall rb = RailBalls[i];
                if (rb.Settled && rb.SortT < 1.0)
                {
                    rb.SortT = Math.Min(1.0, rb.SortT + dt * 2.6);
                    double s = rb.SortT;
                    double smooth = s * s * (3.0 - 2.0 * s);
                    rb.ScreenX = rb.SortFromX + (GetTraySlotX(rb.SlotIndex) - rb.SortFromX) * smooth;
                    rb.ScreenY = TrayRailY;
                }
            }
        }

        public static void GetExitPortScreenPos(out double ex, out double ey)
        {
            double px = Math.Cos(ExitPortAngle) * (CageRadius + 4.0);
            double py = Math.Sin(ExitPortAngle) * (CageRadius + 4.0);
            double sc, dz;
            Project3D(px, py, 0.0, out ex, out ey, out sc, out dz);
        }

        private static void UpdateRailBallScreenCoords(RailBall rb)
        {
            double ex, ey;
            GetExitPortScreenPos(out ex, out ey);
            double targetX = GetTraySlotX(rb.SlotIndex);
            double elbowX = 382.0;
            double elbowY = 338.0;

            double t = Math.Max(0.0, Math.Min(1.0, rb.S));
            if (t < 0.36)
            {
                // Segment 1: Roll down right-side angled metal chute from cage exit port to curved elbow
                double u = t / 0.36;
                rb.ScreenX = ex + (elbowX - ex) * u;
                rb.ScreenY = ey + (elbowY - ey) * (u * u * 0.35 + u * 0.65);
            }
            else
            {
                // Segment 2: Curve around the 3D chrome elbow onto the horizontal display rail
                double u = (t - 0.36) / 0.64;
                double ease = 1.0 - Math.Pow(1.0 - u, 1.85);
                rb.ScreenX = elbowX + (targetX - elbowX) * ease;
                double dropU = Math.Min(1.0, u * 2.2);
                rb.ScreenY = elbowY + (TrayRailY - elbowY) * (1.0 - (1.0 - dropU) * (1.0 - dropU));
            }
        }

        private void RecordClack(double relSpeed, Ball3D ball)
        {
            if (relSpeed < 85.0) return;
            if (TimeElapsed - ball.LastClackAt < 0.045) return;
            ball.LastClackAt = TimeElapsed;

            double intensity = Math.Max(0.08, Math.Min(1.0, (relSpeed - 80.0) / 460.0));
            AddRawClack(intensity, ball.Number);
        }

        private void AddRawClack(double intensity, int seed)
        {
            if (FrameClacks.Count < 5)
            {
                CollisionSoundEvent ev = new CollisionSoundEvent();
                ev.Intensity = intensity;
                ev.VariantSeed = seed;
                FrameClacks.Add(ev);
            }
            else
            {
                int weakest = 0;
                for (int i = 1; i < FrameClacks.Count; i++)
                {
                    if (FrameClacks[i].Intensity < FrameClacks[weakest].Intensity) weakest = i;
                }
                if (intensity > FrameClacks[weakest].Intensity)
                {
                    CollisionSoundEvent ev = new CollisionSoundEvent();
                    ev.Intensity = intensity;
                    ev.VariantSeed = seed;
                    FrameClacks[weakest] = ev;
                }
            }
        }
    }
}
