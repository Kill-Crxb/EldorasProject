#ifndef CRAB_VFX_CLOCK_INCLUDED
#define CRAB_VFX_CLOCK_INCLUDED

// The effect's held time from its StepClock (x), when its timing is on (y = 1), so the shader's noise, scroll and
// dissolve step with the sim instead of sliding under it. Unset (0) = the engine's smooth time, as before.

float4 _VfxClock;

// Global from StepTime.On: 1 = frame holds opt-in, 0 (unset) = smooth.
float _VfxStepping;

float VfxTime()
{
    return _VfxClock.y > 0.5 ? _VfxClock.x : _Time.y;
}

// t held to whole beats of rate, only while stepping is on.
float VfxHold(float t, float rate)
{
    return (_VfxStepping < 0.5 || rate <= 0.5) ? t : floor(t * rate) / rate;
}

#endif
