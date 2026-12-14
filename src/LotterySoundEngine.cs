using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace SsqLottoPet
{
    /// <summary>
    /// Real-time 44.1 kHz Physical Acoustic Foley Mixer.
    /// STRICTLY ONLY TWO PHYSICAL SOUNDS:
    /// 1. Hard resin/acrylic ball-to-ball & ball-to-metal collision clacks ("球的碰撞声")
    /// 2. Continuous speed-reactive metallic wire-cage bearing & spoke rolling sound ("滚笼的声音")
    /// Zero chimes, zero bells, zero music, zero synthetic UI beeps.
    /// </summary>
    public sealed class LotterySoundEngine : IDisposable
    {
        private const int SampleRate = 44100;
        private const int BufferSamples = 1024;
        private const int BufferCount = 4;
        private const int MaxClackVoices = 20;

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        private const uint WHDR_DONE = 0x00000001;

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(out IntPtr hWaveOut, int uDeviceID, ref WAVEFORMATEX lpFormat, IntPtr dwCallback, IntPtr dwInstance, int dwFlags);

        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);

        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr hWaveOut);

        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr hWaveOut);

        private struct ClackVoice
        {
            public bool Active;
            public double Time;
            public double Duration;
            public double ModeF1;
            public double ModeF2;
            public double ModeF3;
            public double Amp;
        }

        public bool Muted { get; set; }

        private IntPtr _hWaveOut = IntPtr.Zero;
        private IntPtr[] _hdrPtrs;
        private IntPtr[] _dataPtrs;
        private readonly short[] _mixScratch = new short[BufferSamples];
        private readonly ClackVoice[] _voices = new ClackVoice[MaxClackVoices];
        private readonly object _lock = new object();

        private Thread _thread;
        private volatile bool _running;
        private bool _available;

        // Continuous wire-cage rolling synthesis state
        private double _targetCageSpeed;
        private double _smoothCageSpeed;
        private double _cageWirePhase;
        private double _lpState1;
        private double _lpState2;
        private uint _noiseSeed = 0x9E3779B9u;

        public LotterySoundEngine()
        {
            try
            {
                WAVEFORMATEX fmt = new WAVEFORMATEX();
                fmt.wFormatTag = 1;
                fmt.nChannels = 1;
                fmt.nSamplesPerSec = SampleRate;
                fmt.wBitsPerSample = 16;
                fmt.nBlockAlign = 2;
                fmt.nAvgBytesPerSec = SampleRate * 2;
                fmt.cbSize = 0;

                int res = waveOutOpen(out _hWaveOut, -1, ref fmt, IntPtr.Zero, IntPtr.Zero, 0);
                if (res == 0 && _hWaveOut != IntPtr.Zero)
                {
                    _hdrPtrs = new IntPtr[BufferCount];
                    _dataPtrs = new IntPtr[BufferCount];
                    int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                    int byteLen = BufferSamples * 2;

                    for (int i = 0; i < BufferCount; i++)
                    {
                        _dataPtrs[i] = Marshal.AllocHGlobal(byteLen);
                        byte[] zero = new byte[byteLen];
                        Marshal.Copy(zero, 0, _dataPtrs[i], byteLen);

                        WAVEHDR hdr = new WAVEHDR();
                        hdr.lpData = _dataPtrs[i];
                        hdr.dwBufferLength = (uint)byteLen;
                        hdr.dwFlags = 0;

                        _hdrPtrs[i] = Marshal.AllocHGlobal(hdrSize);
                        Marshal.StructureToPtr(hdr, _hdrPtrs[i], false);
                        waveOutPrepareHeader(_hWaveOut, _hdrPtrs[i], hdrSize);
                        waveOutWrite(_hWaveOut, _hdrPtrs[i], hdrSize);
                    }

                    _available = true;
                    _running = true;
                    _thread = new Thread(AudioLoop);
                    _thread.IsBackground = true;
                    _thread.Name = "SsqPhysicalFoleyThread";
                    _thread.Start();
                }
            }
            catch
            {
                _available = false;
            }
        }

        /// <summary>
        /// Updates continuous metallic wire-cage bearing & spoke roll speed (rad/s).
        /// </summary>
        public void UpdateCageRollSpeed(double absOmega)
        {
            _targetCageSpeed = Math.Max(0.0, Math.Min(16.0, absOmega));
        }

        /// <summary>
        /// Triggers a crisp hard-resin ball collision clack ("球的碰撞声").
        /// </summary>
        public void PlayBallClack(double intensity, int variantSeed)
        {
            if (!_available || Muted) return;
            double amp = Math.Max(0.05, Math.Min(0.46, intensity * 0.44));
            double detune = 0.92 + ((variantSeed & 7) * 0.024);

            lock (_lock)
            {
                int slot = -1;
                double oldest = -1.0;
                int oldestIdx = 0;
                for (int i = 0; i < MaxClackVoices; i++)
                {
                    if (!_voices[i].Active) { slot = i; break; }
                    if (_voices[i].Time > oldest) { oldest = _voices[i].Time; oldestIdx = i; }
                }
                if (slot < 0) slot = oldestIdx;

                ClackVoice v = new ClackVoice();
                v.Active = true;
                v.Time = 0.0;
                v.Duration = 0.030;
                // Inharmonic hard phenolic/acrylic sphere shell modes (non-musical crisp click-tok!)
                v.ModeF1 = 880.0 * detune;
                v.ModeF2 = 1540.0 * detune;
                v.ModeF3 = 2780.0 * detune;
                v.Amp = amp;
                _voices[slot] = v;
            }
        }

        private double NextNoise()
        {
            _noiseSeed ^= _noiseSeed << 13;
            _noiseSeed ^= _noiseSeed >> 17;
            _noiseSeed ^= _noiseSeed << 5;
            return ((_noiseSeed & 0xFFFF) / 32768.0) - 1.0;
        }

        private void AudioLoop()
        {
            try
            {
                int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                int flagsOffset = (int)Marshal.OffsetOf(typeof(WAVEHDR), "dwFlags");

                while (_running)
                {
                    bool wroteAny = false;
                    for (int i = 0; i < BufferCount; i++)
                    {
                        if (!_running) break;
                        int flags = Marshal.ReadInt32(_hdrPtrs[i], flagsOffset);
                        if ((flags & (int)WHDR_DONE) != 0)
                        {
                            MixBlock(_mixScratch, BufferSamples);
                            Marshal.Copy(_mixScratch, 0, _dataPtrs[i], BufferSamples);
                            if (waveOutWrite(_hWaveOut, _hdrPtrs[i], hdrSize) == 0)
                            {
                                wroteAny = true;
                            }
                        }
                    }
                    if (!wroteAny)
                    {
                        Thread.Sleep(5);
                    }
                }
            }
            catch
            {
                _running = false;
            }
        }

        private void MixBlock(short[] buf, int count)
        {
            if (Muted)
            {
                Array.Clear(buf, 0, count);
                return;
            }

            const double dt = 1.0 / SampleRate;
            double targetSpd = _targetCageSpeed;

            lock (_lock)
            {
                for (int s = 0; s < count; s++)
                {
                    double sample = 0.0;

                    // 1. Continuous Metallic Wire-Cage Bearing & Spoke Rolling Sound ("滚笼的声音")
                    _smoothCageSpeed += (targetSpd - _smoothCageSpeed) * 0.0025;
                    if (_smoothCageSpeed > 0.10)
                    {
                        double spdNorm = Math.Min(1.0, (_smoothCageSpeed - 0.10) / 8.5);
                        double rawN = NextNoise();
                        // Band-pass metallic bearing roll filter (~900..2600 Hz brushed steel rolling grain)
                        _lpState1 += (rawN - _lpState1) * (0.14 + 0.12 * spdNorm);
                        _lpState2 += (_lpState1 - _lpState2) * 0.04;
                        double bandMetal = _lpState1 - _lpState2;

                        // Subtle periodic wire-rib & ball-bearing pulse (16 wire ribs per revolution)
                        _cageWirePhase += (_smoothCageSpeed * 16.0 / (Math.PI * 2.0)) * dt;
                        if (_cageWirePhase >= 1.0) _cageWirePhase -= 1.0;
                        double bearingPulse = Math.Exp(-_cageWirePhase * 11.0);

                        double cageGain = spdNorm * 0.055;
                        sample += bandMetal * cageGain * (0.55 + 0.85 * bearingPulse);
                    }

                    // 2. Hard-Resin Ball Collision Clacks ("球的碰撞声")
                    for (int v = 0; v < MaxClackVoices; v++)
                    {
                        if (!_voices[v].Active) continue;
                        double t = _voices[v].Time;
                        if (t >= _voices[v].Duration)
                        {
                            _voices[v].Active = false;
                            continue;
                        }

                        // Ultra-short 2ms contact click noise + crisp damped hard-shell knock
                        double clickBurst = (t < 0.0025) ? (NextNoise() * Math.Exp(-t * 1100.0) * 0.65) : 0.0;
                        double envFast = Math.Exp(-t * 360.0);
                        double envBody = Math.Exp(-t * 145.0);
                        double shell = Math.Sin(2.0 * Math.PI * _voices[v].ModeF3 * t) * 0.45 * envFast
                                     + Math.Sin(2.0 * Math.PI * _voices[v].ModeF2 * t) * 0.38 * envBody
                                     + Math.Sin(2.0 * Math.PI * _voices[v].ModeF1 * t) * 0.52 * envBody;

                        sample += (clickBurst + shell) * _voices[v].Amp;
                        _voices[v].Time = t + dt;
                    }

                    if (sample > 0.92) sample = 0.92;
                    else if (sample < -0.92) sample = -0.92;
                    buf[s] = (short)(sample * 30000.0);
                }
            }
        }

        public void Dispose()
        {
            _running = false;
            if (_thread != null)
            {
                try { _thread.Join(150); } catch { }
                _thread = null;
            }
            if (_hWaveOut != IntPtr.Zero)
            {
                try
                {
                    waveOutReset(_hWaveOut);
                    int hdrSize = Marshal.SizeOf(typeof(WAVEHDR));
                    for (int i = 0; i < BufferCount; i++)
                    {
                        if (_hdrPtrs != null && _hdrPtrs[i] != IntPtr.Zero)
                        {
                            waveOutUnprepareHeader(_hWaveOut, _hdrPtrs[i], hdrSize);
                            Marshal.FreeHGlobal(_hdrPtrs[i]);
                        }
                        if (_dataPtrs != null && _dataPtrs[i] != IntPtr.Zero)
                        {
                            Marshal.FreeHGlobal(_dataPtrs[i]);
                        }
                    }
                    waveOutClose(_hWaveOut);
                }
                catch { }
                _hWaveOut = IntPtr.Zero;
            }
        }
    }
}
