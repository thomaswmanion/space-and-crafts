using UnityEngine;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Ground channels and a visible pressure receiver for the spring survey.</summary>
    public sealed class StarloomSpringPresentation : MonoBehaviour
    {
        private readonly LineRenderer[] channels = new LineRenderer[3];
        private readonly bool[] flowing = new bool[3];
        private Material ink;
        private GameObject receiver;
        private GameObject flower;
        private LineRenderer upright;
        private bool ready;
        private float nextPulse;
        private int pulse;

        public static StarloomSpringPresentation Create(Transform parent, Vector3 receiverPosition, Vector3[] valvePositions)
        {
            var host = new GameObject("Starloom channels");
            host.transform.SetParent(parent, true);
            var view = host.AddComponent<StarloomSpringPresentation>();
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return view;
            view.ink = new Material(shader);
            for (int i = 0; i < 3 && i < valvePositions.Length; i++)
            {
                var line = new GameObject("Water channel " + (i + 1)).AddComponent<LineRenderer>();
                line.transform.SetParent(host.transform, true);
                line.sharedMaterial = view.ink;
                line.useWorldSpace = true;
                line.positionCount = 17;
                line.startWidth = .20f;
                line.endWidth = .20f;
                line.numCapVertices = 2;
                for (int j = 0; j < 17; j++)
                {
                    float t = j / 16f;
                    var p = Vector3.Lerp(valvePositions[i], receiverPosition, t);
                    p.x += Mathf.Sin(t * Mathf.PI) * (i - 1) * 1.6f;
                    if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var hit, 10f,
                        SpaceAndCrafts.Player.SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                        p.y = hit.point.y;
                    line.SetPosition(j, p + Vector3.up * .065f);
                }
                view.channels[i] = line;
                view.SetValve(i, false);
            }
            view.receiver = new GameObject("Pressure receiver");
            view.receiver.transform.SetParent(host.transform, true);
            view.receiver.transform.position = receiverPosition;
            view.MakeRing(view.receiver.transform, .9f, .22f, new Color(.98f,.69f,.25f));
            view.MakeRing(view.receiver.transform, .52f, .28f, new Color(.23f,.75f,.87f));
            var target = new GameObject("Upright pressure target");
            target.transform.SetParent(view.receiver.transform, false);
            target.transform.localPosition = Vector3.up * 1.1f;
            target.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            view.MakeRing(target.transform, .68f, 0f, new Color(.98f,.69f,.25f));
            view.upright = target.GetComponentInChildren<LineRenderer>();
            var arrow = new GameObject("Pressure approach").AddComponent<LineRenderer>();
            arrow.transform.SetParent(view.receiver.transform, false);
            arrow.sharedMaterial = view.ink;
            arrow.useWorldSpace = false;
            arrow.positionCount = 3;
            arrow.startWidth = arrow.endWidth = .12f;
            arrow.startColor = arrow.endColor = new Color(.98f,.69f,.25f);
            arrow.SetPosition(0, new Vector3(-1.7f,.08f,-.45f));
            arrow.SetPosition(1, new Vector3(-1.1f,.08f,0f));
            arrow.SetPosition(2, new Vector3(-1.7f,.08f,.45f));
            view.flower = new GameObject("Starloom bloom");
            view.flower.transform.SetParent(view.receiver.transform, false);
            view.flower.transform.localPosition = Vector3.up * 1.5f;
            view.MakeRing(view.flower.transform, .65f, 0f, new Color(.65f,.94f,.72f));
            view.flower.SetActive(false);
            view.SetReady(false);
            return view;
        }

        private void MakeRing(Transform parent, float radius, float y, Color color)
        {
            var line = new GameObject("Woven rim").AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = ink;
            line.useWorldSpace = false;
            line.positionCount = 33;
            line.startWidth = line.endWidth = .12f;
            line.startColor = line.endColor = color;
            for (int i = 0; i <= 32; i++)
            {
                float a = i * Mathf.PI / 16f;
                line.SetPosition(i, new Vector3(Mathf.Cos(a)*radius, y, Mathf.Sin(a)*radius));
            }
        }

        public void SetValve(int index, bool value)
        {
            if (index < 0 || index >= 3) return;
            flowing[index] = value;
            var line = channels[index];
            if (line == null) return;
            var color = value ? new Color(.25f,.85f,1f,.92f) : new Color(.40f,.49f,.45f,.65f);
            line.startColor = line.endColor = color;
        }

        public void SetReady(bool value)
        {
            ready = value;
            if (upright != null)
            {
                var color = value ? new Color(.28f,.92f,1f) : new Color(.72f,.53f,.26f);
                upright.startColor = upright.endColor = color;
                upright.startWidth = upright.endWidth = value ? .18f : .10f;
            }
            if (receiver != null) receiver.transform.localScale = Vector3.one * (value ? 1f : .72f);
        }

        public void SetComplete(bool value)
        {
            if (flower != null) flower.SetActive(value);
            if (value && upright != null)
                upright.startColor = upright.endColor = new Color(.58f,1f,.57f);
        }

        private void Update()
        {
            if (!ready || receiver == null || Time.time < nextPulse) return;
            nextPulse = Time.time + .12f;
            pulse++;
            for (int i = 0; i < channels.Length; i++)
            {
                if (!flowing[i] || channels[i] == null) continue;
                float b = .82f + .12f * Mathf.Sin(pulse * .32f + i);
                channels[i].startColor = new Color(.25f*b,.85f*b,b,.92f);
            }
        }

        private void OnDestroy()
        {
            if (ink != null) Destroy(ink);
        }
    }
}
