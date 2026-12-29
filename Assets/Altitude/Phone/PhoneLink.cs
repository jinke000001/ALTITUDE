using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Altitude
{
    /// <summary>
    /// Main-thread façade. Open only when the player asks to pair.
    /// Poll in Update, even when paused, and dispose before leaving play mode.
    /// Both reconnects and sport changes invalidate calibration.
    /// </summary>
    public sealed class PhoneLink : IDisposable
    {
        const string Plugin = "AltitudePhone";
        static readonly string[] Screens = { "menu", "countdown", "play", "pause", "result", "lost" };
        static readonly string[] Actions = { null, "prev", "next", "ok", "pause", "reset", "retry", "menu", "calibrate", "mode" };

        [DllImport(Plugin)] static extern void az_open(int motion, int screen, int sport);
        [DllImport(Plugin)] static extern void az_close();
        [DllImport(Plugin)] static extern void az_state(int screen, int sport);
        [DllImport(Plugin)] static extern int az_poll([Out] float[] values);
        [DllImport(Plugin)] static extern int az_take();
        [DllImport(Plugin)] static extern int az_qr([Out] byte[] rgba, int capacity);

        [DllImport(Plugin)] static extern void az_capture(int enabled);
        [DllImport(Plugin)] static extern int az_samples([Out] double[] rows, int count);

        /// <summary>Optional local QA capture. Off until explicitly requested. No endpoint or pairing data.</summary>
        public const int TraceWidth = 20;
        public const string TraceHeader = "index,connection,receive_ms,seq,sample_us,raw,motion,echo_ms,x,y,z,steer,pitch,throttle,brake,action,screen,sport,flags,sensitivity";

        public void Capture(bool enabled) { if (listening) az_capture(enabled ? 1 : 0); }

        /// <summary>Number of complete rows copied. Pass a reusable buffer, e.g. double[TraceWidth * 32].</summary>
        public int ReadSamples(double[] rows)
        {
            if (!listening || rows == null || rows.Length < TraceWidth) return 0;
            return az_samples(rows, rows.Length);
        }

        // Set once before Open. Bits 0...4 enable full routes for the five
        // sports. Unknown masks and unmodified games default to off.
        public int RouteMask { get; set; }
        int activeRoutes;
        // Negative means the host has never supplied a confirmed route.
        int selectedRoutes = -1;
        public bool Connected { get; private set; }
        public bool Calibrated { get; private set; }
        public bool Lost { get; private set; }
        // Keep the transport separate from the active input. A native
        // session stays encrypted when the player switches to touch.
        public string Transport => !listening ? "none" : nativeChannel ? "native" : "web";
        public bool Motion { get; private set; }
        public bool WaitingForCenter => waitingForResetRelease;
        public string Status { get; private set; } = "手机未连接";
        public Texture2D QR { get; private set; }
        public float Steer { get; private set; }
        public float Pitch { get; private set; }
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public bool Trick { get; private set; }
        // Diagnostic values. -1 for unavailable timing, never a hand-to-screen measurement.
        // Age of usable input. A blocked transition reports -1 until release.
        public float SampleAgeMs { get; private set; } = -1f;
        public float RoundTripMs { get; private set; } = -1f;
        public float SecondsToExpiry { get; private set; }

        readonly float[] values = new float[7];
        bool listening, waitingForResetRelease, nativeChannel;
        int currentScreen, currentSport;
        long releaseBarrier;
        bool InPlay => currentScreen == 1 || currentScreen == 2;
        bool NearCenter => Math.Abs(values[0]) <= .03f && Math.Abs(values[1]) <= .03f;

        void RequireRelease()
        {
            waitingForResetRelease = true;
            releaseBarrier = Stopwatch.GetTimestamp();
            Neutral();
        }

        public void Open(bool motion)
        {
            Close();
            nativeChannel = Motion = motion;
            try
            {
                // Announce route selection before opening the listener. Older
                // plug-ins ignore the reserved, non-screen state.
                activeRoutes = RouteMask >= 0 && RouteMask <= 31 ? RouteMask : 0;
                // Preserve the first four sports on plug-ins that ignore -2.
                az_state(-1, activeRoutes & 15);
                if ((activeRoutes & 16) != 0) az_state(-2, activeRoutes);
                if (selectedRoutes >= 0) az_state(-3, selectedRoutes & activeRoutes);
                az_open(motion ? 2 : 0, currentScreen, currentSport);
                listening = true;
                Poll();
            }
            catch (Exception ex) when (PluginUnavailable(ex)) { Unavailable(); }
        }

        public void Poll()
        {
            if (!listening) return;
            int flags;
            try { flags = az_poll(values); }
            catch (Exception ex) when (PluginUnavailable(ex)) { Unavailable(); return; }
            // Bit 128 reports touch within the original encrypted session.
            // Older plug-ins treat any nonzero open argument as motion-only.
            bool activeMotion = nativeChannel && (flags & 128) == 0;
            if (Motion != activeMotion) {
                Motion = activeMotion;
                waitingForResetRelease = false;
                Neutral();
            }
            Connected = (flags & 1) != 0;
            Calibrated = (flags & 2) != 0;
            Lost = (flags & 4) != 0;
            if (!Connected || !Calibrated || Lost || !InPlay)
            {
                waitingForResetRelease = false;
                Neutral();
            }
            else if (waitingForResetRelease)
            {
                // Discard the temporary zeros set by a screen transition. Only
                // a fresh sample with both axes centered and all pedals up
                // unlocks control. A sensor stall triggers the native watchdog.
                Neutral();
                double sinceMs = (Stopwatch.GetTimestamp() - releaseBarrier) * 1000.0 / Stopwatch.Frequency;
                if (values[4] >= 0 && values[4] + 1 < sinceMs && NearCenter &&
                    values[2] == 0 && values[3] == 0 && (flags & 256) == 0) waitingForResetRelease = false;
            }
            else
            {
                Steer = values[0]; Pitch = values[1];
                Throttle = values[2]; Brake = values[3];
                Trick = !nativeChannel && currentScreen == 2 &&
                    (currentSport == 0 || currentSport == 3) && (flags & 256) != 0;
            }
            SampleAgeMs = values[4]; RoundTripMs = values[5]; SecondsToExpiry = values[6];
            if ((flags & 8) != 0)
            {
                if (!QR) LoadQR();
            }
            else HideQR();

            if ((flags & 16) != 0) Status = "未找到局域网，请连接 Wi-Fi 后重试";
            else if ((flags & 32) != 0) Status = "连接码已过期，请重新生成";
            else if ((flags & 64) != 0) Status = "无法启动连接，请检查本地网络权限";
            else if (Connected && (!Calibrated || Lost)) Status = Motion ? "体感已连接 · 待回正" : "触控已连接 · 待回正";
            else if (Lost) Status = "手机已断开 · 等待重连";
            else if (Connected && waitingForResetRelease) Status = "请松开踏板并回正";
            else if (Connected) Status = Motion ? "体感已连接" : nativeChannel ? "手柄触控已连接" : "网页触控已连接";
            else if (QR) Status = Motion ? "用折云山手柄 App 扫码" : "用相机扫码 · 仅限可信 Wi-Fi";
            else Status = "正在生成连接码";
        }

        public string TakeAction()
        {
            if (!listening) return null;
            int code = az_take();
            // The transport can accept a calibration after this frame's poll.
            // Refresh that edge so the HUD never reports a stale failed center.
            if (code == 12) {
                Poll();
                return !nativeChannel && currentScreen == 0 && (currentSport == 0 || currentSport == 3)
                    && Connected && !Lost ? "vehicle" : null;
            }
            if (code == 11) {
                Poll();
                return currentScreen == 0 && currentSport < 5 && (activeRoutes & (1 << currentSport)) != 0
                    && Connected && !Lost && !Calibrated
                    ? "length" : null;
            }
            if (code == 8) Poll();
            if (code == 5 && InPlay) RequireRelease();
            return code > 0 && code < Actions.Length ? Actions[code] : null;
        }

        /// <summary>Publish only the course the game has actually loaded.</summary>
        public void SetState(string screen, int sport, bool full)
        {
            if (sport < 0 || sport > 6 || Array.IndexOf(Screens, screen) < 0) return;
            int selected = Math.Max(0, selectedRoutes);
            if (sport < 5)
            {
                int bit = 1 << sport;
                selected = full ? selected | bit : selected & ~bit;
            }
            if (selected != selectedRoutes)
            {
                selectedRoutes = selected;
                if (listening) az_state(-3, selected & activeRoutes);
            }
            SetState(screen, sport);
        }

        public void SetState(string screen, int sport)
        {
            int next = Array.IndexOf(Screens, screen);
            if (next < 0 || sport < 0 || sport > 6 || (next == currentScreen && sport == currentSport)) return;
            // Match InputGate.setState at the exact start frame.
            bool keepStart = currentScreen == 1 && next == 2 && sport == currentSport;
            // A keyboard press may resume before the first released phone
            // sample arrives. A suppressed input has no control-sample age.
            bool checkGrip = Motion && Connected && Calibrated && !Lost &&
                (next == 1 || next == 2) && !keepStart && sport == currentSport &&
                (!NearCenter || values[4] < 0);
            if (sport != currentSport) Calibrated = waitingForResetRelease = false;
            if (!keepStart) Neutral();
            currentScreen = next;
            currentSport = sport;
            if (listening) az_state(next, sport);
            if (checkGrip) RequireRelease();
        }

        public void Close()
        {
            if (listening) az_close();
            nativeChannel = listening = Connected = Calibrated = Lost = Motion = waitingForResetRelease = false;
            SampleAgeMs = RoundTripMs = -1f;
            SecondsToExpiry = 0;
            Neutral();
            HideQR();
            Status = "手机未连接";
        }

        public void Dispose() { Close(); }

        void Neutral() { Steer = Pitch = Throttle = Brake = 0f; Trick = false; }

        void LoadQR()
        {
            // Keep the pairing material in memory only. The native module returns bottom-up pixels.
            int size = az_qr(null, 0);
            if (size < 21 || size > 256) return;
            byte[] pixels = new byte[size * size * 4];
            if (az_qr(pixels, pixels.Length) != size) return;
            QR = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave, name = "ALTITUDE Pairing"
            };
            QR.LoadRawTextureData(pixels);
            QR.Apply(false, true);
            Array.Clear(pixels, 0, pixels.Length);
        }

        void HideQR()
        {
            if (QR) UnityEngine.Object.Destroy(QR);
            QR = null;
        }

        static bool PluginUnavailable(Exception ex) =>
            ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException;

        void Unavailable()
        {
            listening = false;
            Close();
            Status = "连接组件未载入，请使用 Mac 独立版";
        }
    }
}
