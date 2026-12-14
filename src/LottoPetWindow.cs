using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace SsqLottoPet
{
    public sealed class PetSurfaceCanvas : FrameworkElement
    {
        public Action<DrawingContext> RenderCallback;

        public PetSurfaceCanvas()
        {
            Width = PhysicsDrumEngine.CanvasWidth;
            Height = PhysicsDrumEngine.CanvasHeight;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (RenderCallback != null) RenderCallback(dc);
        }
    }

    public sealed class LottoPetWindow : Window
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private enum DragMode
        {
            None = 0,
            CageCrank = 1,
            WindowMove = 2
        }

        public readonly PhysicsDrumEngine Engine = new PhysicsDrumEngine();
        public readonly LotterySoundEngine Sound = new LotterySoundEngine();
        public readonly MachineRenderer Renderer = new MachineRenderer();

        private readonly PetSurfaceCanvas _canvas = new PetSurfaceCanvas();
        private readonly ScaleTransform _scaleTransform = new ScaleTransform(1.0, 1.0);
        private readonly Stopwatch _clock = new Stopwatch();

        private IntPtr _hwnd = IntPtr.Zero;
        private double _lastFrameTime;
        private double _dpiX = 1.0;
        private double _dpiY = 1.0;
        private double _uiScale = 1.0;

        private DragMode _dragMode = DragMode.None;
        private double _lastGrabAngle;
        private double _lastDragSampleTime;
        private double _accumWheelDragAngle;

        private double _prevCageClickTime = -10.0;
        private Point _prevCageClickPt;
        private double _prevCageDragAngle;

        private int _dragStartScreenX;
        private int _dragStartScreenY;
        private int _dragStartWinPhysX;
        private int _dragStartWinPhysY;
        private double _prevWinVx;
        private double _prevWinVy;
        private double _prevWinMoveTime;

        private bool _isMouseInside;
        private string _hoveredPinId;

        private System.Windows.Forms.NotifyIcon _trayIcon;
        private System.Drawing.Icon _appIcon;

        public LottoPetWindow()
        {
            Title = "SsqLottoPet";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Width = PhysicsDrumEngine.CanvasWidth;
            Height = PhysicsDrumEngine.CanvasHeight;

            _canvas.LayoutTransform = _scaleTransform;
            _canvas.RenderCallback = OnRenderCanvas;
            Content = _canvas;

            SourceInitialized += OnSourceInitialized;
            Closed += OnWindowClosed;

            _canvas.MouseEnter += delegate { _isMouseInside = true; };
            _canvas.MouseLeave += OnCanvasMouseLeave;
            _canvas.MouseLeftButtonDown += OnCanvasMouseLeftDown;
            _canvas.MouseMove += OnCanvasMouseMove;
            _canvas.MouseLeftButtonUp += OnCanvasMouseLeftUp;
            _canvas.MouseRightButtonUp += OnCanvasMouseRightUp;
            _canvas.MouseWheel += OnCanvasMouseWheel;

            InitTrayMenu();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                _dpiX = src.CompositionTarget.TransformToDevice.M11;
                _dpiY = src.CompositionTarget.TransformToDevice.M22;
            }

            try
            {
                System.Drawing.Rectangle work = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                RECT wr;
                int physW = (int)Math.Round(Width * _dpiX);
                int physH = (int)Math.Round(Height * _dpiY);
                if (GetWindowRect(_hwnd, out wr) && (wr.Right - wr.Left) > 50)
                {
                    physW = wr.Right - wr.Left;
                    physH = wr.Bottom - wr.Top;
                }
                int rightMargin = (work.Width >= 2000) ? 680 : 48;
                int startX = Math.Max(work.Left + 24, work.Right - physW - rightMargin);
                int startY = Math.Max(work.Top + 24, work.Bottom - physH - 28);
                SetWindowPos(_hwnd, new IntPtr(-1), startX, startY, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);
            }
            catch { }

            _clock.Start();
            _lastFrameTime = _clock.Elapsed.TotalSeconds;
            CompositionTarget.Rendering += OnFrameTick;
        }

        private void OnFrameTick(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = now - _lastFrameTime;
            _lastFrameTime = now;
            if (dt <= 0.0) dt = 0.001;
            if (dt > 0.05) dt = 0.05;

            Engine.Step(dt);

            // STRICTLY ONLY TWO PHYSICAL SOUNDS:
            // 1. Continuous wire-cage bearing/mesh roll speed
            Sound.UpdateCageRollSpeed(Math.Abs(Engine.WheelOmega));

            // 2. Ball-to-ball & ball-to-cage/rail collisions
            for (int i = 0; i < Engine.FrameClacks.Count; i++)
            {
                CollisionSoundEvent ev = Engine.FrameClacks[i];
                Sound.PlayBallClack(ev.Intensity, ev.VariantSeed);
            }

            _canvas.InvalidateVisual();
        }

        private void OnRenderCanvas(DrawingContext dc)
        {
            Renderer.Render(dc, Engine, _isMouseInside, _hoveredPinId);
        }

        private static double NormalizeAngleDelta(double a)
        {
            while (a > Math.PI) a -= Math.PI * 2.0;
            while (a < -Math.PI) a += Math.PI * 2.0;
            return a;
        }

        private void OnCanvasMouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            Point pt = e.GetPosition(_canvas);
            double now = _clock.Elapsed.TotalSeconds;

            // 1. Check minimal micro-pins on base edge
            string pin = Renderer.HitTestPin(pt);
            if (!string.IsNullOrEmpty(pin))
            {
                ExecutePinAction(pin);
                e.Handled = true;
                return;
            }

            // 2. Inside 3D Wire Cage or 3D Crank Handle:
            //    - Double-click -> Continuous physical auto-rolling until all 6 Red + 1 Blue balls tumble out!
            //    - Single-click & drag -> Manual physical cage turning (can ALSO physically shake out winning balls!)
            if (Engine.IsPointOnCageOrCrank(pt.X, pt.Y))
            {
                double distPrev = Math.Sqrt(
                    (pt.X - _prevCageClickPt.X) * (pt.X - _prevCageClickPt.X) +
                    (pt.Y - _prevCageClickPt.Y) * (pt.Y - _prevCageClickPt.Y));

                bool isDoubleClick = (e.ClickCount >= 2) ||
                                     ((now - _prevCageClickTime) < 0.38 && distPrev < 24.0 && _prevCageDragAngle < 0.16);

                if (isDoubleClick)
                {
                    _prevCageClickTime = -10.0;
                    _dragMode = DragMode.None;
                    if (_canvas.IsMouseCaptured) _canvas.ReleaseMouseCapture();
                    Engine.StartContinuousAutoRoll();
                    e.Handled = true;
                    return;
                }

                _prevCageClickTime = now;
                _prevCageClickPt = pt;
                _accumWheelDragAngle = 0.0;

                _dragMode = DragMode.CageCrank;
                _lastGrabAngle = Math.Atan2(pt.Y - PhysicsDrumEngine.CageCenterY, pt.X - PhysicsDrumEngine.CageCenterX);
                _lastDragSampleTime = now;
                Engine.BeginManualCrank();
                _canvas.CaptureMouse();
                Cursor = Cursors.Hand;
                e.Handled = true;
                return;
            }

            // 3. Outside the Rotary Cage (on 3D stand, base plinth, or chrome ball rail):
            //    Single-click & drag repositions the entire 3D lottery simulator on desktop!
            POINT screenPt;
            RECT winRect;
            if (_hwnd != IntPtr.Zero && GetCursorPos(out screenPt) && GetWindowRect(_hwnd, out winRect))
            {
                _dragMode = DragMode.WindowMove;
                _dragStartScreenX = screenPt.X;
                _dragStartScreenY = screenPt.Y;
                _dragStartWinPhysX = winRect.Left;
                _dragStartWinPhysY = winRect.Top;
                _prevWinVx = 0.0;
                _prevWinVy = 0.0;
                _prevWinMoveTime = now;
                _canvas.CaptureMouse();
                Cursor = Cursors.SizeAll;
                e.Handled = true;
            }
        }

        private void OnCanvasMouseMove(object sender, MouseEventArgs e)
        {
            _isMouseInside = true;
            Point pt = e.GetPosition(_canvas);
            double now = _clock.Elapsed.TotalSeconds;

            if (_dragMode == DragMode.CageCrank)
            {
                double dx = pt.X - PhysicsDrumEngine.CageCenterX;
                double dy = pt.Y - PhysicsDrumEngine.CageCenterY;
                double r = Math.Sqrt(dx * dx + dy * dy);
                double dt = Math.Max(0.004, now - _lastDragSampleTime);

                if (r > 9.0)
                {
                    double curAng = Math.Atan2(dy, dx);
                    double delta = NormalizeAngleDelta(curAng - _lastGrabAngle);
                    if (r < 28.0) delta *= (r / 28.0);

                    Engine.UpdateManualCrank(delta, dt);
                    _accumWheelDragAngle += Math.Abs(delta);
                    _prevCageDragAngle = _accumWheelDragAngle;
                    _lastGrabAngle = curAng;
                    _lastDragSampleTime = now;
                }
                return;
            }

            if (_dragMode == DragMode.WindowMove)
            {
                POINT curScreen;
                RECT curRect;
                if (_hwnd != IntPtr.Zero && GetCursorPos(out curScreen) && GetWindowRect(_hwnd, out curRect))
                {
                    int newPhysX = _dragStartWinPhysX + (curScreen.X - _dragStartScreenX);
                    int newPhysY = _dragStartWinPhysY + (curScreen.Y - _dragStartScreenY);

                    double dt = Math.Max(0.005, now - _prevWinMoveTime);
                    double vx = ((newPhysX - curRect.Left) / _dpiX) / dt;
                    double vy = ((newPhysY - curRect.Top) / _dpiY) / dt;
                    double ax = (vx - _prevWinVx) / dt;
                    double ay = (vy - _prevWinVy) / dt;

                    Engine.ApplyWindowShake(ax * 0.045, ay * 0.045);

                    _prevWinVx = vx;
                    _prevWinVy = vy;
                    _prevWinMoveTime = now;

                    SetWindowPos(_hwnd, IntPtr.Zero, newPhysX, newPhysY, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                }
                return;
            }

            _hoveredPinId = Renderer.HitTestPin(pt);
            bool onCage = string.IsNullOrEmpty(_hoveredPinId) && Engine.IsPointOnCageOrCrank(pt.X, pt.Y);
            Cursor = (!string.IsNullOrEmpty(_hoveredPinId) || onCage) ? Cursors.Hand : Cursors.Arrow;
        }

        private void OnCanvasMouseLeftUp(object sender, MouseButtonEventArgs e)
        {
            if (_dragMode == DragMode.CageCrank)
            {
                _prevCageDragAngle = _accumWheelDragAngle;
                Engine.EndManualCrank();
            }
            _dragMode = DragMode.None;
            if (_canvas.IsMouseCaptured) _canvas.ReleaseMouseCapture();

            Point pt = e.GetPosition(_canvas);
            _hoveredPinId = Renderer.HitTestPin(pt);
            bool onCage = string.IsNullOrEmpty(_hoveredPinId) && Engine.IsPointOnCageOrCrank(pt.X, pt.Y);
            Cursor = (!string.IsNullOrEmpty(_hoveredPinId) || onCage) ? Cursors.Hand : Cursors.Arrow;
        }

        private void OnCanvasMouseLeave(object sender, MouseEventArgs e)
        {
            if (_dragMode == DragMode.None)
            {
                _isMouseInside = false;
                _hoveredPinId = null;
            }
        }

        private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
        {
            Point pt = e.GetPosition(_canvas);
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                double step = e.Delta > 0 ? 0.08 : -0.08;
                SetPetScale(Math.Max(0.65, Math.Min(1.55, _uiScale + step)));
                e.Handled = true;
            }
            else if (Engine.IsPointOnCageOrCrank(pt.X, pt.Y))
            {
                double impulse = (e.Delta > 0 ? 1.0 : -1.0) * 3.6;
                Engine.BeginManualCrank();
                Engine.UpdateManualCrank(impulse * 0.038, 0.016);
                Engine.EndManualCrank();
                e.Handled = true;
            }
        }

        private void OnCanvasMouseRightUp(object sender, MouseButtonEventArgs e)
        {
            if (_trayIcon != null && _trayIcon.ContextMenuStrip != null)
            {
                POINT p;
                if (GetCursorPos(out p))
                {
                    _trayIcon.ContextMenuStrip.Show(p.X, p.Y);
                }
            }
        }

        public void SetPetScale(double scale)
        {
            _uiScale = scale;
            _scaleTransform.ScaleX = scale;
            _scaleTransform.ScaleY = scale;
            Width = PhysicsDrumEngine.CanvasWidth * scale;
            Height = PhysicsDrumEngine.CanvasHeight * scale;
        }

        private void ExecutePinAction(string id)
        {
            if (id == "reset")
            {
                Engine.ResetNewGame();
            }
            else if (id == "copy")
            {
                CopyCurrentNumbers();
            }
            else if (id == "close")
            {
                Close();
                Application.Current.Shutdown();
            }
        }

        private void CopyCurrentNumbers()
        {
            if (Engine.History.Count > 0)
            {
                try { Clipboard.SetText(Engine.History[0].FormatText()); } catch { }
            }
            else if (Engine.RailBalls.Count > 0)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                for (int i = 0; i < Engine.RailBalls.Count; i++)
                {
                    if (i > 0) sb.Append(" ");
                    sb.Append(Engine.RailBalls[i].IsBlue ? "+" : "");
                    sb.Append(Engine.RailBalls[i].Number.ToString("D2"));
                }
                try { Clipboard.SetText(sb.ToString()); } catch { }
            }
        }

        private void InitTrayMenu()
        {
            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath))
                {
                    _appIcon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                }
            }
            catch { }
            if (_appIcon == null) _appIcon = System.Drawing.SystemIcons.Application;

            _trayIcon = new System.Windows.Forms.NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "双色球 3D 物理摇奖笼 (右键菜单)";
            _trayIcon.Visible = true;

            System.Windows.Forms.ContextMenuStrip menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("双击/自动持续摇完 6红+1蓝", null, delegate { Engine.StartContinuousAutoRoll(); });
            menu.Items.Add("重置装球 (33红 -> 16蓝)", null, delegate { Engine.ResetNewGame(); });
            menu.Items.Add("切换红球(33) / 蓝球(16)单池", null, delegate { Engine.ToggleManualPreviewPool(); });
            menu.Items.Add("复制已摇出号码", null, delegate { CopyCurrentNumbers(); });
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

            System.Windows.Forms.ToolStripMenuItem scaleMenu = new System.Windows.Forms.ToolStripMenuItem("缩放尺寸 (或 Ctrl+滚轮)");
            scaleMenu.DropDownItems.Add("小巧 (75%)", null, delegate { SetPetScale(0.75); });
            scaleMenu.DropDownItems.Add("紧凑 (88%)", null, delegate { SetPetScale(0.88); });
            scaleMenu.DropDownItems.Add("标准 (100%)", null, delegate { SetPetScale(1.00); });
            scaleMenu.DropDownItems.Add("放大 (120%)", null, delegate { SetPetScale(1.20); });
            scaleMenu.DropDownItems.Add("特大 (140%)", null, delegate { SetPetScale(1.40); });
            menu.Items.Add(scaleMenu);

            System.Windows.Forms.ToolStripMenuItem topItem = new System.Windows.Forms.ToolStripMenuItem("始终置顶");
            topItem.CheckOnClick = true;
            topItem.Checked = true;
            topItem.CheckedChanged += delegate { Topmost = topItem.Checked; };
            menu.Items.Add(topItem);

            System.Windows.Forms.ToolStripMenuItem soundItem = new System.Windows.Forms.ToolStripMenuItem("碰撞与滚笼声音");
            soundItem.CheckOnClick = true;
            soundItem.Checked = true;
            soundItem.CheckedChanged += delegate { Sound.Muted = !soundItem.Checked; };
            menu.Items.Add(soundItem);

            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            menu.Items.Add("退出", null, delegate
            {
                Close();
                Application.Current.Shutdown();
            });

            _trayIcon.ContextMenuStrip = menu;
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            CompositionTarget.Rendering -= OnFrameTick;
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_appIcon != null)
            {
                _appIcon.Dispose();
                _appIcon = null;
            }
            Sound.Dispose();
        }
    }
}
