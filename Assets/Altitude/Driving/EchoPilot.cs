using static System.Math;

namespace Altitude
{
    /// QA input generator. Calls no car mutators and can only return the same three axes as a player.
    public static class EchoPilot
    {
        static double Clamp(double x, double low, double high) => Max(low, Min(high, x));

        public static void Read(RallyCar car, out float steer, out float throttle, out float brake,
                                float risk = .5f)
        {
            double pace = Clamp(risk, 0, 1);
            double speed = car.Speed;
            float s = car.S;
            double ceiling = 27 + 12*pace;
            double targetSquared = ceiling*ceiling;
            double lateral = 6.2 + 2.9 * pace;
            double decel = 4.6 + 2.1 * pace;
            for (int i=0; i<=174; i+=3)
            {
                double curve = Abs(EchoRoute.Curvature(s+i));
                if (curve < .002) continue;
                double limit = lateral/curve + 2*decel*Max(0, i-2-.31*speed);
                targetSquared = Min(targetSquared, limit);
            }

            double error = Sqrt(targetSquared) - speed;
            double coast = .19 + .00158*speed*speed + .91*Min(1,speed/4)
                           + 9.81*EchoRoute.Grade(s);
            double drive = Min(7.10,134/Max(1,speed)) + .91;
            double pedal = error * 3.2 + coast;
            throttle = (float)Clamp(pedal / drive, 0, 1);
            brake = (float)Clamp(-pedal / 9.2, 0, 1);

            // Integrate the lateral position of a target ahead from the road's curvature.
            // A longer preview at higher speed keeps the commanded wheel angle continuous.
            double look = Max(7, .59 * speed);
            double curvature = 0;
            const int Samples = 8;
            for (int i=0; i<Samples; i++)
            {
                double f = (i+.5)/Samples;
                curvature += (2-2*f)/Samples * EchoRoute.Curvature(s+(float)(f*look));
            }
            double targetX = pace * Clamp(curvature*48, -1.4, 1.4);
            double trackError = car.Offset - targetX + look * Sin(car.Heading + car.Slip);
            double k = curvature / Max(.75, 1-curvature*car.Offset) - 2*trackError/(look*look);
            double ay = k*speed*speed - 9.81*EchoRoute.Bank(s);
            double wheel = Atan(2.57 * k) + (.00118+.000007*ay*ay)*ay;
            double limitAngle = Atan(40 / (speed*speed + 58)) + .060;
            double input = Clamp(wheel/limitAngle, -1, 1);
            if (car.Progressive)
                input = Sign(input) * (Sqrt(.62*.62 + 4*.38*Abs(input))-.62)/(.76);
            steer = (float)input;
        }

        public static void Blind(float elapsed, out float steer, out float throttle, out float brake)
        {
            // Open-loop key sequence. Includes full throttle into the first wall, brake, coast and release.
            throttle = elapsed >= 0 && (elapsed < 5.8f || elapsed >= 7.1f && elapsed < 10.2f) ? 1 : 0;
            brake = elapsed >= 5.8f && elapsed < 7.1f || elapsed >= 10.2f && elapsed < 13f ? 1 : 0;
            steer = elapsed >= 2.45f && elapsed < 2.83f ? 1 :
                    elapsed >= 3.5f && elapsed < 4.1f ? -1 :
                    elapsed >= 7.1f && elapsed < 8.25f ? 1 : 0;
        }
    }
}
