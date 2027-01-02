using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace LestingCraft
{
    // A real merged voxel model rendered into a dedicated texture. The preview
    // owns its camera, lights, input and equipment state; it never renders the
    // gameplay world or the UI canvas into itself.
    public sealed class InventoryVoxelPreview : MonoBehaviour,
        IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerUpHandler
    {
        const int PreviewLayer = 31;
        public RawImage Target;
        [System.NonSerialized] public Inventory Inventory;

        GameObject _rig;
        GameObject _modelRoot;
        GameObject _platformRoot;
        MeshFilter _modelFilter;
        Mesh _modelMesh;
        Mesh _platformMesh;
        Camera _camera;
        RenderTexture _texture;
        Texture2D _atlas;
        Material _material;
        bool _built;
        bool _dragging;
        Vector2 _lastPointerPosition;
        float _orbitYaw = 0.48f;
        float _orbitPitch = 0.16f;
        int _boxCount;
        int _platformBoxCount;
        int _armorCount;
        int _meshRevision;
        string _equipmentSignature = "";

        public bool IsBuilt => _built;
        public Texture PreviewTexture => _texture;
        public int BoxCount => _boxCount;
        public int ArmorPieceCount => _armorCount;
        public int MeshRevision => _meshRevision;
        public float OrbitYaw => _orbitYaw;
        public float OrbitPitch => _orbitPitch;

        public void Initialize(RawImage target, Inventory inventory = null)
        {
            Target = target;
            Inventory = inventory;
            if (_built) return;
            _built = true;

            _texture = new RenderTexture(512, 620, 24, RenderTextureFormat.ARGB32)
            {
                name = "InventoryVoxelHeroTexture",
                antiAliasing = 4,
                filterMode = FilterMode.Trilinear
            };
            _texture.Create();
            if (Target != null)
            {
                Target.texture = _texture;
                Target.color = Color.white;
                // The preview is outside every inventory slot, so enabling its
                // raycast target does not steal equipment or backpack input.
                Target.raycastTarget = true;
            }

            _atlas = InventoryVoxelModelFactory.CreateAtlas();
            _material = MakeMaterial();
            _rig = new GameObject("InventoryVoxelHeroRig");
            // Keep the preview far away from every gameplay/menu camera.
            _rig.transform.position = new Vector3(1000f, 1000f, 1000f);
            BuildPlatform();
            BuildModel();
            BuildCamera();
            BuildLights();
            SetLayer(_rig.transform);
            if (Inventory != null) Inventory.Changed += OnInventoryChanged;
            UpdateCameraEnabled();
        }

        void OnEnable()
        {
            UpdateCameraEnabled();
            if (_built) OnInventoryChanged();
        }

        void OnDisable()
        {
            _dragging = false;
            if (_camera != null) _camera.enabled = false;
        }

        void LateUpdate() => UpdateCameraEnabled();

        void UpdateCameraEnabled()
        {
            if (!_built || _camera == null || Target == null) return;
            bool visible = Target.gameObject.activeInHierarchy;
            if (_camera.enabled != visible) _camera.enabled = visible;
        }

        public void RenderNow()
        {
            if (!_built || _camera == null || _texture == null) return;
            _camera.targetTexture = _texture;
            // An explicit render makes opening the panel and equipment changes
            // deterministic even on the first frame before URP's camera pass.
            _camera.Render();
        }

        public void SetOrbitForCapture(float yaw, float pitch)
        {
            _orbitYaw = yaw;
            _orbitPitch = Mathf.Clamp(pitch, -0.12f, 0.65f);
            UpdateCameraTransform();
        }

        public string GeometryAudit()
        {
            if (_modelMesh == null) return "geometry=FAIL missing";
            Vector3[] vertices = _modelMesh.vertices;
            Vector3[] normals = _modelMesh.normals;
            Vector2[] uvs = _modelMesh.uv;
            int[] triangles = _modelMesh.triangles;
            int invalidVertices = 0;
            int invalidNormals = 0;
            int invalidUVs = 0;
            int invalidIndices = 0;
            int degenerateTriangles = 0;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = vertices[i];
                if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                    float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z)) invalidVertices++;
                if (i < normals.Length)
                {
                    Vector3 n = normals[i];
                    float lengthSquared = n.sqrMagnitude;
                    if (float.IsNaN(lengthSquared) || float.IsInfinity(lengthSquared) ||
                        lengthSquared < 0.25f || lengthSquared > 4f) invalidNormals++;
                }
                if (i < uvs.Length)
                {
                    Vector2 uv = uvs[i];
                    if (float.IsNaN(uv.x) || float.IsNaN(uv.y) ||
                        float.IsInfinity(uv.x) || float.IsInfinity(uv.y) ||
                        uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) invalidUVs++;
                }
            }
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];
                if (a < 0 || b < 0 || c < 0 || a >= vertices.Length || b >= vertices.Length || c >= vertices.Length)
                {
                    invalidIndices++;
                    continue;
                }
                Vector3 cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
                if (cross.sqrMagnitude < 1e-14f) degenerateTriangles++;
            }
            bool ok = vertices.Length > 0 && triangles.Length > 0 && triangles.Length % 3 == 0 &&
                vertices.Length == normals.Length && vertices.Length == uvs.Length &&
                invalidVertices == 0 && invalidNormals == 0 && invalidUVs == 0 &&
                invalidIndices == 0 && degenerateTriangles == 0;
            return "geometry=" + (ok ? "OK" : "FAIL") +
                ",vertices=" + vertices.Length + ",triangles=" + (triangles.Length / 3) +
                ",invalidVertices=" + invalidVertices + ",invalidNormals=" + invalidNormals +
                ",invalidUVs=" + invalidUVs + ",invalidIndices=" + invalidIndices +
                ",degenerateTriangles=" + degenerateTriangles +
                ",bounds=" + _modelMesh.bounds.min + ".." + _modelMesh.bounds.max;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _dragging = true;
            _lastPointerPosition = eventData.position;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            _dragging = true;
            _lastPointerPosition = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging) return;
            Vector2 delta = eventData.position - _lastPointerPosition;
            _lastPointerPosition = eventData.position;
            _orbitYaw -= delta.x * 0.012f;
            _orbitPitch = Mathf.Clamp(_orbitPitch + delta.y * 0.008f, -0.12f, 0.65f);
            UpdateCameraTransform();
            RenderNow();
        }

        public void OnEndDrag(PointerEventData eventData) => _dragging = false;
        public void OnPointerUp(PointerEventData eventData) => _dragging = false;

        void UpdateCameraTransform()
        {
            if (_camera == null) return;
            Vector3 target = new Vector3(0f, 1.18f, 0f);
            const float distance = 6.4f;
            float horizontal = Mathf.Cos(_orbitPitch) * distance;
            Vector3 offset = new Vector3(
                Mathf.Sin(_orbitYaw) * horizontal,
                Mathf.Sin(_orbitPitch) * distance,
                Mathf.Cos(_orbitYaw) * horizontal);
            _camera.transform.localPosition = target + offset;
            _camera.transform.localRotation = Quaternion.LookRotation(
                target - _camera.transform.localPosition, Vector3.up);
        }

        void OnInventoryChanged()
        {
            if (!_built) return;
            string signature = EquipmentSignature();
            if (signature == _equipmentSignature) return;
            RebuildModel();
            if (Target != null && Target.gameObject.activeInHierarchy) RenderNow();
        }

        string EquipmentSignature()
        {
            if (Inventory == null) return "none";
            var equipment = Inventory.GetEquipmentSnapshot();
            string signature = "";
            for (int i = 0; i < equipment.Length; i++)
                signature += (equipment[i] == null || equipment[i].IsEmpty ? "-" : ((int)equipment[i].Id).ToString()) + ",";
            return signature;
        }

        void BuildPlatform()
        {
            _platformMesh = InventoryVoxelModelFactory.BuildPlatform(out _platformBoxCount);
            _platformRoot = CreateMeshObject("VoxelHeroPlatform", _rig.transform, _platformMesh, _material, false);
        }

        void BuildModel()
        {
            _modelRoot = CreateMeshObject("VoxelHeroModel", _rig.transform, null, _material, true);
            _modelFilter = _modelRoot.GetComponent<MeshFilter>();
            RebuildModel();
        }

        void RebuildModel()
        {
            if (_modelFilter == null) return;
            var equipment = Inventory != null ? Inventory.GetEquipmentSnapshot() : null;
            Mesh mesh = InventoryVoxelModelFactory.Build(equipment, out _boxCount, out _armorCount);
            Mesh old = _modelMesh;
            _modelMesh = mesh;
            _modelFilter.sharedMesh = mesh;
            _equipmentSignature = EquipmentSignature();
            _meshRevision++;
            if (old != null) Object.Destroy(old);
        }

        static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material material, bool castShadows)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.layer = PreviewLayer;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            return go;
        }

        public string RenderAudit(string outputFile = null)
        {
            if (_camera == null || _texture == null) return "unavailable";
            int variedPixels = 0;
            Color32[] pixels = null;
            RenderTexture previous = RenderTexture.active;
            RenderTexture previousTarget = _camera.targetTexture;
            RenderTexture auditTarget = null;
            Texture2D copy = null;
            bool cameraWasEnabled = _camera.enabled;
            try
            {
                _camera.enabled = true;
                // Read from a non-MSAA target as well as keeping MSAA on the
                // visible preview. This avoids driver-dependent black reads
                // from multisampled render textures in standalone players.
                auditTarget = new RenderTexture(_texture.width, _texture.height, 24, RenderTextureFormat.ARGB32)
                {
                    name = "InventoryVoxelHeroAuditTexture",
                    antiAliasing = 1,
                    filterMode = FilterMode.Trilinear
                };
                auditTarget.Create();
                _camera.targetTexture = auditTarget;
                _camera.Render();
                RenderTexture.active = auditTarget;
                copy = new Texture2D(auditTarget.width, auditTarget.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, auditTarget.width, auditTarget.height), 0, 0);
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
                _camera.targetTexture = previousTarget;
                _camera.enabled = cameraWasEnabled;
                RenderTexture.active = previous;
                if (copy != null) Object.Destroy(copy);
                if (auditTarget != null)
                {
                    auditTarget.Release();
                    Object.Destroy(auditTarget);
                }
            }
            if (pixels != null)
            {
                string file = string.IsNullOrEmpty(outputFile) ? "voxel_preview_render.png" : outputFile;
                System.IO.File.WriteAllBytes(file, PngEncoder.EncodePNG(_texture.width, _texture.height, pixels));
            }
            var renderers = _rig != null ? _rig.GetComponentsInChildren<MeshRenderer>() : new MeshRenderer[0];
            int enabledMeshes = 0;
            for (int i = 0; i < renderers.Length; i++) if (renderers[i] != null && renderers[i].enabled) enabledMeshes++;
            string modelInfo = "";
            if (_modelRoot != null)
            {
                modelInfo = ",model=" + _modelRoot.transform.position +
                    ",active=" + _modelRoot.activeInHierarchy + ",layer=" + _modelRoot.layer +
                    ",shader=" + (_material != null && _material.shader != null ? _material.shader.name : "null") +
                    ",boxes=" + _boxCount + ",vertices=" + (_modelMesh != null ? _modelMesh.vertexCount : 0) +
                    ",triangles=" + (_modelMesh != null ? _modelMesh.triangles.Length / 3 : 0) +
                    ",platformBoxes=" + _platformBoxCount + ",armor=" + _armorCount +
                    ",revision=" + _meshRevision +
                    ",orbit=" + _orbitYaw.ToString("0.00") + "," + _orbitPitch.ToString("0.00") +
                    ",raycast=" + (Target != null && Target.raycastTarget);
            }
            var cameraData = _camera.GetUniversalAdditionalCameraData();
            return "meshes=" + renderers.Length + ",enabledMeshes=" + enabledMeshes +
                ",variedPixels=" + variedPixels + ",output=" +
                (cameraData != null ? CameraOutputDiagnostic(cameraData) : "none") +
                ",renderer=" + (cameraData != null ? RendererDiagnostic(cameraData) : "none") +
                ",msaa=" + _texture.antiAliasing + ",camera=" + _camera.transform.position +
                ",forward=" + _camera.transform.forward + ",enabled=" + _camera.enabled +
                ",target=" + (_camera.targetTexture != null) + ",mask=" + _camera.cullingMask + modelInfo +
                ",equipment=" + EquipmentDiagnostic();
        }

        string EquipmentDiagnostic()
        {
            if (Inventory == null) return "none";
            var equipment = Inventory.GetEquipmentSnapshot();
            string result = "";
            for (int i = 0; i < equipment.Length; i++)
            {
                if (i > 0) result += ",";
                result += equipment[i] == null || equipment[i].IsEmpty ? "-" : equipment[i].Id.ToString();
            }
            return result;
        }

        static void SetTextureCameraOutput(UniversalAdditionalCameraData cameraData)
        {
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
            var cameras = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude);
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
            var cameraGo = new GameObject("InventoryVoxelHeroCamera");
            cameraGo.transform.SetParent(_rig.transform, false);
            cameraGo.layer = PreviewLayer;
            _camera = cameraGo.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.065f, 0.085f, 0.12f, 1f);
            _camera.orthographic = true;
            _camera.allowHDR = false;
            _camera.allowMSAA = true;
            _camera.orthographicSize = 1.36f;
            _camera.aspect = (float)_texture.width / _texture.height;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 100f;
            _camera.cullingMask = 1 << PreviewLayer;
            _camera.targetTexture = _texture;
            _camera.enabled = false;
            UpdateCameraTransform();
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
            // Directional studio lights are restricted to layer 31. The world
            // sun explicitly excludes this layer in RuntimeBootstrap, so the
            // preview has its own key/fill/rim setup and real cast shadows.
            AddDirectional("PreviewKey", Quaternion.Euler(42f, -32f, 0f),
                new Color(1f, 0.91f, 0.78f), 1.65f, true);
            AddDirectional("PreviewFill", Quaternion.Euler(25f, 145f, 0f),
                new Color(0.45f, 0.62f, 1f), 0.75f, false);
            AddDirectional("PreviewRim", Quaternion.Euler(65f, 178f, 0f),
                new Color(1f, 0.55f, 0.30f), 0.85f, false);
        }

        void AddDirectional(string name, Quaternion rotation, Color color, float intensity, bool shadows)
        {
            var lightGo = new GameObject(name);
            lightGo.transform.SetParent(_rig.transform, false);
            lightGo.layer = PreviewLayer;
            lightGo.transform.localRotation = rotation;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowResolution = LightShadowResolution.High;
            light.shadowStrength = 0.85f;
            light.shadowBias = 0.035f;
            light.shadowNormalBias = 0.35f;
            light.cullingMask = 1 << PreviewLayer;
        }

        Material MakeMaterial()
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
            material.name = "LC_InventoryHeroMaterial";
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", _atlas);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", _atlas);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            return material;
        }

        static void SetLayer(Transform root)
        {
            root.gameObject.layer = PreviewLayer;
            for (int i = 0; i < root.childCount; i++) SetLayer(root.GetChild(i));
        }

        void OnDestroy()
        {
            if (Inventory != null) Inventory.Changed -= OnInventoryChanged;
            if (_rig != null) Object.Destroy(_rig);
            if (_modelMesh != null) Object.Destroy(_modelMesh);
            if (_platformMesh != null) Object.Destroy(_platformMesh);
            if (_material != null) Object.Destroy(_material);
            if (_atlas != null) Object.Destroy(_atlas);
            if (_texture != null)
            {
                _texture.Release();
                Object.Destroy(_texture);
            }
        }
    }
}
