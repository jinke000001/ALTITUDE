using System;
using static System.Math;

namespace Altitude
{
    /// Single-track car in road-relative coordinates. Distances are metres, angles radians.
    /// Positive offset, heading, slip and steering point right. Bank is positive right-down.
    /// The road frame rotates under the car. Curvature is never added to the steering command.
    public sealed class RallyCar
    {
        const double G = 9.81, FrontArm = 1.12, RearArm = 1.45, Base = FrontArm + RearArm;
        const double YawInertiaPerMass = 1.34, FrontLoad = RearArm / Base;
        public const float BodyHalfLength = 2.10f, BodyHalfWidth = 1f;
        const double GuardSkin = .012; // Local arc approximation across the car and the next tick.
        static readonly double BodyRadius = Sqrt(BodyHalfLength*BodyHalfLength + BodyHalfWidth*BodyHalfWidth);
        static readonly double[] GearTop = { 0, 12.8, 20.8, 28.5, 35.8, 43.0, 52.5 };
        double s, x, heading, u, v, yaw, roll, pitch, rollRate, pitchRate;
        double heave, heaveRate, rpm, shiftCut, backfire, backfireHold, prevGas;
        double key, lastLong, hitCooldown, scrub;
        int lastSide, gear = 1;
        readonly float[] wheelLift = new float[4];

        public float S => (float)s;
        public float Offset => (float)x;
        public float Heading => (float)heading;
        public float Speed => (float)Sqrt(u*u + v*v);
        public float AppliedSteer { get; private set; }
        public float Slip => (float)Atan2(v, Max(.5, u));
        public float Impact { get; private set; }
        public int Hits { get; private set; }
        public float Roll => (float)roll;
        public float Pitch => (float)pitch;
        public float Heave => (float)heave;
        public float WheelAngle { get; private set; }
        public float VisualWheelAngle { get; private set; }
        public int Gear => gear;
        public float Rpm => (float)rpm;
        public float ShiftCut => (float)shiftCut;
        public float Backfire => (float)backfire;
        public float RoadRumble { get; private set; }
        public float LongAccel => (float)lastLong;
        public float WheelOffset(int index) => index >= 0 && index < 4 ? wheelLift[index] : 0;
        public float Bank { get; set; }
        public bool Progressive { get; set; } = true;

        public void Reset(float s = 0)
        {
            this.s = s;
            x = heading = u = v = yaw = roll = pitch = rollRate = pitchRate = 0;
            heave = heaveRate = rpm = shiftCut = backfire = backfireHold = prevGas = 0;
            lastLong = hitCooldown = scrub = 0;
            lastSide = Hits = 0;
            gear = 1;
            Impact = Bank = RoadRumble = VisualWheelAngle = 0;
            for (int i = 0; i < 4; i++) wheelLift[i] = 0;
            ClearInput();
        }

        // Pause and input source switches must also clear the key ramp.
        public void ClearInput() { key = AppliedSteer = WheelAngle = VisualWheelAngle = 0; }

        public void Step(float dt, float steer, float throttle, float brake, bool digital,
                         float curvature, float grade, float halfWidth)
        {
            Impact = 0;
            if (!(dt > 0) || float.IsInfinity(dt)) return;
            // 120 Hz caller takes one slice. Subdivide an occasional 60/30 Hz caller too.
            int slices = Min(32, Max(1, (int)Ceiling(dt * 119.999)));
            double h = Min(dt / slices, 1f/120f);
            for (int i = 0; i < slices; i++)
                Simulate(h, Signed(steer), Unit(throttle), Unit(brake), digital,
                         curvature, grade, halfWidth);
        }

        static double Unit(double z) => z > 0 ? Min(1,z) : 0;
        static double Signed(double z) => z < 0 ? -Unit(-z) : Unit(z);
        static double Tire(double alpha, double stiffness)
            => Sin(1.24 * Atan(stiffness * alpha));

        void Simulate(double dt, double steer, double gas, double brake, bool digital,
                      double k, double grade, double width)
        {
            double curSlip = Atan2(v, Max(5, u));
            if (digital)
            {
                double pace = Unit((u - 12)/8);
                double rate = steer == 0 ? 8.2 + 17.5 * pace : 4.5 + 1.8 * pace;
                if (steer*yaw < -.12 || steer*curSlip > .06) rate = 13.5;
                if (key*steer < 0) rate = 26;
                double change = steer - key;
                key = Abs(change) <= rate * dt ? steer : key + Sign(change) * rate * dt;
                steer = key;
            }
            else key = 0;

            // Map the full range to a useful wheel angle at this speed. One input filter only.
            if (Progressive) steer *= .62 + .38*Abs(steer);
            AppliedSteer = (float)steer;
            double limit = Atan(40 / (u*u + 58)) + .060;
            // Allow extra counter-steer lock authority when holding an expressive drift.
            double counterLock = steer * curSlip > 0 ? Min(.19, Abs(curSlip) * .55) : 0;
            double delta = steer * Min(.56, limit + counterLock);
            WheelAngle = (float)delta;
            // Slightly accentuate front counter-steer angle visually while staying within 32 deg wheel clearance.
            double vis = delta - curSlip * .28 * Unit((u - 7) / 9);
            VisualWheelAngle = (float)Max(-.54, Min(.54, vis));

            double slopeCos = 1 / Sqrt(1 + grade*grade);
            double bankCos = Cos(Bank);
            double load = G * slopeCos * bankCos;
            double sin = Sin(heading), cos = Cos(heading);
            double hill = -G * grade * slopeCos, camber = G * Sin(Bank) * slopeCos;
            double gravityU = hill * cos + camber * sin, gravityV = camber * cos - hill * sin;

            // Forza-inspired AWD rally balance: responsive weight transfer gives sharp turn-in bite
            // on lift-off or trail-braking; rally EBD prevents unintended rear brake-lock spin while
            // rear-biased AWD torque opens a lush, controllable 14-22 deg power-on drift sweet spot.
            double front = FrontLoad - .205 * Signed(lastLong / load);
            double capF = front * load * 1.15, capR = (1-front) * load * 1.07;
            double refSpeed = Max(5, u);
            double af = delta - Atan2(v + yaw * FrontArm, refSpeed);
            double ar = -Atan2(v - yaw * RearArm, refSpeed);
            double throttlePush = gas * (1-brake);
            double driftEngage = Unit((Abs(steer) - .46) / .44);
            double fy = Tire(af, 16.6), ry = Tire(ar, 15.8 - 3.8 * throttlePush * driftEngage);
            double drive = throttlePush * Min(7.15, 136 / Max(1, u));
            double stop = brake * 10.35;
            double bias = Max(.660, Min(.815, front + 0.048));
            double xf = .38 * drive - bias * stop, xr = .62 * drive - (1-bias) * stop;
            xf = Signed(xf/capF) * capF * (1 - .20*fy*fy);
            // Keep EBD reserve under braking (max 70% of unloaded rear grip) so braking into gentle
            // bends stays poised; under deep-steer throttle allow lively rear slip for power slides.
            double rearLongCap = brake > .1 ? .70 : .94;
            xr = Signed(xr/(capR * rearLongCap)) * (capR * rearLongCap) * (1 - .34*ry*ry);
            double yf = fy * Sqrt(Max(0, capF*capF-xf*xf));
            double yr = ry * Sqrt(Max(0, capR*capR-xr*xr)) * (1 - .14 * throttlePush * driftEngage * Unit((u - 9)/10));
            double fLong = xf*Cos(delta)-yf*Sin(delta), fRight = xf*Sin(delta)+yf*Cos(delta);
            double resistance = .19 + .00158*u*u + .91 * (1-gas)*(1-brake) * Unit(u/4);
            double rolling = Unit((6-u)/3);
            resistance += 17 * scrub * Unit(u/15);
            scrub = Max(0, scrub - dt/1.56);
            double ax = fLong + xr - resistance + (xf - fLong)*rolling;
            double ay = fRight + yr;

            // Expressive Forza drift window (14-22 deg on bold steer) + crisp planted grip on gentle bends
            // + smooth progressive anti-spin catch (>18 deg) so drifts feel thrilling without spinouts.
            double slipNow = Atan2(v, refSpeed);
            double absSlip = Abs(slipNow);
            double yawAcc = (FrontArm*fRight - RearArm*yr)/YawInertiaPerMass - .34*yaw - .72*yaw*Unit(u/22);
            double gripRate = 14.5 / refSpeed;
            double surplus = yaw - Signed(yaw/gripRate)*gripRate;
            double excessSlip = Max(0, absSlip - .31);
            double catchTorque = (24.0 * excessSlip + 44.0 * excessSlip * excessSlip) * Sign(slipNow);
            // Power-on AWD drift torque only kicks in when pushing into a bold turn (|steer| > 0.46).
            double powerKick = 1.75 * throttlePush * Sign(delta) * driftEngage * Unit((u-9)/10) * (1 - Unit((absSlip-.27)/.12));
            // Intentional trail-brake entry rotation when turning hard into a bend.
            double trailKick = .95 * brake * Sign(delta) * driftEngage * Unit((u-10)/12) * (1 - Unit((absSlip-.22)/.12));
            double slipRest = 4.6 - 2.3 * driftEngage;
            yawAcc += slipRest * slipNow + catchTorque + powerKick + trailKick - 5.4 * surplus + 3.4 * brake * Max(0, absSlip - .18) * Sign(slipNow);
            double requested = u * Tan(delta) / Base;
            double trailing = Max(0, Abs(yaw) - Max(0, Sign(yaw)*requested));
            yawAcc -= 1.05 * Unit(u/22) * Sign(yaw) * trailing;
            lastLong += (ax - lastLong) * Min(1, dt * 11);

            // Update velocity in body axes using the finite change of yaw. Near walking pace
            // blend into the rolling constraint to avoid singular slip angles at standstill.
            double nextU = Max(0, u + (ax + gravityU) * dt);
            double nextV = v + (ay + gravityV) * (1-rolling) * dt;
            double slow = Min(1, dt * (hitCooldown > .2 ? 6.5 : 19) * rolling);
            yaw += yawAcc * (1-rolling) * dt;
            double rollingYaw = nextU * Tan(delta) / Base;
            yaw += (rollingYaw - yaw) * slow;
            double d = yaw * dt;
            u = Max(0, nextU*Cos(d) + nextV*Sin(d));
            v = nextV*Cos(d) - nextU*Sin(d);
            v += (rollingYaw * RearArm - v) * slow;

            // Lively rally suspension dynamics: roll, pitch, chassis heave & deterministic road bump.
            ay += (u * rollingYaw - ay)*rolling;
            double paceBump = Unit((u - 2) / 14);
            double verge = Unit((Abs(x) - 3.45) / .95);
            double roadWave = (Sin(s * 1.47) * .55 + Sin(s * 3.83 + x * .7) * .30 + Sin(s * 8.4 + x * 1.3) * .15) * paceBump;
            double kerbWave = Sin(s * 11.2) * verge * paceBump;
            RoadRumble = (float)Min(1, paceBump * (.22 + .52 * verge + .36 * Min(1, absSlip * 3.2)));
            double targetHeave = .0085 * roadWave + .014 * kerbWave - .0014 * Abs(lastLong);
            heaveRate += (targetHeave - heave) * 180 * dt - 18.5 * heaveRate * dt;
            heave += heaveRate * dt;
            rollRate += (-.0076 * ay - roll) * 148 * dt - 15.8 * rollRate * dt;
            pitchRate += (.0066 * (u < .05 ? 0 : ax) - pitch) * 168 * dt - 17.6 * pitchRate * dt;
            roll += rollRate * dt;
            pitch += pitchRate * dt;

            // Independent per-wheel vertical displacement (FL=0, FR=1, RL=2, RR=3) combining
            // chassis roll/pitch reaction and staggered axle road micro-bumps.
            double flBump = (Sin((s + 1.12) * 2.1 - .4) * .6 + Sin((s + 1.12) * 5.9) * .4) * (.011 + .020 * verge) * paceBump;
            double frBump = (Sin((s + 1.12) * 2.1 + .7) * .6 + Sin((s + 1.12) * 5.9 + 1.2) * .4) * (.011 + .020 * verge) * paceBump;
            double rlBump = (Sin((s - 1.45) * 2.1 - .4) * .6 + Sin((s - 1.45) * 5.9) * .4) * (.011 + .020 * verge) * paceBump;
            double rrBump = (Sin((s - 1.45) * 2.1 + .7) * .6 + Sin((s - 1.45) * 5.9 + 1.2) * .4) * (.011 + .020 * verge) * paceBump;
            wheelLift[0] = (float)Max(-.042, Min(.042, flBump + pitch * .26 - roll * .28 - heave * .55));
            wheelLift[1] = (float)Max(-.042, Min(.042, frBump + pitch * .26 + roll * .28 - heave * .55));
            wheelLift[2] = (float)Max(-.042, Min(.042, rlBump - pitch * .30 - roll * .32 - heave * .55));
            wheelLift[3] = (float)Max(-.042, Min(.042, rrBump - pitch * .30 + roll * .32 - heave * .55));

            // 6-speed close-ratio rally gearbox, RPM & exhaust lift-off/shift backfire pulses.
            double speedNow = Sqrt(u*u + v*v);
            int prevGear = gear;
            if (gear < 6 && speedNow > GearTop[gear]) gear++;
            else if (gear > 1 && speedNow < GearTop[gear - 1] * .76) gear--;
            if (gear != prevGear)
            {
                shiftCut = gear > prevGear ? 1.0 : .65;
                if (speedNow > 12 && backfireHold <= 0)
                {
                    backfire = gear > prevGear ? .92 : 1.0;
                    backfireHold = .24;
                }
            }
            if (prevGas > .65 && gas < .15 && speedNow > 16 && backfireHold <= 0)
            {
                backfire = Min(1.0, .62 + (speedNow - 16) * .018);
                backfireHold = .34;
            }
            prevGas = gas;
            shiftCut = Max(0, shiftCut - dt * 9.5);
            backfire = Max(0, backfire - dt * 8.2);
            backfireHold = Max(0, backfireHold - dt);
            double gearLo = gear > 1 ? GearTop[gear - 1] * .62 : 0;
            double gearSpan = Max(4.0, GearTop[gear] - gearLo);
            double targetRpm = Max(.12, Min(1.0, (speedNow - gearLo) / gearSpan + .08 * gas + .06 * Min(1, absSlip * 3) * gas - .18 * shiftCut));
            rpm += (targetRpm - rpm) * Min(1, dt * 16);

            hitCooldown = Max(0, hitCooldown-dt);
            Move(dt, k, width, slopeCos, bankCos);
        }

        // Integrate the road frame at mid-step. This also preserves the distance advantage of
        // an inside line: the same ground speed moves further along the reference arc.
        void Travel(double dt, double k, double slopeCos, double bankCos)
        {
            double ds = (u*Cos(heading) - v*Sin(heading)) * slopeCos * dt / Max(.4, 1-k*x);
            double mid = heading + .5 * (yaw*dt - k*ds);
            double dx = (u*Sin(mid) + v*Cos(mid)) * bankCos * dt;
            ds = (u*Cos(mid) - v*Sin(mid)) * slopeCos * dt / Max(.4,1-k*(x+.5*dx));
            s += ds;
            x += dx;
            heading += yaw*dt - k*ds;
            if (heading > PI) heading -= 2*PI;
            if (heading < -PI) heading += 2*PI;
        }

        // Extremal point on the rectangular body measured against an osculating arc.
        // An outside rail touches a corner. An inside rail can also touch mid-door:
        // project the centre of the turn onto the body in vehicle coordinates.
        double Reach(double k, int side, out double arm, out double angle)
        {
            double sin = Sin(heading), cos = Cos(heading);
            double l, w;
            if (k*side > 0)
            {
                double radius = 1/k - x;
                l = BodyHalfLength * Signed(radius*sin / BodyHalfLength);
                w = BodyHalfWidth * Signed(radius*cos / BodyHalfWidth);
            }
            else
            {
                l = side * Sign(sin) * BodyHalfLength;
                w = side * Sign(cos) * BodyHalfWidth;
                if (sin == 0 && k != 0) l = BodyHalfLength;
                if (cos == 0 && k != 0) w = BodyHalfWidth;
            }
            double a = x + l*sin + w*cos, b = l*cos - w*sin;
            double p = 1-k*a, q = k*b;
            angle = heading - Atan2(q,p);
            arm = l*Cos(angle) - w*Sin(angle);
            return side * (a - q*b / (Sqrt(p*p + q*q) + p));
        }

        void Move(double dt, double k, double width, double slopeCos, double bankCos)
        {
            double s0=s, h0=heading, x0=x;
            Travel(dt, k, slopeCos, bankCos);
            // A circumscribed disc rejects most sweeps without evaluating any corners.
            width -= GuardSkin;
            if (Abs(x) + BodyRadius + .35 < width) { lastSide = 0; return; }
            int side = x > 0 ? 1 : -1;
            double end = Reach(k, side, out _, out _) - width;
            // A front hit followed by the rear bumper brushing the same flank is one hit.
            if (end < -.35 || side != lastSide) lastSide = 0;
            if (end <= 0) return;
            s=s0; heading=h0; x=x0;
            double gap = Max(0,width - Reach(k,side,out _,out _));
            double before = dt * gap / (gap + end);
            Travel(before, k, slopeCos, bankCos);
            x -= side * (Reach(k, side, out double arm, out double angle) - width);
            double nx=side*Sin(angle), ny=side*Cos(angle);
            double normal = nx*u + ny*v;
            double closing = Max(0, normal + side*arm*yaw);

            // A long guardrail spreads a glancing contact across the flank. Limit the spin
            // impulse and dissipate energy along the rail to prevent profitable wall riding.
            if (side*angle > .2 && side*angle < 1.7) arm = Max(.8,arm);
            double spin = -side*closing*arm / (YawInertiaPerMass + arm*arm);
            spin = 1.1 * Signed(spin/1.1);
            double impulse = Max(0, Max(normal, closing + side*arm*spin)) + .105 * closing;
            double along = Abs(ny*u-nx*v);
            double friction = Min((.32 + .018*along) * impulse * Unit(along/9), along);
            scrub = Max(scrub,Unit((closing - .3)/5.2));
            double tangent = friction * Sign(ny*u - nx*v);
            u = Max(0,u - nx*impulse - ny*tangent);
            v -= ny*impulse - nx*tangent;
            yaw += spin;
            if (closing > .6 && (lastSide != side || hitCooldown <= 0 && closing > 2))
            {
                Hits++;
                lastSide = side;
                Impact = Max(Impact, (float)Unit(closing/10));
                rollRate += side * .63 * Impact;
            }
            hitCooldown = .4;
            Travel(dt-before, k, slopeCos, bankCos);
            x -= side * Max(0, Reach(k,side,out _,out _) - width);
        }
    }
}
