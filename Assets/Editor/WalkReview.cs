using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Replay the live controller against the generated house, without a rendering
// camera, listener, gameplay input or changes to the saved player.
static class WalkReview
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Walk test: " + message);
    }

    [MenuItem("Some Signal/Check walking and camera", true)]
    static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem("Some Signal/Check walking and camera")]
    public static void Run()
    {
        var player = Object.FindFirstObjectByType<CorridorWalk>();
        Check(player && player.view, "Generate the corridor first");
        Physics.SyncTransforms();
        float baseline = 0;
        foreach (int hz in new[] {30, 60, 90, 120})
        {
            float result = Replay(player, hz);
            if (baseline == 0f) baseline = result;
            Check(Mathf.Abs(result - baseline) < .012f, "frame-dependent braking distance");
        }
    }

    static float Replay(CorridorWalk player, int hz)
    {
        var root = new GameObject("Walk regression") { hideFlags = HideFlags.DontSave };
        try
        {
            var original = player.GetComponent<CharacterController>();
            var tr = root.transform;
            tr.position = new Vector3(0, .04f, 2.6f);
            var body = root.AddComponent<CharacterController>();
            body.height = original.height;
            body.center = original.center;
            body.radius = original.radius;
            body.skinWidth = original.skinWidth;
            body.stepOffset = original.stepOffset;
            body.minMoveDistance = original.minMoveDistance;
            var lens = new GameObject("Test eye").AddComponent<Camera>();
            lens.enabled = false;
            lens.transform.SetParent(tr, false);
            lens.transform.localPosition = player.view.localPosition;
            lens.aspect = 19.5f / 9;
            var source = player.view.GetComponent<Camera>();
            lens.nearClipPlane = source.nearClipPlane;
            lens.fieldOfView = source.fieldOfView;
            var actor = root.AddComponent<CorridorWalk>();
            actor.speed = player.speed;
            actor.view = lens.transform;
            actor.BindForReview();
            Physics.SyncTransforms();

            float dt = 1f / hz;
            Vector2 idle = Vector2.zero;
            int RunFor(int frames, Vector2 move, Vector2 look = default)
            {
                int count = 0;
                for (int i = 0; i < frames; i++)
                    if (actor.ReviewTick(move, look, dt)) count++;
                return count;
            }
            RunFor(hz / 2, idle);
            Check(body.isGrounded, "not grounded at spawn");
            float neutral = player.view.localPosition.y;
            int contacts = 0;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 2 * hz; i++)
            {
                bool step = actor.ReviewTick(Vector2.up, idle, dt);
                float bob = lens.transform.localPosition.y - neutral;
                if (step)
                {
                    contacts++;
                    Check(bob < -.005f, "footfall out of phase with camera");
                }
                min = Mathf.Min(min, bob);
                max = Mathf.Max(max, bob);
            }
            float release = tr.position.z;
            contacts += RunFor(hz, idle);
            float coast = tr.position.z - release;
            float distance = tr.position.z - 2.6f;
            Debug.Log($"Walk test {hz} Hz: {distance:F5} m with {coast:F5} m brake, {contacts} contacts, bob [{min*1000:F2},{max*1000:F2}] mm");
            Check(coast > .07f && coast < .115f && contacts == 4, "braking or gait");
            Check(min > -.016f && max < .016f && max - min > .018f, "head travel");
            Check(Mathf.Abs(lens.transform.localPosition.y - neutral) < .002f, "idle recovery");

            RunFor(hz, Vector2.left); // Front of the cabinet at x=-0.4.
            float cabinet = tr.position.x;
            Check(cabinet > -.17f && cabinet < -.06f, "missed cabinet");
            Check(RunFor(hz, Vector2.left) == 0, "walking into furniture produced steps");
            RunFor(hz / 2, Vector2.left + Vector2.up);
            Check(tr.position.z > 6.10f && tr.position.x > -.17f, "blocked wall tangent");
            RunFor(3 * hz, Vector2.up);
            float bay = tr.position.z;
            Check(bay > 8.75f && bay < 8.87f && lens.transform.position.z < 9f, "window clearance");
            Check(RunFor(hz, Vector2.up) == 0, "walking into window produced steps");
            RunFor(hz, idle, new Vector2(90f, 30f) * dt);
            RunFor(hz, idle);
            Check(Quaternion.Angle(lens.transform.rotation, Quaternion.Euler(-30f,90f,0)) < .1f, "aim drift");
            RunFor(hz, Vector2.up);
            Check(tr.position.x > 1f, "turn into gallery");
            float before = tr.position.x;
            RunFor(hz/2, Vector2.down);
            Check(tr.position.x < before - .25f, "reversal");
            actor.ResetForReview();
            var stopped = tr.position;
            Check(RunFor(hz, idle) == 0 && Vector3.Distance(stopped, tr.position) < .002f, "motion after reset");
            Debug.Log($"Walk test {hz} Hz: cabinet x={cabinet:F3}, bay z={bay:F3}, slide, blocked gait, aim, turn, reversal and reset OK");
            return distance;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
