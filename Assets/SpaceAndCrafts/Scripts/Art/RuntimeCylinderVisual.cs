using UnityEngine;

namespace SpaceAndCrafts.Art
{
    /// <summary>
    /// Lightweight, collider-free cylinder visuals for runtime-built craft props.
    /// Avoids CreatePrimitive's hidden collider registration in stripped players.
    /// </summary>
    public static class RuntimeCylinderVisual
    {
        private static Mesh _mesh;

        public static GameObject Create(string objectName)
        {
            var go = new GameObject(objectName);
            go.AddComponent<MeshFilter>().sharedMesh = GetMesh();
            go.AddComponent<MeshRenderer>();
            return go;
        }

        private static Mesh GetMesh()
        {
            if (_mesh != null) return _mesh;
            _mesh = OrganicMeshFactory.RibbedCylinder(2f, 0.5f, 3, 0f, 32, 4, capEnds: true);
            _mesh.name = "Runtime_CraftCylinder";
            return _mesh;
        }
    }
}
