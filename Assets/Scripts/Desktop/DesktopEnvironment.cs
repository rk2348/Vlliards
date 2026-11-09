using System.Collections.Generic;
using UnityEngine;

namespace Vlliards.Desktop
{
    public sealed partial class DesktopGame
    {
        [SerializeField] private GameObject loungeEnvironment;
        private readonly Dictionary<string, MeshFilter> artworkBalls = new Dictionary<string, MeshFilter>();
        private bool originalCloth;
        private float loungeFloor = -4.2f;

        private void CreateTableArtwork()
        {
            if (tableModel == null) return;
            var model = Instantiate(tableModel, transform);
            model.name = "Original billiard table";
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;
            Renderer cloth = null;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                string lower = renderer.name.ToLowerInvariant();
                if (lower == "stick1") cueArtwork = renderer.GetComponent<MeshFilter>();
                if (lower == "green_floor") cloth = renderer;
                if (lower.StartsWith("ball"))
                {
                    var mesh = renderer.GetComponent<MeshFilter>();
                    if (mesh != null) artworkBalls[renderer.name.ToUpperInvariant()] = mesh;
                    renderer.enabled = false;
                }
                if (lower.StartsWith("stick") || lower.StartsWith("taco") || lower.Contains("star_balls")) renderer.enabled = false;
            }
            var visible = model.GetComponentsInChildren<Renderer>();
            if (cloth == null || visible.Length == 0) return;
            float scale = Mathf.Min(8 / cloth.bounds.size.x, 14 / cloth.bounds.size.z);
            model.transform.localScale *= scale;
            Vector3 center = cloth.bounds.center;
            model.transform.position += new Vector3(-center.x, -cloth.bounds.max.y, -center.z);
            var bounds = cloth.bounds;
            foreach (var renderer in visible) if (renderer.enabled) bounds.Encapsulate(renderer.bounds);
            loungeFloor = bounds.min.y;
            originalCloth = true;
            CreateOriginalTableColliders(model);
        }

        private void CreateLounge()
        {
            if (loungeEnvironment == null) return;
            var lounge = Instantiate(loungeEnvironment, transform);
            lounge.name = "Original bar lounge - architecture and furniture";
            lounge.transform.position = new Vector3(32.42f, loungeFloor, 22.07f);
            FixImportedMaterials(lounge);
            foreach (var collider in lounge.GetComponentsInChildren<Collider>()) collider.enabled = false;
            foreach (var light in lounge.GetComponentsInChildren<Light>())
            {
#if UNITY_EDITOR
                light.lightmapBakeType = LightmapBakeType.Realtime;
#endif
                light.intensity = Mathf.Min(light.intensity, 2.5f);
                light.shadows = LightShadows.None;
            }
            CreatePendantLighting();
        }

        private void CreatePendantLighting()
        {
            var brass = Material(new Color(.28f, .19f, .075f));
            if (brass.HasProperty("_Metallic")) brass.SetFloat("_Metallic", .78f);
            if (brass.HasProperty("_Smoothness")) brass.SetFloat("_Smoothness", .68f);
            var enamel = Material(new Color(.025f, .065f, .055f));
            var diffuser = Material(new Color(1, .86f, .61f));
            if (diffuser.HasProperty("_EmissionColor"))
            {
                diffuser.EnableKeyword("_EMISSION");
                diffuser.SetColor("_EmissionColor", new Color(1, .72f, .38f) * 1.5f);
            }
            for (int i = -1; i <= 1; i++)
            {
                float z = i * 4.2f;
                PendantPart("Pendant suspension", new Vector3(0, 6.05f, z), new Vector3(.035f, 1.35f, .035f), brass);
                PendantPart("Deep green pendant shade", new Vector3(0, 4.65f, z), new Vector3(1.5f, .18f, 1.5f), enamel);
                PendantPart("Brass pendant rim", new Vector3(0, 4.47f, z), new Vector3(1.53f, .025f, 1.53f), brass);
                PendantPart("Warm frosted diffuser", new Vector3(0, 4.44f, z), new Vector3(1.37f, .012f, 1.37f), diffuser);
                var lamp = new GameObject("Table pendant pool", typeof(Light)).GetComponent<Light>();
                lamp.transform.SetParent(transform, false);
                lamp.transform.position = new Vector3(0, 4.35f, z);
                lamp.transform.rotation = Quaternion.Euler(90, 0, 0);
                lamp.type = LightType.Spot;
                lamp.spotAngle = 105; lamp.innerSpotAngle = 65;
                lamp.color = new Color(1, .89f, .73f);
                lamp.intensity = 6; lamp.range = 13;
                lamp.shadows = LightShadows.None;
            }
        }

        private void PendantPart(string label, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.name = label; part.transform.SetParent(transform, false);
            part.transform.position = position; part.transform.localScale = scale;
            var collider = part.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void ApplyBallArtwork(GameObject sphere, int number)
        {
            // The author named the 1 mesh BALL_1; BALL1 is actually the striped 11.
            string name = number <= 0 ? "BALL_WHITE" : number == 1 ? "BALL_1" : number == 8 ? "BALL_BLACK" : "BALL" + number;
            if (!artworkBalls.TryGetValue(name, out var source) || source.sharedMesh == null) return;
            var art = new GameObject("Original numbered ball", typeof(MeshFilter), typeof(MeshRenderer));
            art.transform.SetParent(sphere.transform, false);
            art.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            var renderer = art.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = source.GetComponent<Renderer>().sharedMaterials;
            Bounds bounds = source.sharedMesh.bounds;
            float scale = 1 / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            art.transform.localScale = Vector3.one * scale;
            art.transform.localPosition = -bounds.center * scale;
            sphere.GetComponent<Renderer>().sharedMaterials = renderer.sharedMaterials;
            sphere.GetComponent<Renderer>().enabled = false;
        }

        private void FixImportedMaterials(GameObject root)
        {
            var converted = new Dictionary<Material, Material>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null || source.shader == null ||
                        (!source.shader.name.StartsWith("Standard") && source.shader.name != "Hidden/InternalErrorShader" && !source.shader.name.StartsWith("Legacy Shaders"))) continue;
                    if (!converted.TryGetValue(source, out var target))
                    {
                        target = Material(source.HasProperty("_Color") ? source.color : Color.white);
                        if (source.HasProperty("_MainTex")) target.SetTexture("_BaseMap", source.GetTexture("_MainTex"));
                        converted[source] = target;
                    }
                    materials[i] = target;
                }
                renderer.sharedMaterials = materials;
            }
        }
    }
}
