using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SsqLottoPet
{
    public static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }

            if (args != null && args.Length >= 2 && string.Equals(args[0], "--render-qa", StringComparison.OrdinalIgnoreCase))
            {
                RunOffscreenVisualAndPhysicsQa(args[1]);
                return;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, "SsqLottoPhysicsPet_2026_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                Application app = new Application();
                RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
                LottoPetWindow win = new LottoPetWindow();

                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (string.Equals(args[i], "--auto", StringComparison.OrdinalIgnoreCase))
                        {
                            win.Loaded += delegate { win.Engine.StartContinuousAutoRoll(); };
                        }
                    }
                }

                app.Run(win);
            }
        }

        private static void RunOffscreenVisualAndPhysicsQa(string outDir)
        {
            Directory.CreateDirectory(outDir);
            PhysicsDrumEngine eng = new PhysicsDrumEngine();
            MachineRenderer ren = new MachineRenderer();

            // 1. Settle 33 Red Balls inside 3D Wire Cage
            for (int i = 0; i < 45; i++) eng.Step(0.016);
            SaveSnap(ren, eng, false, Path.Combine(outDir, "v2_01_idle_3d_red.png"));

            // 2. Pure MANUAL CRANKING test ("手动转笼子可以摇出奖"):
            // Crank manually without AutoMotorRunning until at least 2 Red Balls are physically knocked out onto the rail!
            eng.BeginManualCrank();
            int manualSteps = 0;
            bool snappedMidTumble = false;
            while (eng.RailBalls.Count < 2 && manualSteps < 900)
            {
                eng.UpdateManualCrank(0.045, 0.016); // ~2.8 rad/s realistic hand cranking (below centrifugal pinning!)
                eng.Step(0.016);
                manualSteps++;
                if (!snappedMidTumble && manualSteps == 35)
                {
                    SaveSnap(ren, eng, true, Path.Combine(outDir, "v2_02_manual_crank_3d_tumble.png"));
                    snappedMidTumble = true;
                }
            }
            eng.EndManualCrank();
            for (int k = 0; k < 40; k++) eng.Step(0.016);
            SaveSnap(ren, eng, true, Path.Combine(outDir, "v2_03_manual_crank_drew_balls.png"));

            if (eng.RailBalls.Count < 2)
            {
                throw new Exception("Manual crank failed to physically shake out balls! Count=" + eng.RailBalls.Count);
            }

            // 3. Continue with Double-Click Auto Continuous Roll from the exact same physical state until Blue Stage & Full 6+1 Completion!
            eng.StartContinuousAutoRoll();
            bool snappedBlue = false;
            for (int step = 0; step < 2400; step++)
            {
                eng.Step(0.016);
                if (!snappedBlue && eng.Phase == LottoPhase.BlueStage && eng.ActiveBalls.Count == 16)
                {
                    for (int k = 0; k < 28; k++) eng.Step(0.016);
                    SaveSnap(ren, eng, false, Path.Combine(outDir, "v2_04_blue_pool_3d_texture.png"));
                    snappedBlue = true;
                }
                if (eng.Phase == LottoPhase.Completed)
                {
                    for (int k = 0; k < 60; k++) eng.Step(0.016);
                    SaveSnap(ren, eng, false, Path.Combine(outDir, "v2_05_completed_6_plus_1_3d.png"));
                    break;
                }
            }

            if (eng.Phase != LottoPhase.Completed || eng.History.Count == 0)
            {
                throw new Exception("Auto continuous physical roll did not complete within 2400 steps! Phase=" + eng.Phase + " Rack=" + eng.RailBalls.Count);
            }

            File.WriteAllText(Path.Combine(outDir, "qa_report.txt"),
                string.Format("MANUAL_STEPS_FOR_2_BALLS={0}\r\nFINAL_RESULT={1}\r\n", manualSteps, eng.History[0].FormatText()));
        }

        private static void SaveSnap(MachineRenderer ren, PhysicsDrumEngine eng, bool hover, string filePath)
        {
            int w = (int)PhysicsDrumEngine.CanvasWidth;
            int h = (int)PhysicsDrumEngine.CanvasHeight;
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                // Realistic neutral desktop wallpaper backdrop for QA preview (real window is 100% transparent!)
                LinearGradientBrush bg = new LinearGradientBrush(
                    Color.FromRgb(28, 33, 42),
                    Color.FromRgb(18, 21, 28),
                    new Point(0, 0), new Point(1, 1));
                dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));
                ren.Render(dc, eng, hover, null);
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap((int)(w * 1.5), (int)(h * 1.5), 144, 144, PixelFormats.Pbgra32);
            rtb.Render(dv);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(filePath))
            {
                enc.Save(fs);
            }
        }
    }
}
