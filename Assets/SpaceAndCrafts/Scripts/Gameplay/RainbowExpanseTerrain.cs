using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using SpaceAndCrafts.Player;

namespace SpaceAndCrafts.Gameplay
{
    /// <summary>Connected, walkable outer lands of Rainbow Kingdom. World-space metres.</summary>
    public sealed class RainbowExpanseTerrain : MonoBehaviour
    {
        public const float MinX = -1150f, MaxX = -50f, MinZ = -420f, MaxZ = 480f;
        private const int Cells = 20;
        private const float Chunk = 100f;
        private Material _material;
        private Texture2D _trailMask;
        private Camera _worldCamera;
        private float _oldFar, _oldFogStart, _oldFogEnd;
        private bool _atmosphereApplied;
        private readonly List<Mesh> _meshes = new();
        private static readonly Color Grass = new Color(.27f,.48f,.23f);
        private static readonly Color Meadow = new Color(.48f,.52f,.25f);
        private static readonly Color Moss = new Color(.24f,.43f,.30f);
        private static readonly Color Rock = new Color(.33f,.29f,.25f);

        // Broad pigment zones follow the named regions. Blend over distance so
        // adjacent chunks share identical colors at their boundaries.
        private static readonly Vector2[] PigmentCenters = {
            new(-55,31), new(-210,160), new(-420,-180),
            new(-620,230), new(-820,-160), new(-1020,160)
        };
        private static readonly Color[] RegionPigments = {
            new(.36f,.53f,.25f), new(.43f,.51f,.24f), new(.45f,.43f,.26f),
            new(.35f,.49f,.32f), new(.24f,.44f,.35f), new(.36f,.42f,.34f)
        };
        private static Color RegionalPigment(float x, float z)
        {
            float sum = 0f;
            Color pigment = Color.clear;
            for (int i = 0; i < PigmentCenters.Length; i++)
            {
                float d2 = (new Vector2(x,z) - PigmentCenters[i]).sqrMagnitude;
                float w = 1f / (1f + d2 / 18000f);
                w *= w * w;
                pigment += RegionPigments[i] * w;
                sum += w;
            }
            return pigment / Mathf.Max(sum, .00001f);
        }

        public static bool Contains(float x, float z) =>
            x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

        // Broad, shallow landforms give each district a different walking profile.
        // All world placement and terrain collision sample this same height function.
        private static float DistrictRelief(float x, float z)
        {
            float relief = 0f;
            for (int i = 1; i < PigmentCenters.Length; i++)
            {
                Vector2 d = new Vector2(x, z) - PigmentCenters[i];
                float radius = 150f + (i % 3) * 18f;
                if (d.sqrMagnitude >= radius * radius) continue;
                float falloff = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d.magnitude / radius));
                if (falloff <= 0f) continue;
                float along = d.x * .83f + d.y * .55f;
                float across = -d.x * .55f + d.y * .83f;
                // Alternating long ridges and shallow swales leave the ground walkable.
                float wave = Mathf.Sin((i % 2 == 0 ? along : across) * .047f + i * 1.7f);
                relief += falloff * (wave * 1.65f + Mathf.Sin(across * .019f) * .7f);
            }
            return relief;
        }

        public static float HeightAt(float x, float z)
        {
            float broad = Mathf.PerlinNoise((x + 1700f) * .0035f, (z + 900f) * .0035f);
            float detail = Mathf.PerlinNoise((x + 1400f) * .010f, (z + 600f) * .010f);
            float hills = Mathf.PerlinNoise((x + 270f) * .0055f, (z + 1820f) * .0055f);
            float edge = Mathf.Min(Mathf.Min(x - MinX, MaxX - x), Mathf.Min(z - MinZ, MaxZ - z));
            float crest = Mathf.PerlinNoise((x + 630f) * .008f, (z + 160f) * .008f);
            float crags = Mathf.PerlinNoise((x + 70f) * .021f, (z + 430f) * .021f);
            float rim = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / (65f + crest * 40f)));
            float height = .3f + broad * 15f + hills * 4f + detail * 1.4f + DistrictRelief(x, z);
            // Uneven, broad shoulders rise into a broken skyline around the kingdom.
            // The hub-facing shore is a broad, low shoulder. Fade the high rim
            // over a long distance so it cannot rise like a wall beside the hub.
            float hubShoulder = (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((MaxX - x) / 500f)))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Abs(z - 31f) - 160f) / 200f)));
            float rimScale = 1f - .94f * hubShoulder;
            height += rim * (12f + crest * crest * 45f + crags * 5f) * rimScale;
            // Keep the distant edges high while the hub opens onto rolling land.
            height += 24f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edge / 12f))) * rimScale;
            // The east opening stays broad and level where it meets the old hub.
            float opening = (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Abs(z-31f)/52f)))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Abs(x-MaxX)/100f)));
            return Mathf.Lerp(height, 1f, opening);
        }

        public static RainbowExpanseTerrain Create(Transform parent)
        {
            var existing = parent.Find("RainbowExpanseTerrain");
            if (existing != null) return existing.GetComponent<RainbowExpanseTerrain>();
            var root = new GameObject("RainbowExpanseTerrain");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var terrain = root.AddComponent<RainbowExpanseTerrain>();
            terrain.Build();
            return terrain;
        }

        private void Build()
        {
            var shader = Resources.Load<Shader>("Rendering/RainbowExpanseGround");
            if (shader == null) return;
            _material = new Material(shader);
            _material.name = "Rainbow outer meadow";
            _material.SetFloat("_TerrainSurface", 1f);
            BuildTrailMask();
            for (int ix = 0; ix < 11; ix++)
                for (int iz = 0; iz < 9; iz++)
                    BuildChunk(MinX + ix * Chunk, MinZ + iz * Chunk, ix, iz);
            BuildConnector();
            BuildHorizonSlopes();
            BuildEastHorizonSlopes();
        }

        // Rasterize the same curves used by the trail markers into a world-space
        // mask. The shader adds irregular edges and pigment detail at viewing distance.
        private void BuildTrailMask()
        {
            const int size = 1024;
            const float reach = 5.5f;
            float dx = (MaxX - MinX) / size, dz = (MaxZ - MinZ) / size;
            var pixels = new Color32[size * size];
            for (int link = 0; link < RainbowExpanseWayfinding.TrailCount; link++)
            {
                Vector2 a = RainbowExpanseWayfinding.TrailPoint(link, 0f);
                for (int step = 1; step <= 48; step++)
                {
                    Vector2 b = RainbowExpanseWayfinding.TrailPoint(link, step / 48f);
                    Vector2 d = b - a;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.x,b.x)-reach-MinX)/dx), 0, size-1);
                    int x1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.x,b.x)+reach-MinX)/dx), 0, size-1);
                    int z0 = Mathf.Clamp(Mathf.FloorToInt((Mathf.Min(a.y,b.y)-reach-MinZ)/dz), 0, size-1);
                    int z1 = Mathf.Clamp(Mathf.CeilToInt((Mathf.Max(a.y,b.y)+reach-MinZ)/dz), 0, size-1);
                    float inv = 1f / Mathf.Max(d.sqrMagnitude, .0001f);
                    for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(MinX + (x+.5f)*dx, MinZ + (z+.5f)*dz);
                        float t = Mathf.Clamp01(Vector2.Dot(p-a, d)*inv);
                        float dist = (p-a-d*t).magnitude;
                        byte value = (byte)Mathf.RoundToInt(255f * (1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1.8f,reach,dist))));
                        int index = z*size+x;
                        if (value > pixels[index].r) pixels[index] = new Color32(value,0,0,255);
                    }
                    a = b;
                }
            }
            _trailMask = new Texture2D(size,size,TextureFormat.RGBA32,false,true)
                { name = "Rainbow trail wear", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _trailMask.SetPixels32(pixels);
            _trailMask.Apply(false,true);
            _material.SetTexture("_TrailMask", _trailMask);
            _material.SetVector("_TrailBounds", new Vector4(MinX,MinZ,1f/(MaxX-MinX),1f/(MaxZ-MinZ)));
        }

        private void BuildEastHorizonSlopes()
        {
            const int across = 8;
            const int along = 180;
            const int stride = across + 1;
            var vertices = new Vector3[(along + 1) * stride];
            var colors = new Color[vertices.Length];
            var triangles = new int[along * across * 6];
            for (int i = 0; i <= along; i++)
            {
                float z = Mathf.Lerp(MinZ, MaxZ, i / (float)along);
                // Keep the hub and its land approach clear of the visual skirt.
                float hubDistance = Mathf.Abs(z - 31f);
                float width = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((hubDistance - 8f) / 45f));
                float extent = Mathf.Lerp(55f, 180f,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((hubDistance - 90f) / 100f)));
                float end = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(z - MinZ, MaxZ - z) / 70f));
                for (int j = 0; j <= across; j++)
                {
                    float f = j / (float)across;
                    float x = MaxX + extent * f * width * end;
                    float corner = 1f - end;
                    float wz = z + (z - (MinZ + MaxZ) * .5f) / ((MaxZ - MinZ) * .5f) * 180f * f * corner;
                    float low = 2f + 10f * Mathf.PerlinNoise((x + 930f) * .007f, (wz + 810f) * .007f);
                    float y = Mathf.Lerp(HeightAt(MaxX, z), low, Mathf.SmoothStep(0f, 1f, f));
                    int n = i * stride + j;
                    vertices[n] = new Vector3(x, y, wz);
                    colors[n] = Color.Lerp(Color.Lerp(Grass, Meadow, .5f), RegionalPigment(x, wz), .58f);
                }
            }
            int t = 0;
            for (int i = 0; i < along; i++)
            for (int j = 0; j < across; j++)
            {
                int a = i * stride + j, b = a + stride;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                triangles[t++] = b; triangles[t++] = b + 1; triangles[t++] = a + 1;
            }
            var mesh = new Mesh { name = "Rainbow east foothills" };
            mesh.vertices = vertices; mesh.colors = colors; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var obj = new GameObject(mesh.name);
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        // Visual foothills beyond the playable bounds soften the exposed terrain rim.
        // The east side joins the hub and remains open. No colliders are added here.
        private void BuildHorizonSlopes()
        {
            const int across = 8;
            const float step = Chunk / Cells;
            int nx = Mathf.RoundToInt((MaxX - MinX) / step);
            int nz = Mathf.RoundToInt((MaxZ - MinZ) / step);
            int segments = nx * 2 + nz;
            int stride = across + 1;
            var vertices = new Vector3[(segments + 1) * stride];
            var colors = new Color[vertices.Length];
            var triangles = new int[segments * across * 6];
            for (int i = 0; i <= segments; i++)
            {
                float x, z;
                if (i <= nx) { x = MaxX - i * step; z = MaxZ; }
                else if (i <= nx + nz) { x = MinX; z = MaxZ - (i - nx) * step; }
                else { x = MinX + (i - nx - nz) * step; z = MinZ; }
                float edgeHeight = HeightAt(x, z);
                float zCenter = (MinZ + MaxZ) * .5f;
                for (int j = 0; j <= across; j++)
                {
                    float f = j / (float)across;
                    float wx = x - (MaxX - x) / (MaxX - MinX) * 180f * f;
                    float wz = z + (z - zCenter) / ((MaxZ - MinZ) * .5f) * 180f * f;
                    float foothills = 2f + 10f * Mathf.PerlinNoise((wx + 930f) * .007f, (wz + 810f) * .007f);
                    float y = Mathf.Lerp(edgeHeight, foothills, Mathf.SmoothStep(0f, 1f, f));
                    int n = i * stride + j;
                    vertices[n] = new Vector3(wx, y, wz);
                    colors[n] = Color.Lerp(Color.Lerp(Grass, Meadow, .5f), RegionalPigment(wx, wz), .58f);
                }
            }
            int t = 0;
            for (int i = 0; i < segments; i++)
            for (int j = 0; j < across; j++)
            {
                int a = i * stride + j, b = a + stride;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = a + 1;
                triangles[t++] = b; triangles[t++] = b + 1; triangles[t++] = a + 1;
            }
            var mesh = new Mesh { name = "Rainbow outer foothills" };
            mesh.vertices = vertices; mesh.colors = colors; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var obj = new GameObject(mesh.name);
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void LateUpdate()
        {
            if (_atmosphereApplied || Camera.main == null) return;
            _worldCamera = Camera.main;
            _oldFar = _worldCamera.farClipPlane;
            _oldFogStart = RenderSettings.fogStartDistance;
            _oldFogEnd = RenderSettings.fogEndDistance;
            _worldCamera.farClipPlane = Mathf.Max(_oldFar, 1050f);
            if (RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear)
            {
                RenderSettings.fogStartDistance = 140f;
                RenderSettings.fogEndDistance = 850f;
            }
            _atmosphereApplied = true;
        }

        private void BuildChunk(float x0, float z0, int ix, int iz)
        {
            int count = (Cells + 1) * (Cells + 1);
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var colors = new Color[count];
            var triangles = new int[Cells * Cells * 6];
            for (int z = 0; z <= Cells; z++)
            for (int x = 0; x <= Cells; x++)
            {
                float wx = x0 + x * Chunk / Cells, wz = z0 + z * Chunk / Cells;
                int n = z * (Cells + 1) + x;
                vertices[n] = new Vector3(wx, HeightAt(wx,wz), wz);
                normals[n] = new Vector3(HeightAt(wx-1,wz)-HeightAt(wx+1,wz), 2f,
                    HeightAt(wx,wz-1)-HeightAt(wx,wz+1)).normalized;
                float tint = Mathf.PerlinNoise(wx*.013f + 70f, wz*.013f + 20f);
                float cool = Mathf.PerlinNoise(wx*.008f + 12f, wz*.008f + 56f);
                colors[n] = Color.Lerp(Grass, Meadow, Mathf.SmoothStep(0f,1f,tint));
                colors[n] = Color.Lerp(colors[n], Moss, Mathf.Clamp01((cool-.42f)*1.6f));
                colors[n] = Color.Lerp(colors[n], RegionalPigment(wx,wz), .58f);
                colors[n] = Color.Lerp(colors[n], Rock, Mathf.Clamp01((.85f - normals[n].y) * 3.5f));
            }
            int t = 0;
            for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            {
                int a = z * (Cells + 1) + x, b = a + Cells + 1;
                triangles[t++] = a; triangles[t++] = b; triangles[t++] = a+1;
                triangles[t++] = a+1; triangles[t++] = b; triangles[t++] = b+1;
            }
            var mesh = new Mesh { name = "Rainbow meadow " + ix + "," + iz };
            mesh.vertices = vertices; mesh.normals = normals; mesh.colors = colors;
            mesh.triangles = triangles; mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var obj = new GameObject(mesh.name);
            obj.transform.SetParent(transform, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            obj.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private void BuildConnector()
        {
            var source = new Vector3(-12f,0f,31f);
            if (Physics.Raycast(source + Vector3.up * 12f, Vector3.down, out var hit, 28f,
                SplatMotor.DefaultWalkableGroundMask, QueryTriggerInteraction.Ignore))
                source.y = hit.point.y;
            else source.y = 1f;
            var vertices = new Vector3[21 * 5];
            var colors = new Color[vertices.Length];
            var triangles = new int[20 * 4 * 6];
            for (int i = 0; i <= 20; i++)
            for (int j = 0; j <= 4; j++)
            {
                float f = i / 20f, side = (j - 2) * 2f;
                float x = Mathf.Lerp(source.x, MaxX, f);
                float z = source.z + side;
                float y = Mathf.Lerp(source.y + .025f, HeightAt(MaxX,z) + .015f,
                    Mathf.SmoothStep(0f,1f,f));
                int n = i * 5 + j;
                vertices[n] = new Vector3(x,y,z);
                colors[n] = Color.Lerp(Grass, Meadow, .5f);
            }
            int t = 0;
            for (int i=0;i<20;i++) for (int j=0;j<4;j++)
            {
                int a=i*5+j, b=a+5;
                triangles[t++]=a; triangles[t++]=b; triangles[t++]=a+1;
                triangles[t++]=a+1; triangles[t++]=b; triangles[t++]=b+1;
            }
            var mesh = new Mesh { name = "West land approach" };
            mesh.vertices=vertices; mesh.colors=colors; mesh.triangles=triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var obj = new GameObject(mesh.name);
            obj.transform.SetParent(transform,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial=_material;
            obj.AddComponent<MeshCollider>().sharedMesh=mesh;
        }

        private void OnDestroy()
        {
            if (_atmosphereApplied)
            {
                if (_worldCamera != null) _worldCamera.farClipPlane = _oldFar;
                RenderSettings.fogStartDistance = _oldFogStart;
                RenderSettings.fogEndDistance = _oldFogEnd;
            }
            if (_trailMask != null) Destroy(_trailMask);
            foreach (var mesh in _meshes) if (mesh != null) Destroy(mesh);
            if (_material != null) Destroy(_material);
        }
    }
}
