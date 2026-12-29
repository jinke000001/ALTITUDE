using System;
using static System.Math;

namespace Altitude
{
    /// Unity-independent drift scorer: forward drifts, opposite-direction chains, clean-exit banking, zero allocation at 120 Hz.
    public sealed class DriftRun
    {
        const double EntrySlipDeg = 9.0, MaintainSlipDeg = 5.5;
        const double PeakAngleDeg = 30.0, OverAngleDeg = 38.0, MaxSlipDeg = 60.0;
        const double EntryMinSpeed = 7.5, MaintainMinSpeed = 5.5;
        const double EntryMinProgressSpeed = 4.0, MaintainMinProgressSpeed = 3.0;
        const double EntryHoldTime = 0.22, EntryMinDist = 2.5;
        const double SlideDipGrace = 0.08, SettleTime = 1.35;
        const float ImpactBreakThreshold = 0.04f;
        const double BasePointsPerMetre = 12.0, ChainStepBonus = 0.5;
        const int MaxChainBonusSteps = 6;

        bool finished, hasPrevMetres;
        double prevMetres, maxMetres;
        int activeSign, lastDriftSign, armSign;
        double armTime, armDist, armRaw;
        double slideDist, pendingLongest, comboRaw, dipTimer, settleTimer;

        public int Score { get; private set; }
        public int Pending { get; private set; }
        public int Chain { get; private set; }
        public int BestChain { get; private set; }
        public float Longest { get; private set; }
        public bool Sliding { get; private set; }

        public void Reset()
        {
            Score = Pending = Chain = BestChain = 0;
            Longest = 0f;
            Sliding = finished = hasPrevMetres = false;
            prevMetres = maxMetres = 0;
            ClearActive();
        }

        public void Break()
        {
            Pending = Chain = 0;
            Sliding = false;
            ClearActive();
        }

        public void Finish()
        {
            if (finished) return;
            Bank();
            finished = true;
        }

        public void Step(float dt, float metres, float speed, float slipDegrees, float impact)
        {
            if (!(dt > 0f) || float.IsInfinity(dt) || finished) return;
            if (!Finite(metres) || !Finite(speed) || !Finite(slipDegrees) || float.IsNaN(impact)) return;

            double effectiveDm = 0;
            if (!hasPrevMetres) { prevMetres = maxMetres = metres; hasPrevMetres = true; }
            else
            {
                double rawDm = metres - prevMetres;
                prevMetres = metres;
                if (rawDm < -5.0) { Break(); return; }
                if (metres > maxMetres)
                {
                    effectiveDm = Min(metres - maxMetres, Max(0.0, speed) * dt * 2.5);
                    maxMetres = metres;
                }
            }

            double absSlip = Abs(slipDegrees);
            if (impact > ImpactBreakThreshold || (absSlip > MaxSlipDeg && (effectiveDm > 0 || speed >= MaintainMinSpeed))) { Break(); return; }

            int slipSign = slipDegrees > 0f ? 1 : (slipDegrees < 0f ? -1 : 0);
            double progressSpeed = effectiveDm / dt;

            if (Sliding)
            {
                if (slipSign == activeSign && absSlip >= MaintainSlipDeg && absSlip <= MaxSlipDeg
                    && speed >= MaintainMinSpeed && progressSpeed >= MaintainMinProgressSpeed && effectiveDm > 0)
                {
                    dipTimer = settleTimer = 0;
                    AddSlide(effectiveDm, ScoreDelta(effectiveDm, speed, absSlip));
                    return;
                }

                if (slipSign != 0 && slipSign != activeSign && absSlip >= EntrySlipDeg && absSlip <= MaxSlipDeg)
                    EndSlide();
                else
                {
                    dipTimer += dt;
                    settleTimer += dt;
                    if (dipTimer < SlideDipGrace) return;
                    EndSlide();
                    if (Pending > 0 && settleTimer >= SettleTime) Bank();
                    return;
                }
            }

            if (slipSign != 0 && absSlip >= EntrySlipDeg && absSlip <= MaxSlipDeg
                && speed >= EntryMinSpeed && progressSpeed >= EntryMinProgressSpeed && effectiveDm > 0)
            {
                if (armSign != slipSign) { armSign = slipSign; armTime = armDist = armRaw = 0; }
                armTime += dt;
                armDist += effectiveDm;
                armRaw += ScoreDelta(effectiveDm, speed, absSlip);

                if (armTime >= EntryHoldTime && armDist >= EntryMinDist)
                {
                    Chain = Pending > 0 ? (lastDriftSign != 0 && armSign == -lastDriftSign ? Chain + 1 : Chain) : 1;
                    activeSign = lastDriftSign = armSign;
                    Sliding = true;
                    settleTimer = dipTimer = 0;
                    AddSlide(armDist, armRaw);
                    ClearArm();
                    return;
                }

                if (Pending > 0 && (settleTimer += dt) >= SettleTime) Bank(preserveArm: true);
                return;
            }

            ClearArm();
            if (Pending > 0 && (settleTimer += dt) >= SettleTime) Bank();
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        void EndSlide() { Sliding = false; activeSign = 0; slideDist = dipTimer = 0; }
        void ClearArm() { armSign = 0; armTime = armDist = armRaw = 0; }

        void ClearActive(bool preserveArm = false)
        {
            activeSign = lastDriftSign = 0;
            slideDist = pendingLongest = comboRaw = dipTimer = settleTimer = 0;
            if (!preserveArm) ClearArm();
        }

        void AddSlide(double dist, double raw)
        {
            slideDist += dist;
            if (slideDist > pendingLongest) pendingLongest = slideDist;
            comboRaw += raw;
            double mult = 1.0 + ChainStepBonus * Min(MaxChainBonusSteps, Max(0, Chain - 1));
            Pending = comboRaw > 0 ? Max(1, (int)Round(comboRaw * mult)) : 0;
        }

        void Bank(bool preserveArm = false)
        {
            if (Pending > 0)
            {
                Score += Pending;
                if (Chain > BestChain) BestChain = Chain;
                if (pendingLongest > Longest) Longest = (float)pendingLongest;
            }
            Pending = Chain = 0;
            Sliding = false;
            ClearActive(preserveArm);
        }

        static double ScoreDelta(double effectiveDm, double speed, double absSlip)
        {
            if (effectiveDm <= 0 || absSlip < MaintainSlipDeg || absSlip > MaxSlipDeg) return 0;
            double speedFactor = 0.45 + 0.036 * Min(48.0, Max(0.0, speed));
            double angleNorm = Min(1.0, Max(0.0, (absSlip - MaintainSlipDeg) / (PeakAngleDeg - MaintainSlipDeg)));
            double angleFactor = 0.35 + 1.15 * angleNorm;
            if (absSlip > OverAngleDeg)
                angleFactor *= Max(0.2, Min(1.0, 1.0 - (absSlip - OverAngleDeg) / (MaxSlipDeg - OverAngleDeg)));
            return effectiveDm * BasePointsPerMetre * speedFactor * angleFactor;
        }
    }
}
