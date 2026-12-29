using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Altitude.Tests
{
    public static class AirTrials
    {
        const float Dt = 1f / 120f;
        static void Check(bool cond, string msg) { if (!cond) throw new Exception("AirTrials: " + msg); }
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);

        static void CheckFinite(ValleyFlight c, string tag) =>
            Check(Finite(c.Position.x) && Finite(c.Position.y) && Finite(c.Position.z)
                && Finite(c.Velocity.x) && Finite(c.Velocity.y) && Finite(c.Velocity.z)
                && Finite(c.Bank) && Finite(c.Climb) && Finite(c.Heading) && Finite(c.Power)
                && Finite(c.Speed) && Finite(c.RollDegrees) && Finite(c.RollProgress), "non-finite " + tag);

        static void CheckMirror(ValleyFlight r, ValleyFlight l, string tag)
        {
            Check(r.Rolling == l.Rolling && Abs(r.RollProgress - l.RollProgress) <= 1e-5f
                && Abs(DeltaAngle(r.RollDegrees, -l.RollDegrees)) <= 1e-3f, "roll mirror " + tag);
            Check(Abs(r.Position.x + l.Position.x) <= 1e-3f && Abs(r.Position.y - l.Position.y) <= 1e-3f
                && Abs(r.Position.z - l.Position.z) <= 1e-3f && Abs(r.Speed - l.Speed) <= 1e-3f
                && Abs(r.Climb - l.Climb) <= 1e-4f && Abs(r.Bank + l.Bank) <= 1e-4f
                && Abs(DeltaAngle(r.Heading * Rad2Deg, -l.Heading * Rad2Deg)) <= 1e-3f, "state mirror " + tag);
        }

        static void CheckSamePose(ValleyFlight a, ValleyFlight b, string tag) =>
            Check((a.Position - b.Position).sqrMagnitude < 1e-8f
                && Abs(DeltaAngle(a.Heading * Rad2Deg, b.Heading * Rad2Deg)) < 1e-4f, "pose " + tag);

        public static void Run()
        {
            int passed = 0;
            Vector3 pos0 = new Vector3(0f, 120f, 0f), vel0 = new Vector3(0f, 0f, 48f);

            // 1. Reject zero sign, low speed, and steep climb/dive
            var g = new ValleyFlight();
            g.Reset(pos0, vel0);
            Check(!g.TryRoll(0) && !g.Rolling && g.Rolls == 0 && g.RollDegrees == 0f, "zero sign");
            g.Reset(pos0, new Vector3(0f, 0f, 33.5f));
            Check(!g.TryRoll(1) && !g.TryRoll(-1) && !g.Rolling && g.Rolls == 0, "low speed");
            g.Reset(pos0, new Vector3(0f, Sin(0.50f), Cos(0.50f)) * 48f);
            Check(!g.TryRoll(1) && !g.TryRoll(-1) && !g.Rolling, "steep climb");
            g.Reset(pos0, new Vector3(0f, -Sin(0.50f), Cos(0.50f)) * 48f);
            Check(!g.TryRoll(1) && !g.TryRoll(-1) && !g.Rolling, "steep dive");
            CheckFinite(g, "reject");
            passed++;

            // 2-3. 120Hz left/right roll mirror, completeness, continuity, duration, mid-roll block, and losses
            ValleyFlight right = new ValleyFlight(), left = new ValleyFlight(), level = new ValleyFlight();
            right.Reset(pos0, vel0); left.Reset(pos0, vel0); level.Reset(pos0, vel0);
            Check(right.TryRoll(1) && left.TryRoll(-1), "roll start");
            Check(!right.TryRoll(1) && !right.TryRoll(-1), "immediate retrigger");

            int steps = 0;
            float sumR = 0f, sumL = 0f, maxStep = 0f;
            bool sawInverted = false;
            while ((right.Rolling || left.Rolling) && steps < 300) {
                float prevR = right.RollDegrees, prevL = left.RollDegrees, prevP = right.RollProgress;
                if (steps == 30) Check(!right.TryRoll(1) && !right.TryRoll(-1) && !left.TryRoll(1) && !left.TryRoll(-1), "mid-roll block");
                right.Step(Dt, 0f, 0f, 0f, 0f); left.Step(Dt, 0f, 0f, 0f, 0f); level.Step(Dt, 0f, 0f, 0f, 0f);
                steps++;
                CheckFinite(right, "r#" + steps); CheckFinite(left, "l#" + steps); CheckFinite(level, "lv#" + steps);
                float dR = DeltaAngle(prevR, right.RollDegrees), dL = DeltaAngle(prevL, left.RollDegrees);
                sumR += dR; sumL += dL;
                maxStep = Max(maxStep, Max(Abs(dR), Abs(dL)));
                Check(dR >= -1e-4f && dR <= 6f && dL <= 1e-4f && dL >= -6f, "sign/continuity");
                Check(Abs(dR + dL) <= 1e-3f, "step mirror");
                CheckMirror(right, left, "#" + steps);
                if (right.Rolling) {
                    Check(right.RollProgress >= prevP && right.RollProgress < 1f, "progress mono");
                    Check(right.RollDegrees >= 0f && left.RollDegrees <= 0f, "active sign");
                    if (Abs(DeltaAngle(0f, right.RollDegrees)) > 170f) sawInverted = true;
                }
            }
            float dur = steps * Dt;
            Check(!right.Rolling && !left.Rolling && right.Rolls == 1 && left.Rolls == 1, "complete");
            Check(right.RollDegrees == 0f && left.RollDegrees == 0f && right.RollProgress == 0f, "post-roll zero");
            Check(dur >= 1.25f && dur <= 1.70f, $"dur={dur:F3}s");
            Check(sawInverted && Abs(sumR - 360f) < 0.05f && Abs(sumL + 360f) < 0.05f, $"sweep R={sumR:F2} L={sumL:F2}");
            float altLoss = level.Position.y - right.Position.y, spdLoss = level.Speed - right.Speed;
            Check(altLoss > 0.4f && altLoss < 10f && spdLoss > 0.8f && spdLoss < 12f, $"loss alt={altLoss:F2} spd={spdLoss:F2}");
            passed += 2;

            // 4. Mirror symmetry under opposite bank commands
            ValleyFlight br = new ValleyFlight(), bl = new ValleyFlight();
            br.Reset(pos0, vel0); bl.Reset(pos0, vel0);
            Check(br.TryRoll(1) && bl.TryRoll(-1), "banked roll start");
            for (int i = 0; i < 60; i++) {
                br.Step(Dt, 0f, 0.35f, 0f, 0f); bl.Step(Dt, 0f, -0.35f, 0f, 0f);
                CheckFinite(br, "br#" + i); CheckFinite(bl, "bl#" + i);
            }
            Check(Abs(br.Bank) > 0.1f, "bank builds");
            CheckMirror(br, bl, "banked");
            passed++;

            // 5. Cooldown blocks retrigger then expires
            Check(!right.TryRoll(1) && !right.TryRoll(-1), "cooldown start");
            for (int i = 0; i < 102; i++) { right.Step(Dt, 0f, 0f, 0f, 0f); CheckFinite(right, "cdA#" + i); }
            Check(!right.TryRoll(1) && !right.TryRoll(-1), "cooldown 0.85s");
            for (int i = 0; i < 12; i++) { right.Step(Dt, 0f, 0f, 0f, 0f); CheckFinite(right, "cdB#" + i); }
            Check(right.TryRoll(-1) && right.Rolling, "post-cooldown roll");
            passed++;

            // 6. Reset clears mid-roll and cooldown state
            for (int i = 0; i < 20; i++) right.Step(Dt, 0f, 0f, 0f, 0f);
            right.Reset(pos0, vel0);
            Check(!right.Rolling && right.Rolls == 0 && right.RollDegrees == 0f && right.RollProgress == 0f && right.Bank == 0f && right.TryRoll(1), "reset mid-roll");
            Check(!left.TryRoll(1), "left in cooldown");
            left.Reset(pos0, vel0);
            Check(!left.Rolling && left.Rolls == 0 && left.RollDegrees == 0f && left.RollProgress == 0f && left.TryRoll(-1), "reset cooldown");
            passed++;

            // 7-8. AirTrack.Margin: same position & heading clears level but rolled wingtip hits ground and bridge
            var startA = new Vector3(0f, 120f, -200f);
            AirTrack rollT = new AirTrack(), flatT = new AirTrack();
            rollT.Craft.Reset(startA, vel0);
            Check(rollT.Craft.TryRoll(1), "margin roll start");
            int bankSteps = 0;
            while (rollT.Craft.Rolling && Abs(DeltaAngle(90f, rollT.Craft.RollDegrees)) >= 4f && bankSteps < 200) {
                rollT.Craft.Step(Dt, 0f, 0f, 0f, 0f); CheckFinite(rollT.Craft, "m#" + bankSteps); bankSteps++;
            }
            Check(rollT.Craft.Rolling && Abs(DeltaAngle(90f, rollT.Craft.RollDegrees)) < 4f, "reach ~90deg");
            flatT.Craft.Reset(rollT.Craft.Position, rollT.Craft.Velocity);
            CheckSamePose(flatT.Craft, rollT.Craft, "ground");
            float groundY = rollT.Craft.Position.y - 3.5f;
            float flatGroundM = flatT.Margin((x, z) => groundY), rollGroundM = rollT.Margin((x, z) => groundY);
            Check(Finite(flatGroundM) && Finite(rollGroundM) && flatGroundM > 1f && rollGroundM < -1f, $"ground {flatGroundM:F2}/{rollGroundM:F2}");

            AirTrack bRoll = new AirTrack(), bFlat = new AirTrack();
            bRoll.Craft.Reset(new Vector3(0f, 52.5f, 0f) - (rollT.Craft.Position - startA), vel0);
            Check(bRoll.Craft.TryRoll(1), "bridge roll start");
            for (int i = 0; i < bankSteps; i++) { bRoll.Craft.Step(Dt, 0f, 0f, 0f, 0f); CheckFinite(bRoll.Craft, "b#" + i); }
            bFlat.Craft.Reset(bRoll.Craft.Position, bRoll.Craft.Velocity);
            CheckSamePose(bFlat.Craft, bRoll.Craft, "bridge");
            Check((bRoll.Craft.Position - new Vector3(0f, 52.5f, 0f)).sqrMagnitude < 1e-4f, "bridge pose");
            float flatBridgeM = bFlat.Margin((x, z) => 0f), rollBridgeM = bRoll.Margin((x, z) => 0f);
            Check(Finite(flatBridgeM) && Finite(rollBridgeM) && flatBridgeM > 1f && rollBridgeM < -1f, $"bridge {flatBridgeM:F2}/{rollBridgeM:F2}");
            passed += 2;

            Console.WriteLine($"AirTrials passed: {passed} tests | dur={dur:F3}s sumR={sumR:F2}deg sumL={sumL:F2}deg maxStep={maxStep:F2}deg altLoss={altLoss:F2}m spdLoss={spdLoss:F2}m/s ground={flatGroundM:F2}/{rollGroundM:F2}m bridge={flatBridgeM:F2}/{rollBridgeM:F2}m");
        }
    }
}
