"""Text-level isolated ablations. Neither steering nor traction reads the route."""
def replace(s,old,new):
    if s.count(old)!=1:raise ValueError(old)
    return s.replace(old,new)
def tune(src,name):
    for mod in name.split('-'):
        if mod=='base':continue
        if mod.startswith('eb'):
            # Proportion braking with the supported weight on each axle.
            margin=(int(mod[2:])-20)/1000
            src=replace(src,'double xf = .49 * drive - .635 * stop, xr = .51 * drive - .365 * stop;',f'''// The rear axle unloads under braking. Reduce rear brake effort
            // before it locks and loses all lateral authority on corner exit.
            double bias = Max(.635, Min(.765, front + {margin:.3f}));
            double xf = .49 * drive - bias * stop, xr = .51 * drive - (1-bias) * stop;''')
        elif mod.startswith('floor'):
            ratio=int(mod[5:])/100
            src=replace(src,'(1 - .27*ry*ry);',f'({ratio:.2f} - .27*ry*ry);')
        elif mod.startswith('damp'):
            k=int(mod[4:])
            src=replace(src,'- 9.5 * surplus;',f'- 9.5 * surplus + {k} * brake * Atan2(v, refSpeed);')
        elif mod=='gyro':
            # Ablation inspired by the reviewed model's signed yaw stabilization,
            # not a copy of its wheel colliders or a claim of matching that rig.
            src=replace(src,'- 9.5 * surplus;', '''- 9.5 * surplus;
            yawAcc -= .20 * Unit(u/25) * Abs(yawAcc) * Signed(yaw/.28);''')
        elif mod.startswith('yaw'):
            factor=int(mod[3:])
            src=replace(src,'- .42*yaw;',f'- .42*yaw - {factor/10:.1f}*yaw*Unit(u/20);')
        elif mod.startswith('release'):
            gain=int(mod[7:])/10
            src=replace(src,'- 9.5 * surplus;',f'''- 9.5 * surplus;
            // Dissipate only rotation beyond the steering rack's rolling rate.
            double requested = u * Tan(delta) / Base;
            double trailing = Max(0, Abs(yaw) - Max(0, Sign(yaw)*requested));
            yawAcc -= {gain:.1f} * Unit(u/20) * Sign(yaw) * trailing;''')
        elif mod.startswith('relax'):
            gain=int(mod[5:])/10
            src=replace(src,'- 9.5 * surplus;',f'''- 9.5 * surplus;
            double returning = 1 - Unit(steer * Sign(yaw) * 1.35);
            yawAcc -= {gain:.1f} * returning * Unit(u/20)*yaw;''')
        elif mod.startswith('trim'):
            gain=int(mod[4:])/10
            src=replace(src,'- 9.5 * surplus;',f'''- 9.5 * surplus;
            double lateral = Unit((Abs(v)-.12)/1.4);
            yawAcc -= {gain:.1f} * lateral * Unit(u/20) * yaw;''')
        elif mod.startswith('back'):
            low=int(mod[4:])/1000
            src=replace(src,'if (steer*yaw < -.15 && Abs(key)<.45) rate = 10;',f'if (steer*yaw < -.15 && Abs(key)<.45 && Abs(v)>Max(.1,u*{low:.3f})) rate = 10;')
        elif mod.startswith('sweep'):
            # Preserve the initial response to a tap, ease the middle of a
            # sustained keystroke, and keep fast release and countersteer.
            depth=int(mod[5:])/100
            src=replace(src,'if (steer*yaw < -.15',f'''if (steer*key > 0 && steer*yaw >= 0)
                    rate *= 1 - {depth:.2f} * pace * Unit((Abs(key)-.18)*4) * Unit((.88-Abs(key))*5);
                if (steer*yaw < -.15''')
        elif mod.startswith('rise'):
            rate=int(mod[4:])/10
            src=replace(src,'4.1 + 1.5 * pace',f'4.1 + {rate-4.1:.2f} * pace')
        elif mod.startswith('ramp'):
            rate=int(mod[4:])/10
            src=replace(src,'if (key*steer < 0) rate = 24;',f'''if (steer != 0 && Abs(key) >= .28 && Abs(key) < .64) rate = {rate:.2f};
                if (key*steer < 0) rate = 24;''')
        elif mod.startswith('gain'):
            ratio=int(mod[4:])/100
            src=replace(src,'if (Progressive) steer *= .62 + .38*Abs(steer);',f'''if (Progressive) steer *= digital ? {ratio:.2f} + {1-ratio:.2f}*Abs(steer) : .62 + .38*Abs(steer);''')
        elif mod.startswith('lock'):
            ratio=int(mod[4:])/100
            src=replace(src,'double delta = steer * limit;',f'''if (digital) limit *= 1 - {ratio:.2f} * Unit((u - 10)/8);
            double delta = steer * limit;''')
        else:raise KeyError(name)
    return src
