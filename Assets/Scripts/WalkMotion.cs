using UnityEngine;

// The horizontal plane is (world x, world z). Integrate the motor before Move,
// then give it the distance actually accepted by the CharacterController.
public sealed class WalkMotion
{
    struct Spring
    {
        public Vector2 value, rate;

        // Closed form of x'' + 2w x' + w²(x - target) = 0 with a held target.
        // The integral matters for short taps and the last few cm of braking.
        public Vector2 Advance(Vector2 target, float w, float dt)
        {
            Vector2 error = value - target;
            Vector2 slope = rate + w * error;
            float decay = Mathf.Exp(-w * dt);
            Vector2 travel = target * dt + ((error + slope / w) * (1f - decay) - slope * (dt * decay)) / w;
            value = target + (error + slope * dt) * decay;
            rate = (rate - slope * (w * dt)) * decay;
            return travel;
        }
    }

    Spring motor, weight, turn, blend;
    Vector2 previousVelocity, requested;
    float phase, rest, breath;
    bool right;
    public Vector3 Offset { get; private set; }
    public Vector3 Angles { get; private set; }
    public float Pace { get; private set; }
    public bool RightFoot => right;
    public Vector2 Velocity => motor.value;

    public WalkMotion() { Reset(); }

    public void Reset()
    {
        motor = weight = turn = blend = default;
        previousVelocity = requested = Vector2.zero;
        phase = .5f;
        rest = breath = Pace = 0;
        Offset = Angles = Vector3.zero;
    }

    public Vector2 Plan(Vector2 input, float yaw, float speed, float dt)
    {
        input = Vector2.ClampMagnitude(input, 1f);
        input.x *= .88f;
        if (input.y < 0) input.y *= .79f;
        float sine = Mathf.Sin(yaw * Mathf.Deg2Rad), cosine = Mathf.Cos(yaw * Mathf.Deg2Rad);
        Vector2 goal = speed * new Vector2(input.x * cosine + input.y * sine, input.y * cosine - input.x * sine);
        bool braking = goal.sqrMagnitude < .000001f;
        if (braking && motor.value.sqrMagnitude < .000004f && motor.rate.sqrMagnitude < .0025f)
            motor = default;
        requested = motor.Advance(goal, braking ? 34f : 21f, dt);
        return requested;
    }

    public bool Resolve(Vector2 travel, bool grounded, float yaw, Vector2 look, float speed, float dt)
    {
        // Lose only the blocked component. Keeping the tangent allows sliding
        // along a wall without storing an impulse that springs out at the corner.
        Vector2 rejected = requested - travel;
        // Ignore round-off from differencing positions at the far end of the hall.
        if (Mathf.Abs(rejected.x) < .000002f) rejected.x = 0;
        if (Mathf.Abs(rejected.y) < .000002f) rejected.y = 0;
        if (rejected.sqrMagnitude > .0000000001f && Vector2.Dot(rejected, requested) > 0f)
        {
            Vector2 normal = rejected.normalized;
            motor.value -= normal * Mathf.Max(0, Vector2.Dot(motor.value, normal));
            motor.rate -= normal * Mathf.Max(0, Vector2.Dot(motor.rate, normal));
        }

        float distance = travel.magnitude;
        float actualSpeed = grounded ? distance / dt : 0f;
        Pace = Mathf.Clamp01(actualSpeed / speed);
        bool contact = false;
        if (actualSpeed > .015f)
        {
            rest = 0;
            // Shorter steps when creeping. The same crossing drives both the
            // alternating sole strike and the low point of the camera arc.
            phase += distance / (.39f + .37f * Mathf.Sqrt(Pace));
            if (phase >= 1f)
            {
                phase -= 1f;
                right = !right;
                contact = true;
            }
        }
        else
        {
            rest += dt;
            if (rest > .35f) phase = .5f;
        }

        Vector2 acceleration = (motor.value - previousVelocity) / dt;
        previousVelocity = motor.value;
        float sine = Mathf.Sin(yaw * Mathf.Deg2Rad), cosine = Mathf.Cos(yaw * Mathf.Deg2Rad);
        Vector2 load = new Vector2(acceleration.x * cosine - acceleration.y * sine,
                                    acceleration.y * cosine + acceleration.x * sine);
        weight.Advance(Vector2.ClampMagnitude(load / 11f, 1f), 19f, dt);
        turn.Advance(Vector2.ClampMagnitude(look / (dt * 190f), 1f), 24f, dt);
        blend.Advance(new Vector2(Pace, Mathf.SmoothStep(0f, 1f, (rest - .2f) / .7f)), 21f, dt);

        float walk = blend.value.x;
        float lateral = (right ? 1 : -1) * Mathf.Sin(phase * Mathf.PI) * walk;
        float rise = -Mathf.Cos(phase * 2f * Mathf.PI) * walk;
        float strafe = (motor.value.x * cosine - motor.value.y * sine) / speed;
        breath += dt * (2f * Mathf.PI / 4.6f);
        if (breath >= 2f * Mathf.PI) breath -= 2f * Mathf.PI;
        float inhale = Mathf.Sin(breath) * blend.value.y;

        // Reconstruct from the eye anchor every tick. Only the secondary
        // response lags behind the mouse/finger, never the player's aim.
        Offset = new Vector3(.012f * lateral - .008f * weight.value.x + .005f * strafe,
                              .013f * rise + .0018f * inhale,
                             -.009f * weight.value.y + .002f * rise);
        Angles = new Vector3(.11f * rise - .21f * weight.value.y + .19f * turn.value.y - .036f * inhale,
                            -.14f * lateral - .32f * turn.value.x,
                            -.20f * lateral - .39f * strafe + .32f * weight.value.x - .33f * turn.value.x);
        return contact;
    }
}
