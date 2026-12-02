using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Boatships
{
    /// <summary>Draws a live copy of the flagship somewhere else (the dry dock) without moving her: every frame each mesh
    /// renderer on her hull, fittings and rig is drawn again, placed relative to a stand-in, with the renderer's own
    /// mesh and current materials, for one camera only. Her crew are left out. Parts are rescanned when she changes,
    /// so a gun mounted, a cabin built or a new coat of paint shows at once.</summary>
    public sealed class BoatshipsShipMirror
    {
        private struct Part
        {
            public Renderer Renderer;
            public MeshFilter Filter;
            public ShadowCastingMode Shadows;
        }

        private readonly VoxelHull hull;
        private readonly List<Part> parts = new List<Part>();
        private readonly List<MeshRenderer> found = new List<MeshRenderer>();
        private readonly List<Material> materials = new List<Material>();
        private int scannedRevision = int.MinValue;
        private int scannedCount = -1;

        public BoatshipsShipMirror(VoxelHull flagshipHull) { hull = flagshipHull; }

        /// <summary>The ship's extent in her own (hull) space, as of the last scan.</summary>
        public Bounds LocalBounds { get; private set; } = new Bounds(Vector3.zero, Vector3.one);
        public int PartCount => parts.Count;

        /// <summary>Rescans when the hull was rebuilt or a part was added or taken away since the last scan.</summary>
        public bool RescanIfChanged()
        {
            if (hull == null) return false;
            found.Clear();
            hull.GetComponentsInChildren(false, found);
            if (hull.Revision == scannedRevision && found.Count == scannedCount) return false;
            Rescan();
            return true;
        }

        public void Rescan()
        {
            parts.Clear();
            if (hull == null) return;
            found.Clear();
            hull.GetComponentsInChildren(false, found);
            scannedCount = found.Count;
            scannedRevision = hull.Revision;
            Matrix4x4 toHull = hull.transform.worldToLocalMatrix;
            bool any = false;
            Bounds bounds = default;
            foreach (MeshRenderer renderer in found)
            {
                if (renderer.GetComponentInParent<BoatshipsHumanoidRig>() != null) continue; // the crew at work on deck
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                parts.Add(new Part { Renderer = renderer, Filter = filter, Shadows = renderer.shadowCastingMode });
                Bounds local = TransformBounds(toHull * renderer.localToWorldMatrix, filter.sharedMesh.bounds);
                if (any) bounds.Encapsulate(local);
                else { bounds = local; any = true; }
            }
            if (any) LocalBounds = bounds;
            found.Clear();
        }

        /// <summary>Draws the ship with her hull's own space placed at <paramref name="standIn"/>, seen by
        /// <paramref name="camera"/> only. <paramref name="cullBounds"/> must contain her at the stand-in.</summary>
        public void Draw(Matrix4x4 standIn, Camera camera, Bounds cullBounds)
        {
            if (hull == null || camera == null) return;
            Matrix4x4 toStage = standIn * hull.transform.worldToLocalMatrix;
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                Renderer renderer = part.Renderer;
                if (renderer == null || part.Filter == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                Mesh mesh = part.Filter.sharedMesh;
                if (mesh == null) continue;
                renderer.GetSharedMaterials(materials);
                if (materials.Count == 0) continue;
                Matrix4x4 matrix = toStage * renderer.localToWorldMatrix;
                int submeshes = mesh.subMeshCount;
                for (int s = 0; s < submeshes; s++)
                {
                    Material material = materials[Mathf.Min(s, materials.Count - 1)];
                    if (material == null) continue;
                    var settings = new RenderParams(material)
                    {
                        camera = camera, shadowCastingMode = part.Shadows, receiveShadows = true, worldBounds = cullBounds
                    };
                    Graphics.RenderMesh(settings, mesh, s, matrix);
                }
            }
            materials.Clear();
        }

        private static Bounds TransformBounds(Matrix4x4 m, Bounds b)
        {
            Vector3 e = b.extents;
            var extents = new Vector3(
                Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
            return new Bounds(m.MultiplyPoint3x4(b.center), extents * 2f);
        }
    }
}
