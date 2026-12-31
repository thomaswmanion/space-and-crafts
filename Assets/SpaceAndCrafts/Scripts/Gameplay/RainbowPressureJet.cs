using System;
using SpaceAndCrafts.AI;
using SpaceAndCrafts.Core;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Water pressure releases a reusable forward jet for a nearby player.</summary>
    public sealed class RainbowPressureJet : MonoBehaviour, IWaterReactiveCraft
    {
        public bool IsPortable { get; private set; }
        public static event Action<RainbowPressureJet> Launched;
        public void BindPortableRecord(PortableCraftRecord record) => IsPortable = record != null;
        public Vector3 TargetPosition => transform.position + Vector3.up * 1.1f;
        public Vector3 LaunchDirection => transform.forward;
        public int LaunchCountForDiagnostics { get; private set; }
        public float LastLaunchTimeForDiagnostics { get; private set; } = -100f;
        private float _readyAt;
        private GameObject _burst;
        private Transform _rotor;
        private readonly Transform[] _stream = new Transform[5];
        private readonly Vector3[] _streamRest = new Vector3[5];
        private readonly Vector3[] _streamSize = new Vector3[5];

        private void Awake()
        {
            var target = gameObject.AddComponent<SphereCollider>();
            // Water can target triggers. Splat must pass through the wheel
            // during the launch toward the landing pad.
            target.isTrigger = true;
            target.center = Vector3.up * 1.1f;
            target.radius = .72f;
            var art = new GameObject("Pressure Jet assembly").transform;
            art.SetParent(transform, false);
            var blue = new Color(.22f, .70f, .94f);
            var gold = new Color(1f, .72f, .25f);
            RainbowFieldPairInventions.Piece(art, PrimitiveType.Cylinder, Vector3.up * .12f,
                new Vector3(1.05f, .12f, 1.05f), gold);
            RainbowFieldPairInventions.Piece(art, PrimitiveType.Cylinder, Vector3.up * .65f,
                new Vector3(.38f, .52f, .38f), blue);
            // The base arrow points in the same local direction as the launch.
            var arrow = new GameObject("Launch direction").transform;
            arrow.SetParent(art, false);
            RainbowFieldPairInventions.Piece(arrow, PrimitiveType.Cube, new Vector3(0, .19f, .62f),
                new Vector3(.10f, .04f, .45f), gold);
            for (int side = -1; side <= 1; side += 2)
            {
                RainbowFieldPairInventions.Piece(arrow, PrimitiveType.Cube,
                    new Vector3(side * .105f, .19f, .81f), new Vector3(.09f, .04f, .32f), gold);
                arrow.GetChild(arrow.childCount - 1).localRotation = Quaternion.Euler(0, -side * 45f, 0);
            }
            _rotor = new GameObject("Pressure wheel").transform;
            _rotor.SetParent(art, false);
            _rotor.localPosition = Vector3.up * 1.1f;
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * .5f;
                RainbowFieldPairInventions.Piece(_rotor, PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(a) * .52f, 0, Mathf.Sin(a) * .52f),
                    new Vector3(.32f, .36f, .32f), gold);
            }
            _burst = new GameObject("Water jet");
            _burst.transform.SetParent(art, false);
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                RainbowFieldPairInventions.Piece(_burst.transform, PrimitiveType.Sphere,
                    new Vector3(0, 1f + i * .10f, 1f + i * .72f),
                    Vector3.one * (.38f - i * .045f), blue);
                _stream[index] = _burst.transform.GetChild(index);
                _streamRest[index] = _stream[index].localPosition;
                _streamSize[index] = _stream[index].localScale;
            }
            _burst.SetActive(false);
        }

        public bool ReceiveWaterShot(Vector3 impactPoint, Vector3 shotDirection, float staggerSeconds)
        {
            if (Time.time < _readyAt) return false;
            var motor = FindAnyObjectByType<SplatMotor>();
            if (motor == null || Vector3.Distance(motor.transform.position, transform.position) > 4.5f)
            {
                GameplayFeedback.Toast("Stand beside the jet and spray its wheel.");
                return false;
            }
            _readyAt = Time.time + 2f;
            LastLaunchTimeForDiagnostics = Time.time;
            LaunchCountForDiagnostics++;
            motor.ApplyCraftedLaunch(LaunchDirection * 12f + Vector3.up * 6f, .85f);
            Launched?.Invoke(this);
            if (_burst != null) _burst.SetActive(true);
            GameplayFeedback.Toast("Pressure Jet! Water pushes Splat forward.");
            return true;
        }

        private void Update()
        {
            bool active = Time.time - LastLaunchTimeForDiagnostics < .6f;
            if (_rotor != null) _rotor.Rotate(0, (active ? 720f : 30f) * Time.deltaTime, 0);
            if (_burst != null && _burst.activeSelf != active) _burst.SetActive(active);
            if (!active) return;
            float age = Mathf.Clamp01((Time.time - LastLaunchTimeForDiagnostics) / .6f);
            // Water travels outward from the wheel and tapers as pressure falls.
            for (int i = 0; i < _stream.Length; i++)
            {
                float arrival = i * .055f;
                float growth = Mathf.Clamp01((age - arrival) * 12f);
                float fade = 1f - Mathf.SmoothStep(.45f, 1f, age);
                _stream[i].localPosition = _streamRest[i] + Vector3.forward * age * 2f;
                _stream[i].localScale = _streamSize[i] * growth * fade;
            }
        }
    }
}
