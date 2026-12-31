#if UNITY_EDITOR
using System;
using System.Collections;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Gameplay;
using SpaceAndCrafts.Player;
using UnityEngine;

namespace SpaceAndCrafts.Debugging
{
    // Stages an explicitly supplied, freshly spawned encounter in an isolated session.
    public static class RainbowLandCombatProbe
    {
        public static IEnumerator RunPatrol(SplatMotor motor, SplatInputReader input, Camera camera,
            Action<bool, string> done)
        {
            var director = UnityEngine.Object.FindAnyObjectByType<RainbowExpansePatrols>();
            const int index = 3;
            if (director == null || director.PatrolCount <= index || director.IsCleared(index)
                || !Stage(motor, director.PatrolCenter(index) + Vector3.back * 16f))
            {
                done(false, "Graphite Ridge patrol or staging ground unavailable.");
                yield break;
            }
            float deadline = Time.time + 5f;
            while (!director.IsSpawned(index) && Time.time < deadline) yield return null;
            ScrapMite scissors = null;
            ScrapSpitter pencil = null;
            for (int i = 0; i < director.ActorCount(index); i++)
            {
                var actor = director.Actor(index, i);
                if (actor == null) continue;
                scissors = actor.GetComponent<ScrapMite>() ?? scissors;
                pencil = actor.GetComponent<ScrapSpitter>() ?? pencil;
            }
            if (scissors == null || pencil == null || !director.HasWarning(index))
            {
                done(false, $"Graphite Ridge spawned={director.IsSpawned(index)}, scissors={scissors != null}, pencil={pencil != null}, warning={director.HasWarning(index)}.");
                yield break;
            }
            yield return Run(motor, input, camera, scissors, pencil, done);
        }

        private static bool Stage(SplatMotor motor, Vector3 position)
        {
            var controller = motor.GetComponent<CharacterController>();
            if (controller == null || !Physics.Raycast(position + Vector3.up * 30f, Vector3.down,
                out var hit, 70f, SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore)) return false;
            float bottom = (controller.center.y - controller.height * .5f) * motor.transform.lossyScale.y;
            controller.enabled = false;
            motor.transform.position = hit.point + Vector3.up * (-bottom + controller.skinWidth + .1f);
            controller.enabled = true;
            motor.HardResetState();
            Physics.SyncTransforms();
            return true;
        }

        private static bool Aim(SplatInputReader input, Camera camera, Vector3 point)
        {
            var local = camera.transform.InverseTransformPoint(point);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z)) * Mathf.Rad2Deg;
            input.DebugSetLook(new Vector2(Mathf.Clamp(yaw / 25f, -1f, 1f), Mathf.Clamp(pitch / 20f, -1f, 1f)));
            return Mathf.Abs(yaw) < 2f && Mathf.Abs(pitch) < 2f;
        }

        public static IEnumerator Run(SplatMotor motor, SplatInputReader input, Camera camera,
            ScrapMite scissors, ScrapSpitter pencil, Action<bool, string> done)
        {
            if (!PersistentStoragePaths.IsEditorIsolatedSessionActive || motor == null || input == null
                || camera == null || scissors == null || pencil == null)
            {
                done(false, "Isolated session, player, camera and fresh scissors/pencil required.");
                yield break;
            }

            try
            {
                if (!Stage(motor, scissors.transform.position + Vector3.back * 1.2f))
                {
                    done(false, "Scissor approach has no ground.");
                    yield break;
                }
                bool telegraph = false, stroke = false, recovery = false, boundary = false;
                float deadline = Time.time + 6f;
                while (scissors != null && Time.time < deadline)
                {
                    telegraph |= scissors.IsAttackTelegraphingForDiagnostics;
                    boundary |= scissors.IsAttackTelegraphingForDiagnostics && scissors.StrikeBoundaryVisibleForDiagnostics;
                    stroke |= scissors.AttackStrokeWeightForDiagnostics > .25f;
                    recovery |= scissors.AttackSettleWeightForDiagnostics > .1f;
                    if (telegraph && stroke && recovery && boundary) break;
                    yield return null;
                }

                if (pencil == null || !Stage(motor, pencil.transform.position + Vector3.back * 4f))
                {
                    done(false, $"Scissors tell={telegraph}, stroke={stroke}, recovery={recovery}, boundary={boundary}; pencil approach unavailable.");
                    yield break;
                }

                bool locked = false, held = false, fired = false, moved = false;
                float dodgeDistance = 0f;
                // Observe a fresh lock after staging rather than the last frame of an existing shot.
                bool sawUnlocked = !pencil.IsAimLockedForDiagnostics;
                int shots = pencil.FireCountForDiagnostics;
                deadline = Time.time + 8f;
                while (pencil != null && Time.time < deadline)
                {
                    Aim(input, camera, pencil.transform.position + Vector3.up * .5f);
                    if (!pencil.IsAimLockedForDiagnostics) sawUnlocked = true;
                    if (sawUnlocked && pencil.IsAimLockedForDiagnostics)
                    {
                        locked = true;
                        var lockedPoint = pencil.LockedAimPositionForDiagnostics;
                        var start = motor.transform.position;
                        held = true;
                        int lockedFrames = 0;
                        float dodgeEnd = Time.time + .40f;
                        while (pencil != null && Time.time < dodgeEnd)
                        {
                            input.DebugSetMove(Vector2.right);
                            if (pencil.IsAimLockedForDiagnostics)
                            {
                                lockedFrames++;
                                held &= Vector3.Distance(lockedPoint, pencil.LockedAimPositionForDiagnostics) < .02f;
                            }
                            yield return null;
                        }
                        held &= lockedFrames > 1;
                        // Input is consumed by the motor on its next Update. Keep it
                        // held for that update even when an editor frame was slow.
                        yield return null;
                        dodgeDistance = Vector3.ProjectOnPlane(motor.transform.position - start, Vector3.up).magnitude;
                        moved = dodgeDistance > .15f;
                        input.DebugSetMove(Vector2.zero);
                        while (pencil != null && pencil.FireCountForDiagnostics == shots && Time.time < deadline)
                            yield return null;
                        fired = pencil != null && pencil.FireCountForDiagnostics > shots;
                        break;
                    }
                    yield return null;
                }

                bool hit = false, stagger = false, interrupted = false;
                int hits = pencil != null ? pencil.WaterShotsReceivedForDiagnostics : 0;
                float nextShot = 0f;
                deadline = Time.time + 9f;
                while (pencil != null && Time.time < deadline && !hit)
                {
                    bool aimed = Aim(input, camera, pencil.transform.position + Vector3.up * .5f);
                    if (pencil.IsAimLockedForDiagnostics && aimed && Time.time >= nextShot)
                    {
                        input.DebugPulseWaterGun();
                        nextShot = Time.time + .45f;
                    }
                    hit = pencil.WaterShotsReceivedForDiagnostics > hits;
                    if (hit)
                    {
                        stagger = pencil.IsWaterStaggeredForDiagnostics;
                        interrupted = !pencil.IsAimLockedForDiagnostics;
                    }
                    yield return null;
                }

                bool pass = telegraph && stroke && recovery && boundary && locked && held && moved && fired && hit && stagger && interrupted;
                done(pass, $"Scissors tell={telegraph}, stroke={stroke}, recovery={recovery}, boundary={boundary}; pencil lock={locked}, stable={held}, dodge movement={moved} ({dodgeDistance:F2}m), fired={fired}, water hit={hit}, stagger={stagger}, interrupted={interrupted}. Staging used.");
            }
            finally { input.DebugClear(); }
        }
    }
}
#endif
