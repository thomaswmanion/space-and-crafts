using UnityEngine;
using SpaceAndCrafts.Rendering;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Layered ceramic courtyard inlays for the three-part Castle mosaic.</summary>
    public sealed class CastleMosaicVisual : MonoBehaviour
    {
        private readonly Transform[] tiles = new Transform[3];
        private readonly Renderer[] centers = new Renderer[3];
        private readonly Transform[] rays = new Transform[3];
        private MaterialPropertyBlock block;
        private GameObject completedCrown;
        private Material material;
        private Mesh box;
        private Mesh disc;
        private int progress = -1;

        public static CastleMosaicVisual Build(Transform parent, Vector3[] localStations)
        {
            var root = new GameObject("Castle mosaic ceramics");
            root.transform.SetParent(parent, false);
            var visual = root.AddComponent<CastleMosaicVisual>();
            visual.Initialize(localStations);
            return visual;
        }

        private void Initialize(Vector3[] stations)
        {
            var template = RuntimeSurfaceMaterials.OpaqueTemplate;
            if (template == null || stations == null || stations.Length < 3) return;
            block = new MaterialPropertyBlock();
            material = new Material(template) { name = "Castle ceramic glaze" };
            var cubeObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cylinderObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            box = cubeObject.GetComponent<MeshFilter>().sharedMesh;
            disc = cylinderObject.GetComponent<MeshFilter>().sharedMesh;
            cubeObject.GetComponent<Collider>().enabled = false;
            cylinderObject.GetComponent<Collider>().enabled = false;
            Destroy(cubeObject); Destroy(cylinderObject);
            var colors = new[] { new Color(.25f,.77f,.75f), new Color(.64f,.42f,.93f), new Color(1f,.65f,.24f) };
            var grout = new Color(.26f,.17f,.32f);
            var cream = new Color(1f,.86f,.57f);
            for (int i = 0; i < 3; i++)
            {
                var tile = new GameObject("Ceramic station " + (i + 1)).transform;
                tile.SetParent(transform, false);
                tile.localPosition = stations[i];
                tiles[i] = tile;
                Piece(tile, disc, new Vector3(0,.025f,0), new Vector3(2.05f,.025f,2.05f), grout, 0);
                Piece(tile, disc, new Vector3(0,.055f,0), new Vector3(1.86f,.018f,1.86f), cream, 0);
                centers[i] = Piece(tile, disc, new Vector3(0,.08f,0), new Vector3(1.48f,.018f,1.48f), colors[i], 0);
                var rayRoot = new GameObject("Mosaic rays").transform;
                rayRoot.SetParent(tile, false);
                rayRoot.localPosition = new Vector3(0,.11f,0);
                rays[i] = rayRoot;
                for (int j = 0; j < 8; j++)
                {
                    var spoke = new GameObject("Glazed ray").transform;
                    spoke.SetParent(rayRoot, false);
                    spoke.localRotation = Quaternion.Euler(0, j * 45f, 0);
                    var shard = Piece(spoke, box, new Vector3(0,0,.59f),
                        new Vector3(.13f,.035f,.24f), cream, 45);
                    shard.transform.localRotation = Quaternion.Euler(0,45,0);
                }
                // Water drop, craft wheel and impact diamond distinguish the stations.
                if (i == 0)
                {
                    Piece(tile, disc, new Vector3(0,.12f,0), new Vector3(.41f,.035f,.41f), cream, 0);
                    Piece(tile, box, new Vector3(0,.14f,.16f), new Vector3(.21f,.035f,.21f), cream, 45);
                }
                else if (i == 1)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        float a = j * 90f * Mathf.Deg2Rad;
                        Piece(tile, box, new Vector3(Mathf.Sin(a)*.22f,.13f,Mathf.Cos(a)*.22f),
                            new Vector3(.18f,.04f,.28f), cream, j * 90f + 30f);
                    }
                }
                else
                {
                    Piece(tile, box, new Vector3(0,.14f,0), new Vector3(.46f,.04f,.46f), cream, 45);
                }
            }
            // A joined ring completes the central tile when all three crafts land.
            completedCrown = new GameObject("Completed rainbow seal");
            completedCrown.transform.SetParent(tiles[1], false);
            for (int j = 0; j < 16; j++)
            {
                float a = j * 22.5f;
                float rad = a * Mathf.Deg2Rad;
                Piece(completedCrown.transform, box,
                    new Vector3(Mathf.Sin(rad)*.87f,.105f,Mathf.Cos(rad)*.87f),
                    new Vector3(.12f,.035f,.17f), colors[j % 3], a + 45f);
            }
            completedCrown.SetActive(false);
            SetProgress(0);
        }

        private Renderer Piece(Transform parent, Mesh mesh, Vector3 position, Vector3 scale, Color color, float yaw)
        {
            var part = new GameObject("Glazed tessera");
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(0,yaw,0);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            block.Clear(); block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(block);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        public void SetProgress(int completed)
        {
            completed = Mathf.Clamp(completed, 0, 3);
            if (completed == progress) return;
            progress = completed;
            if (completedCrown != null) completedCrown.SetActive(completed == 3);
            for (int i = 0; i < 3; i++)
            {
                if (centers[i] == null) continue;
                bool done = i < completed;
                bool next = i == completed;
                block.Clear();
                block.SetColor("_BaseColor", done ? Color.HSVToRGB(.12f + i * .22f, .62f, 1f)
                    : next ? new Color(.45f,.36f,.60f) : new Color(.28f,.24f,.36f));
                centers[i].SetPropertyBlock(block);
                if (rays[i] != null) rays[i].gameObject.SetActive(done || next);
            }
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }
    }
}
