using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace LestingCraft
{
    // A real voxel model rendered into a small texture for the inventory
    // panel. The preview has its own layer, camera, lights and render target;
    // it never renders the world or the UI canvas into itself.
    public sealed class InventoryVoxelPreview : MonoBehaviour
    {
        const int PreviewLayer = 31;
        public RawImage Target;

        readonly List<Material> _materials = new List<Material>();
        GameObject _rig;
        Camera _camera;
        RenderTexture _texture;
        bool _built;

        public bool IsBuilt => _built;
        public Texture PreviewTexture => _texture;

        public void Initialize(RawImage target)
        {
            Target = target;
            if (_built) return;
            _built = true;

            _texture = new RenderTexture(256, 340, 24, RenderTextureFormat.ARGB32)
            {
                name = "InventoryVoxelPreviewTexture",
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear
            };
            _texture.Create();
            if (Target != null)
            {
                Target.texture = _texture;
                Target.color = Color.white;
            }

            _rig = new GameObject("InventoryVoxelPreviewRig");
            // Keep the preview out of every gameplay/menu camera's view.
            _rig.transform.position = new Vector3(1000f, 1000f, 1000f);
            BuildModel();
            BuildCamera();
            BuildLights();
            UpdateCameraEnabled();
        }

        void OnEnable() => UpdateCameraEnabled();

        void LateUpdate() => UpdateCameraEnabled();

        void UpdateCameraEnabled()
        {
            if (!_built || _camera == null || Target == null) return;
            // URP renders enabled texture cameras before the screen cameras.
            // Keep this small preview pass active only while it is visible.
            bool visible = Target.gameObject.activeInHierarchy;
            if (_camera.enabled != visible) _camera.enabled = visible;
        }

        public void RenderNow()
        {
            if (!_built || _camera == null || _texture == null) return;
            _camera.targetTexture = _texture;
            // Normally URP renders the enabled camera automatically. The
            // manual path is only a fallback for an explicitly disabled camera.
            if (!_camera.enabled) _camera.Render();
        }

        public string RenderAudit()
        {
            if (_camera == null || _texture == null) return "unavailable";
            int variedPixels = 0;
            Color32[] pixels = null;
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = null;
            bool cameraWasEnabled = _camera.enabled;
            try
            {
                // Force one explicit render with an enabled camera. This is
                // diagnostic only; normal rendering remains URP-driven.
                _camera.enabled = true;
                _camera.targetTexture = _texture;
                _camera.Render();
                RenderTexture.active = _texture;
                copy = new Texture2D(_texture.width, _texture.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, _texture.width, _texture.height), 0, 0);
                copy.Apply();
                pixels = copy.GetPixels32();
                if (pixels.Length > 0)
                {
                    Color32 reference = pixels[0];
                    for (int i = 1; i < pixels.Length; i++)
                    {
                        int difference = Mathf.Abs((int)pixels[i].r - (int)reference.r) +
                            Mathf.Abs((int)pixels[i].g - (int)reference.g) +
                            Mathf.Abs((int)pixels[i].b - (int)reference.b);
                        if (difference > 36) variedPixels++;
                    }
                }
            }
            finally
            {
                _camera.enabled = cameraWasEnabled;
                RenderTexture.active = previous;
                if (copy != null) Object.Destroy(copy);
            }
            if (pixels != null)
                System.IO.File.WriteAllBytes("voxel_preview_render.png",
                    PngEncoder.EncodePNG(_texture.width, _texture.height, pixels));
            var renderers = _rig != null ? _rig.GetComponentsInChildren<MeshRenderer>() : new MeshRenderer[0];
            int enabledMeshes = 0;
            for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null && renderers[i].enabled) enabledMeshes++;
            string modelInfo = "";
            if (renderers.Length > 0 && renderers[0] != null)
            {
                var renderer = renderers[0];
                modelInfo = ",model=" + renderer.transform.position +
                    ",active=" + renderer.gameObject.activeInHierarchy + ",layer=" + renderer.gameObject.layer +
                    ",shader=" + (renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null
                        ? renderer.sharedMaterial.shader.name : "null");
            }
            var cameraData = _camera.GetUniversalAdditionalCameraData();
            return "meshes=" + renderers.Length + ",enabledMeshes=" + enabledMeshes +
                ",variedPixels=" + variedPixels + ",output=" +
                (cameraData != null ? CameraOutputDiagnostic(cameraData) : "none") +
                ",renderer=" + (cameraData != null ? RendererDiagnostic(cameraData) : "none") +
                ",msaa=" + _texture.antiAliasing + ",camera=" + _camera.transform.position +
                ",forward=" + _camera.transform.forward + ",enabled=" + _camera.enabled +
                ",target=" + (_camera.targetTexture != null) + ",mask=" + _camera.cullingMask + modelInfo;
        }

        void BuildModel()
        {
            var root = new GameObject("VoxelPlayerModel");
            root.transform.SetParent(_rig.transform, false);

            Color cloth = new Color(0.16f, 0.43f, 0.38f);
            Color clothDark = new Color(0.09f, 0.25f, 0.24f);
            Color shirt = new Color(0.16f, 0.18f, 0.20f);
            Color skin = new Color(0.78f, 0.58f, 0.40f);
            Color skinDark = new Color(0.58f, 0.38f, 0.25f);
            Color hair = new Color(0.16f, 0.09f, 0.055f);
            Color pants = new Color(0.16f, 0.20f, 0.30f);
            Color boots = new Color(0.30f, 0.17f, 0.08f);
            Color belt = new Color(0.24f, 0.13f, 0.07f);
            Color eye = new Color(0.025f, 0.035f, 0.045f);

            Cube("Torso", root.transform, new Vector3(0f, 1.15f, 0f), new Vector3(0.62f, 0.62f, 0.32f), cloth);
            Cube("ShirtFront", root.transform, new Vector3(0f, 1.16f, 0.171f), new Vector3(0.20f, 0.46f, 0.025f), shirt);
            Cube("Belt", root.transform, new Vector3(0f, 0.83f, 0f), new Vector3(0.65f, 0.10f, 0.35f), belt);
            Cube("BeltBuckle", root.transform, new Vector3(0f, 0.83f, 0.185f), new Vector3(0.12f, 0.08f, 0.025f), new Color(0.65f, 0.48f, 0.20f));
            Cube("PocketLeft", root.transform, new Vector3(-0.18f, 1.05f, 0.171f), new Vector3(0.16f, 0.16f, 0.025f), clothDark);
            Cube("PocketRight", root.transform, new Vector3(0.18f, 1.05f, 0.171f), new Vector3(0.16f, 0.16f, 0.025f), clothDark);
            Cube("JacketButtonTop", root.transform, new Vector3(0f, 1.34f, 0.19f), new Vector3(0.045f, 0.045f, 0.025f), belt);
            Cube("JacketButtonBottom", root.transform, new Vector3(0f, 1.10f, 0.19f), new Vector3(0.045f, 0.045f, 0.025f), belt);

            Cube("Head", root.transform, new Vector3(0f, 1.67f, 0f), new Vector3(0.44f, 0.44f, 0.44f), skin);
            Cube("HairTop", root.transform, new Vector3(0f, 1.91f, -0.02f), new Vector3(0.46f, 0.12f, 0.46f), hair);
            Cube("HairBack", root.transform, new Vector3(0f, 1.73f, -0.22f), new Vector3(0.46f, 0.34f, 0.08f), hair);
            Cube("HairSideLeft", root.transform, new Vector3(-0.22f, 1.77f, 0.02f), new Vector3(0.06f, 0.22f, 0.38f), hair);
            Cube("HairSideRight", root.transform, new Vector3(0.22f, 1.77f, 0.02f), new Vector3(0.06f, 0.22f, 0.38f), hair);
            Cube("EyeLeft", root.transform, new Vector3(-0.10f, 1.70f, 0.226f), new Vector3(0.055f, 0.065f, 0.018f), eye);
            Cube("EyeRight", root.transform, new Vector3(0.10f, 1.70f, 0.226f), new Vector3(0.055f, 0.065f, 0.018f), eye);
            Cube("Nose", root.transform, new Vector3(0f, 1.62f, 0.235f), new Vector3(0.07f, 0.09f, 0.055f), skinDark);
            Cube("Mouth", root.transform, new Vector3(0f, 1.53f, 0.226f), new Vector3(0.12f, 0.025f, 0.018f), skinDark);

            BuildArm(root.transform, -1f, cloth, clothDark, skin);
            BuildArm(root.transform, 1f, cloth, clothDark, skin);
            BuildLeg(root.transform, -1f, pants, boots);
            BuildLeg(root.transform, 1f, pants, boots);

            Cube("PreviewPlatform", root.transform, new Vector3(0f, -0.07f, 0f), new Vector3(1.15f, 0.12f, 1.0f), new Color(0.035f, 0.055f, 0.075f));
            SetLayer(root.transform);
        }

        void BuildArm(Transform root, float side, Color cloth, Color dark, Color skin)
        {
            var pivot = new GameObject(side < 0f ? "LeftArmPivot" : "RightArmPivot");
            pivot.transform.SetParent(root, false);
            pivot.transform.localPosition = new Vector3(side * 0.40f, 1.42f, 0f);
            pivot.transform.localRotation = Quaternion.Euler(0f, 0f, side * -7f);
            Cube("Arm", pivot.transform, Vector3.zero, new Vector3(0.20f, 0.58f, 0.20f), cloth);
            Cube("Cuff", pivot.transform, new Vector3(0f, -0.25f, 0f), new Vector3(0.22f, 0.10f, 0.22f), dark);
            Cube("Hand", pivot.transform, new Vector3(0f, -0.38f, 0.02f), new Vector3(0.20f, 0.18f, 0.20f), skin);
            Cube("Shoulder", root, new Vector3(side * 0.34f, 1.43f, 0f), new Vector3(0.22f, 0.12f, 0.34f), dark);
        }

        void BuildLeg(Transform root, float side, Color pants, Color boots)
        {
            var pivot = new GameObject(side < 0f ? "LeftLegPivot" : "RightLegPivot");
            pivot.transform.SetParent(root, false);
            pivot.transform.localPosition = new Vector3(side * 0.17f, 0.75f, 0f);
            Cube("Leg", pivot.transform, new Vector3(0f, -0.30f, 0f), new Vector3(0.24f, 0.65f, 0.25f), pants);
            Cube("Boot", pivot.transform, new Vector3(0f, -0.68f, 0.06f), new Vector3(0.26f, 0.16f, 0.36f), boots);
            Cube("BootSole", pivot.transform, new Vector3(0f, -0.77f, 0.07f), new Vector3(0.27f, 0.04f, 0.38f), new Color(0.08f, 0.055f, 0.035f));
        }

        static void SetTextureCameraOutput(UniversalAdditionalCameraData cameraData)
        {
            // Some URP versions expose CameraOutput, while others only use
            // Camera.targetTexture. Set it reflectively when available so the
            // same project compiles against both APIs.
            var property = cameraData.GetType().GetProperty("cameraOutput");
            if (property == null || !property.CanWrite || !property.PropertyType.IsEnum) return;
            property.SetValue(cameraData, System.Enum.Parse(property.PropertyType, "Texture"), null);
        }

        static string CameraOutputDiagnostic(UniversalAdditionalCameraData cameraData)
        {
            var property = cameraData.GetType().GetProperty("cameraOutput");
            if (property == null) return "targetTexture";
            var value = property.GetValue(cameraData, null);
            return value != null ? value.ToString() : "unknown";
        }

        void CopyRendererFromGameplayCamera(UniversalAdditionalCameraData targetData)
        {
            var cameras = Object.FindObjectsOfType<Camera>();
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] == null || cameras[i] == _camera) continue;
                var sourceData = cameras[i].GetUniversalAdditionalCameraData();
                if (sourceData == null) continue;
                var sourceProperty = sourceData.GetType().GetProperty("renderer");
                var targetProperty = targetData.GetType().GetProperty("renderer");
                if (sourceProperty == null || targetProperty == null || !targetProperty.CanWrite) return;
                var renderer = sourceProperty.GetValue(sourceData, null);
                if (renderer != null && targetProperty.PropertyType.IsInstanceOfType(renderer))
                    targetProperty.SetValue(targetData, renderer, null);
                return;
            }
        }

        static string RendererDiagnostic(UniversalAdditionalCameraData cameraData)
        {
            var property = cameraData.GetType().GetProperty("renderer");
            if (property == null) return "unknown";
            var renderer = property.GetValue(cameraData, null);
            return renderer != null ? renderer.GetType().Name : "null";
        }

        void BuildCamera()
        {
            var cameraGo = new GameObject("InventoryVoxelPreviewCamera");
            cameraGo.transform.SetParent(_rig.transform, false);
            cameraGo.layer = PreviewLayer;
            _camera = cameraGo.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.055f, 0.085f, 0.12f, 1f);
            _camera.orthographic = true;
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.orthographicSize = 1.25f;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 100f;
            // Render only the preview model. Layer 31 is addressed by bit even
            // when it has no name, and the world must never leak into the target.
            _camera.cullingMask = 1 << PreviewLayer;
            _camera.targetTexture = _texture;
            _camera.transform.localPosition = new Vector3(3.2f, 2.3f, 5.5f);
            _camera.transform.localRotation = Quaternion.LookRotation(
                new Vector3(0f, 1.0f, 0f) - _camera.transform.localPosition, Vector3.up);
            _camera.enabled = false;
            var cameraData = _camera.GetUniversalAdditionalCameraData();
            if (cameraData != null)
            {
                SetTextureCameraOutput(cameraData);
                CopyRendererFromGameplayCamera(cameraData);
                cameraData.volumeLayerMask = 0;
            }
        }

        void BuildLights()
        {
            AddLight("PreviewKey", Quaternion.Euler(45f, -35f, 0f), new Color(1f, 0.96f, 0.88f), 1.35f);
            AddLight("PreviewFill", Quaternion.Euler(25f, 145f, 0f), new Color(0.55f, 0.70f, 1f), 0.65f);
        }

        void AddLight(string name, Quaternion rotation, Color color, float intensity)
        {
            var lightGo = new GameObject(name);
            lightGo.transform.SetParent(_rig.transform, false);
            lightGo.layer = PreviewLayer;
            lightGo.transform.localRotation = rotation;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            // Directional lights affect every camera unless their layer mask is
            // restricted. Keep these preview lights out of gameplay rendering.
            light.cullingMask = 1 << PreviewLayer;
        }

        void Cube(string name, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = scale;
            var collider = cube.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            var renderer = cube.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = MakeMaterial(color);
        }

        Material MakeMaterial(Color color)
        {
            // The Resources material keeps the URP shader alive in standalone
            // builds. Runtime Shader.Find alone can otherwise fall back to a
            // legacy shader which URP does not draw.
            var template = Resources.Load<Material>("LC/Mat_InventoryVoxel");
            Material material = template != null && template.shader != null
                ? Object.Instantiate(template) : null;
            if (material == null)
            {
                Shader shader = Shader.Find("LestingCraft/InventoryVoxel");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null) material = new Material(shader);
            }
            if (material == null) return null;
            material.name = "LC_InventoryVoxelMaterial";
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            _materials.Add(material);
            return material;
        }

        static void SetLayer(Transform root)
        {
            root.gameObject.layer = PreviewLayer;
            for (int i = 0; i < root.childCount; i++) SetLayer(root.GetChild(i));
        }

        void OnDestroy()
        {
            if (_rig != null) Object.Destroy(_rig);
            if (_texture != null)
            {
                _texture.Release();
                Object.Destroy(_texture);
            }
            for (int i = 0; i < _materials.Count; i++)
                if (_materials[i] != null) Object.Destroy(_materials[i]);
            _materials.Clear();
        }
    }
}
