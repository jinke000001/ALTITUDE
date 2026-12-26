using static System.Math;

namespace Altitude
{
    /// Fixed 120 Hz descent. S is horizontal station along the fall line.
    /// Right is positive. Ski heading + signed drift = surface travel angle.
    public sealed class SkiRun
    {
        const double Dt = 1.0 / 120, G = 9.81, Width = 25;
        double s, x, course, speed, edge, weight, tuck, plough, slip;
        double lift, vertical, airForward, airRight, lastSlope;
        bool onSnow = true, readSlope, onLip;
        int keyDirection, keyTicks;
        public float S => (float)s;
        public float Offset => (float)x;
        public float Speed => (float)speed;
        public float Heading => (float)(course - slip);
        public float Slip => (float)slip;
        public float EdgeLoad {get;private set;} // signed snow reaction in metres per second squared
        public float Edge => (float)edge;
        public float Weight => (float)weight;
        public float Tuck => (float)tuck;
        public float Plough => (float)plough;
        public float Powder => (float)Soft((Abs(x)-16)/8);
        public float Lift => (float)lift;
        public float LiftSpeed => onSnow ? 0 : (float)(vertical + airForward * lastSlope);
        public bool Grounded => onSnow;
        public float Landing { get; private set; }
        public float Impact { get; private set; }

        static double Limit(double n, double lo, double hi) => n < lo ? lo : n > hi ? hi : double.IsNaN(n) ? 0 : n;
        static double Unit(double n) => Limit(n,0,1);
        static double Soft(double n) { n = Unit(n); return n*n*(3-2*n); }
        static float Ramp(float n)
        {
            n = (float)Unit(n);
            return n*n*(3-2*n);
        }
        static double Approach(double from, double to, double step)
        {
            double d = to - from;
            return Abs(d) < step ? to : from + (d < 0 ? -step : step);
        }

        public void Reset(float s=0f, float offset=0f, float speed=0f, float heading=0f)
        {
            this.s = Limit(s,0,1e6);
            x = Limit(offset,-Width,Width);
            this.speed = Limit(speed,0,65);
            course = Limit(heading,-1.28,1.28);
            slip = lift = vertical = airForward = airRight = lastSlope = 0;
            Landing = Impact = 0;
            onSnow = true;
            readSlope = onLip = false;
            ClearInput();
        }

        // Pause and source changes remove stored pressure without changing momentum.
        public void ClearInput()
        {
            EdgeLoad = 0;
            edge = weight = tuck = plough = 0;
            keyDirection = keyTicks = 0;
        }

        /// Positive pitch sits back. Push tucks, brake opens the wedge.
        /// Slope = vertical drop / horizontal run. Kick is a one-shot upward m/s at a lip.
        public void Step(float steer, float pitch, float push, float brake, float slope, float kick=0f)
        {
            keyDirection = keyTicks = 0;
            Integrate(steer,pitch,push,brake,slope,kick,0);
        }

        /// Follow a packed strip at trackCenter metres across the hill. The
        /// strip increases resistance in soft snow without steering or boosting.
        /// Keyboard direction is discrete. A tap gives a small edge change,
        /// a sustained hold reaches the same range as continuous steering.
        public void StepTrail(float steer, float pitch, float push, float brake, float slope,
                              float trackCenter, float kick=0f, bool keyboard=false)
        {
            int side = keyboard ? Sign(Limit(steer,-1,1)) : 0;
            if (side == 0 || side != keyDirection) keyTicks = 0;
            keyDirection = side;
            if (side != 0)
            {
                steer = side*(.40f+.60f*Ramp((keyTicks/120f-1.08f)/.43f));
                keyTicks = Min(182,keyTicks+1);
            }
            float distance = Abs(Offset-(float)Limit(trackCenter,-Width,Width));
            float snow = Ramp((distance-1f)/2.5f);
            float v = Speed/25f;
            float drag = .8f*snow*(.18f+Min(1.4f,.82f*v*v));
            Integrate(steer,pitch,push,brake,slope,kick,drag);
        }

        void Integrate(float steer, float pitch, float push, float brake, float slope, float kick, float trailDrag)
        {
            double grade = Limit(slope,0,1);
            double inv = 1/Sqrt(1+grade*grade);
            double cmd = Limit(steer,-1,1);
            double back = Unit(pitch);
            double stop = Unit(brake);
            double forwardLean = Unit(-pitch);
            double seated = Max(back,stop);
            double lean = seated - Max(forwardLean,.66*Unit(push))*(1-seated);
            tuck = Approach(tuck,Max(Unit(push),.52*forwardLean)*(1-seated),Dt*5.8);
            weight = Approach(weight,lean,Dt*7.7);
            double wedge = Max(stop,.342*back);
            plough = Approach(plough,wedge,Dt*(wedge>plough?14.5:5.4));
            double release = cmd*edge<0 ? 18.5 : Abs(cmd)<Abs(edge) ? 12 : 7.9;
            edge = Approach(edge,cmd,Dt*release);
            Landing = (float)Max(0,Landing-Dt*2.6);
            Impact = EdgeLoad = 0;

            // A sudden steepening leaves the skis tangent to the previous surface.
            double launch = !onLip ? Limit(kick,0,8) : 0;
            onLip = kick > 0;
            if (onSnow && speed>2)
            {
                double oldGrade = readSlope ? lastSlope : grade;
                double forward = speed*Cos(course)/Sqrt(1+oldGrade*oldGrade);
                if (forward*(grade-oldGrade)+launch > G*Dt)
                {
                    onSnow = false;
                    airForward = forward;
                    airRight = speed*Sin(course);
                    vertical = -forward*oldGrade + launch;
                }
            }
            lastSlope = grade;
            readSlope = true;
            if (onSnow) Snow(grade,inv,trailDrag);
            else Fly(grade,inv);

            if (Abs(x)>Width)
            {
                double side = x>0 ? 1 : -1;
                x = side*Width;
                Impact = (float)Unit(speed*Abs(Sin(course))/10);
                if (onSnow)
                {
                    speed *= .68;
                    course = -.135*side;
                    slip = EdgeLoad = 0;
                }
                else airRight = -.14*airRight;
            }
        }

        void Snow(double grade, double inv, float trailDrag)
        {
            double front = Max(0,-weight-.66*tuck);
            double powder = Powder;
            double gravity = G*grade*inv;
            double outside = x<0 ? -1 : 1;
            double bank = Soft((Abs(x)-20)/4.8);
            double steer = edge - outside*bank*Max(0,outside*edge+.26);
            // Finite sidecut radius at low speed, finite snow pressure at racing
            // speed. Ski tails wash out under braking or through the deep shoulder.
            double turnLimit = Min(speed/(7.2+2.2*tuck-1.74*front), (20.6-2.25*tuck+4.25*front-3.2*powder-4*Landing)/Max(1,speed));
            double aim = steer*(.866-.074*tuck+.208*front+.15*plough);
            double demand = (aim-course)*(1.39+1.23*Unit(Abs(edge)*5.4)+.47*front-.18*tuck);
            double yaw = Limit(demand,-turnLimit,turnLimit);
            double load = speed*yaw + gravity*Sin(course);
            EdgeLoad = (float)load;
            double skid = (.034+.165*plough+.129*powder+.035*tuck-.018*front)*Limit(load/14,-1,1);
            slip = Approach(slip,-skid,Dt*1.32);

            double drag = (.00452-.00192*tuck+.0021*plough)*speed*speed;
            double resistance = trailDrag+.37+6.15*plough+1.55*plough*plough+powder*(.83+.0035*speed*speed);
            double carving = .47*Abs(load*slip)+.155*edge*edge;
            double next = Max(0,speed + (gravity*Cos(course)-resistance-drag-carving)*Dt);
            double mid = course+.5*yaw*Dt;
            double travel = .5*(speed+next)*Dt;
            s += travel*Cos(mid)*inv;
            x += travel*Sin(mid);
            course += yaw*Dt;
            speed = next;
        }

        void Fly(double grade, double inv)
        {
            // With the edges clear, steering only poses the skis. Landing
            // projects world velocity onto the new slope and absorbs the impact.
            double h = vertical+airForward*grade;
            lift += (h-.5*G*Dt)*Dt;
            vertical -= G*Dt;
            x += airRight*Dt;
            s += airForward*Dt;
            course = Atan2(airRight,airForward/inv);
            slip = Approach(slip,-.145*edge,Dt*.9);
            if (lift>0)
            {
                speed = Sqrt(airForward*airForward + airRight*airRight + vertical*vertical);
                return;
            }
            onSnow = true;
            lift = 0;
            double hard = Unit(-(vertical+airForward*grade)*inv/6.6);
            double unbalanced = Unit(Abs(weight+.16)*.7+Abs(slip)*4);
            Landing = (float)Unit(hard*(.62+.7*unbalanced));
            double along = Max(0,(airForward-vertical*grade)*inv);
            course = Atan2(airRight,along);
            speed = Sqrt(along*along+airRight*airRight)*(1-hard*(.023+.22*unbalanced));
        }
    }
}
