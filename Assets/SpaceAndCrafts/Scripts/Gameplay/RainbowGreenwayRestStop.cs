using SpaceAndCrafts.Rendering;
using SpaceAndCrafts.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>A roadside work surface that opens the shared field combination table.</summary>
    public sealed class RainbowGreenwayRestStop : Interactable
    {
        private RainbowCombinationTable table;
        private MaterialPropertyBlock tint;
        public override string DisplayPrompt => "Open Greenway field workbench";

        public static void Create(Transform parent)
        {
            if (parent == null || parent.Find("RainbowGreenwayRestStop") != null) return;
            var go = new GameObject("RainbowGreenwayRestStop");
            go.transform.SetParent(parent, true);
            go.transform.position = RainbowSpoolGreenwayLand.Point(.5f, true);
            var stop = go.AddComponent<RainbowGreenwayRestStop>();
            stop.Build();
        }

        private void Build()
        {
            tint = new MaterialPropertyBlock();
            var sensor = gameObject.AddComponent<SphereCollider>();
            sensor.isTrigger = true;
            sensor.center = Vector3.up * .85f;
            sensor.radius = 1.5f;
            var wood = new Color(.48f,.27f,.14f);
            var trim = new Color(.88f,.63f,.24f);
            for (int i = -1; i <= 1; i += 2)
            {
                Piece(new Vector3(i*.65f,.48f,0), new Vector3(.18f,.95f,.8f), wood);
                Piece(new Vector3(i*.65f,.14f,0), new Vector3(.42f,.22f,1.1f), trim);
            }
            Piece(new Vector3(0,.98f,0), new Vector3(1.9f,.2f,1.2f), wood);
            for (int i = -1; i <= 1; i++)
                Piece(new Vector3(i*.55f,1.10f,0), new Vector3(.44f,.06f,.9f),
                    i == 0 ? new Color(.28f,.68f,.7f) : trim);
            var label = new GameObject("Field workbench sign").AddComponent<TextMesh>();
            label.transform.SetParent(transform, false);
            label.transform.localPosition = Vector3.up * 1.8f;
            label.text = "Field workbench";
            label.fontSize = 40;
            label.characterSize = .045f;
            label.anchor = TextAnchor.MiddleCenter;
            label.gameObject.AddComponent<ScreenSafeWorldLabel>();
        }

        private void Piece(Vector3 position, Vector3 size, Color color)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.transform.SetParent(transform, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = size;
            var collider = piece.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = RuntimeSurfaceMaterials.OpaqueTemplate;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            tint.Clear();
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            renderer.SetPropertyBlock(tint);
        }

        protected override void HandleInteract(GameObject interactor)
        {
            if (table == null) table = FindAnyObjectByType<RainbowCombinationTable>();
            if (table == null || !table.OpenField(interactor))
                GameplayFeedback.Toast("Field workbench is unavailable.");
        }
    }
}
