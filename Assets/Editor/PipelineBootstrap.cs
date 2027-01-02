using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using TMPro;

namespace LestingCraft.Editor
{
    // Creates the small set of project assets needed by the runtime bootstrap.
    // In batch mode this is called explicitly by CIBuild after scripts have
    // compiled; in the interactive editor it runs on load/menu as a convenience.
    public static class PipelineBootstrap
    {
        public const string PipelineAssetPath = "Assets/Settings/URP_Pipeline.asset";
        public const string RendererAssetPath = "Assets/UniversalRenderer.asset";
        public const string ScenePath = "Assets/Scenes/Main.unity";
        const string SourceFontPath = "Assets/Resources/Fonts/DejaVuSans.ttf";
        const string FontAssetPath = "Assets/Resources/Fonts/DejaVuSansSDF.asset";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        const string DefaultStyleSheetPath = "Assets/TextMesh Pro/Resources/Style Sheets/Default Style Sheet.asset";
        const string LeadingCharactersPath = "Assets/TextMesh Pro/Resources/LineBreaking Leading Characters.txt";
        const string FollowingCharactersPath = "Assets/TextMesh Pro/Resources/LineBreaking Following Characters.txt";

        [InitializeOnLoadMethod]
        static void OnOpenProject()
        {
            // InitializeOnLoad runs before the AssetDatabase is ready in a
            // batch build. CIBuild calls EnsureProject at the correct time.
            if (Application.isBatchMode) return;
            try { EnsureProject(); }
            catch (Exception e) { Debug.LogError("[LestingCraft] Bootstrap failed: " + e); }
        }

        [MenuItem("LestingCraft/Bootstrap Project (Pipeline + Scene)")]
        public static void Bootstrap()
        {
            EnsureProject();
            EditorUtility.DisplayDialog("LestingCraft",
                "Bootstrap complete. URP pipeline, renderer and Main scene are ready.", "OK");
        }

        public static void EnsureProject()
        {
            EnsureDirectories();
            EnsureFontImportSettings();
            EnsureAITextures();
            EnsureUIAssetSettings();
            EnsureWaterAndSkyTextureSettings();
            EnsurePipelineAsset();
            EnsureScene();
            EnsureShaderMaterials();

            // Creating/importing assets can reload Unity objects. Do not keep
            // the pipeline reference from before those imports: reload it
            // immediately before writing the project settings.
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipeline == null)
                throw new InvalidOperationException("URP pipeline asset was not available after asset import: " + PipelineAssetPath);

            ApplyPipeline(pipeline);
            IncludeVoxelShaders();
            RegisterScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static void EnsureDirectories()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PipelineAssetPath));
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            Directory.CreateDirectory(Path.GetDirectoryName("Assets/Resources/LC/Mat_VoxelTerrain.mat"));
            Directory.CreateDirectory(Path.GetDirectoryName(FontAssetPath));
            Directory.CreateDirectory(Path.GetDirectoryName(TmpSettingsPath));
        }

        static void EnsureFontImportSettings()
        {
            AssetDatabase.ImportAsset(SourceFontPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(SourceFontPath) as TrueTypeFontImporter;
            if (importer == null)
                throw new InvalidOperationException("TrueType font importer is unavailable for " + SourceFontPath);
            // The editor uses the source font to bake a static atlas. Including
            // its data also makes the import self-contained on clean CI machines.
            importer.includeFontData = true;
            importer.fontTextureCase = FontTextureCase.Dynamic;
            importer.fontRenderingMode = FontRenderingMode.Smooth;
            importer.SaveAndReimport();
            AssetDatabase.ImportAsset(SourceFontPath, ImportAssetOptions.ForceSynchronousImport);
            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (sourceFont == null)
                throw new InvalidOperationException("Font asset was not imported: " + SourceFontPath);

            // Make sure TMP has a project settings instance while the editor
            // bakes the atlas; the default font is assigned immediately after.
            EnsureTmpSettings(null);
            TMP_Settings.LoadDefaultSettings();
            var fontAsset = EnsureProjectFontAsset(sourceFont);
            EnsureTmpSettings(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (!IsProjectFontUsable(fontAsset))
                throw new InvalidOperationException("The generated TMP font asset is not usable: " + FontAssetPath);
        }

        static TMP_FontAsset EnsureProjectFontAsset(Font sourceFont)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (IsProjectFontUsable(existing)) return existing;
            if (existing != null)
            {
                AssetDatabase.DeleteAsset(FontAssetPath);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            // CreateFontAsset is an editor-time operation here. Populate the
            // glyph tables while the asset is dynamic, then bake it to static
            // so the player never has to initialize FontEngine or load a TTF.
            FontEngine.InitializeFontEngine();
            if (Shader.Find("TextMeshPro/Mobile/Distance Field") == null)
                throw new InvalidOperationException("TMP mobile SDF shader is missing from Assets/TextMesh Pro/Shaders");
            var fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont, 90, 9,
                GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (fontAsset == null)
                throw new InvalidOperationException("TMP could not create a font asset from " + SourceFontPath);

            string characters = RequiredFontCharacters();
            fontAsset.TryAddCharacters(characters, out string missingCharacters);
            if (!string.IsNullOrEmpty(missingCharacters))
                Debug.LogWarning("[LestingCraft] TMP font characters not present: " + missingCharacters);
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            fontAsset.name = "DejaVuSans SDF";
            if (fontAsset.material != null) fontAsset.material.name = "DejaVuSans SDF Material";
            if (fontAsset.atlasTextures != null)
                for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
                    if (fontAsset.atlasTextures[i] != null)
                        fontAsset.atlasTextures[i].name = "DejaVuSans Atlas " + i;

            if (!IsProjectFontUsable(fontAsset))
                throw new InvalidOperationException("TMP font atlas generation did not produce usable glyphs");

            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            if (fontAsset.material != null && !EditorUtility.IsPersistent(fontAsset.material))
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            if (fontAsset.atlasTextures != null)
                foreach (var atlas in fontAsset.atlasTextures)
                    if (atlas != null && !EditorUtility.IsPersistent(atlas))
                        AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FontAssetPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        }

        static string RequiredFontCharacters()
        {
            // Basic Latin, Latin-1 and Cyrillic cover the game UI and local
            // Russian/English chat. Keep the set deterministic for CI builds.
            var characters = new StringBuilder();
            for (int c = 32; c <= 126; c++) characters.Append((char)c);
            for (int c = 160; c <= 255; c++) characters.Append((char)c);
            for (int c = 1024; c <= 1279; c++) characters.Append((char)c);
            characters.Append("€£¥©®°±×÷–—…“”‘’•№→←↑↓✓✗✔✖");
            return characters.ToString();
        }

        static bool IsProjectFontUsable(TMP_FontAsset font)
        {
            if (font == null || font.material == null || font.atlasTextures == null ||
                font.atlasTextures.Length == 0 || font.atlasTextures[0] == null) return false;
            if (font.atlasTextures[0].width <= 1 || font.atlasTextures[0].height <= 1) return false;
            if (font.characterTable == null || font.characterTable.Count < 100) return false;
            return font.HasCharacter('A') && font.HasCharacter('Я') && font.HasCharacter('ё') &&
                font.HasCharacter('→') && font.HasCharacter('✓') && font.HasCharacter('—') && font.HasCharacter('×');
        }

        static void EnsureTmpSettings(TMP_FontAsset fontAsset)
        {
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<TMP_Settings>();
                settings.name = "TMP Settings";
                AssetDatabase.CreateAsset(settings, TmpSettingsPath);
            }

            // defaultFontAsset is static in this Unity version. Write serialized
            // fields on the actual asset so a fresh player loads the same setup.
            var serialized = new SerializedObject(settings);
            if (fontAsset != null)
                SetSerializedReference(serialized, "m_defaultFontAsset", fontAsset);
            SetSerializedReference(serialized, "m_defaultStyleSheet",
                AssetDatabase.LoadAssetAtPath<TMP_StyleSheet>(DefaultStyleSheetPath));
            SetSerializedReference(serialized, "m_leadingCharacters",
                AssetDatabase.LoadAssetAtPath<TextAsset>(LeadingCharactersPath));
            SetSerializedReference(serialized, "m_followingCharacters",
                AssetDatabase.LoadAssetAtPath<TextAsset>(FollowingCharactersPath));
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(TmpSettingsPath, ImportAssetOptions.ForceSynchronousImport);
        }

        static void SetSerializedReference(SerializedObject serialized, string propertyName, UnityEngine.Object value)
        {
            if (value == null) return;
            var property = serialized.FindProperty(propertyName);
            if (property == null)
                throw new InvalidOperationException("TMP Settings serialized field was not found: " + propertyName);
            property.objectReferenceValue = value;
        }

        static void EnsureAITextures()
        {
            const string folder = "Assets/Resources/Textures/AI";
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.isReadable = true;
                importer.textureType = TextureImporterType.Default;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }
        }

        static void EnsureUIAssetSettings()
        {
            ConfigureUISpriteFolder("Assets/Resources/UI/Icons");
            ConfigureUISpriteFolder("Assets/Resources/UI/Buttons");
        }

        static void ConfigureUISpriteFolder(string folder)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.isReadable = true;
                // Runtime UI creates sprites from these textures. Keeping the
                // main asset as Texture2D makes Resources.Load<Texture2D>
                // reliable even when the repository has no .meta files.
                importer.textureType = TextureImporterType.Default;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.maxTextureSize = 2048;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        static void EnsureWaterAndSkyTextureSettings()
        {
            ConfigureTextureFolder("Assets/Resources/Textures/Water", false);
            ConfigureTextureFolder("Assets/Resources/Textures/Sky", true);
        }

        static void ConfigureTextureFolder(string folder, bool sRGB)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.isReadable = true;
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = sRGB;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
        }

        static UniversalRenderPipelineAsset EnsurePipelineAsset()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelineAssetPath);
            if (pipeline == null)
            {
                // Create() initializes an in-memory renderer. The builtin
                // loader additionally creates and assigns a persistent
                // renderer asset (and initializes URP post-process resources),
                // so the saved pipeline does not lose its renderer on reload.
                pipeline = UniversalRenderPipelineAsset.Create();
                pipeline.name = "LC_URP_Pipeline";
                var builtinRenderer = pipeline.LoadBuiltinRendererData(RendererType.UniversalRenderer) as UniversalRendererData;
                if (builtinRenderer == null)
                    throw new InvalidOperationException("URP could not create its builtin renderer asset.");
                AssetDatabase.CreateAsset(pipeline, PipelineAssetPath);
            }

            pipeline.renderScale = 1.0f;
            pipeline.shadowDistance = 220f;
            pipeline.shadowCascadeCount = 4;

            UniversalRendererData rendererData = null;
            if (pipeline.rendererDataList.Length > 0)
                rendererData = pipeline.rendererDataList[0] as UniversalRendererData;
            if (rendererData == null || !EditorUtility.IsPersistent(rendererData))
            {
                // Do not overwrite an existing user renderer asset. On a clean
                // CI checkout there is none, so the builtin loader is safe and
                // also repairs older in-memory-only bootstrap output.
                if (!File.Exists(RendererAssetPath))
                    rendererData = pipeline.LoadBuiltinRendererData(RendererType.UniversalRenderer)
                        as UniversalRendererData;
                else
                    rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            }
            if (rendererData == null)
            {
                Debug.LogError("[LestingCraft] Could not create the URP universal renderer asset.");
                return pipeline;
            }

            // Forward is intentional: the custom voxel shaders currently have
            // UniversalForward passes and Forward is supported on Windows and
            // Android. Deferred can be added later with explicit GBuffer passes.
            rendererData.renderingMode = RenderingMode.Forward;
            rendererData.name = "LC_UniversalRenderer";
            EditorUtility.SetDirty(rendererData);
            EditorUtility.SetDirty(pipeline);
            // Save once at the end of EnsureProject. Saving here can reload
            // the asset database and invalidate the pipeline reference used
            // by the subsequent project-settings bootstrap steps.
            return pipeline;
        }

        static void ApplyPipeline(RenderPipelineAsset pipeline)
        {
            if (pipeline == null)
                throw new InvalidOperationException("Cannot configure a missing render pipeline asset.");
            Debug.Log("[LestingCraft] Applying URP pipeline: " + pipeline.name +
                "; shader tag=" + pipeline.renderPipelineShaderTag);
            GraphicsSettings.defaultRenderPipeline = pipeline;

            // Set every quality level's serialized pipeline reference. Changing
            // only the active level can leave another enabled level on the
            // built-in pipeline, which strips UniversalPipeline shaders from
            // the Windows player. This is the same serialized field used by
            // Unity's Quality Settings inspector; preserve all other settings.
            UnityEngine.Object qualitySettingsObject = QualitySettings.GetQualitySettings();
            if (qualitySettingsObject == null)
            {
                var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
                if (assets.Length > 0) qualitySettingsObject = assets[0];
            }
            if (qualitySettingsObject == null)
                throw new InvalidOperationException("Could not load QualitySettings for render pipeline assignment.");

            var serializedQuality = new SerializedObject(qualitySettingsObject);
            var levels = serializedQuality.FindProperty("m_QualitySettings");
            if (levels == null)
                throw new InvalidOperationException("QualitySettings.m_QualitySettings was not found.");

            for (int i = 0; i < levels.arraySize; i++)
            {
                var level = levels.GetArrayElementAtIndex(i);
                var pipelineProperty = level.FindPropertyRelative("customRenderPipeline");
                if (pipelineProperty == null)
                    throw new InvalidOperationException("Quality level customRenderPipeline was not found at index " + i + ".");
                pipelineProperty.objectReferenceValue = pipeline;
            }
            serializedQuality.ApplyModifiedPropertiesWithoutUndo();

            // The default pipeline and every serialized quality-level reference
            // are now configured. Avoid changing only the active level here;
            // doing so can trigger an unnecessary editor refresh during CI.
            Debug.Log("[LestingCraft] Configured URP shader tag: " + pipeline.renderPipelineShaderTag +
                "; quality levels=" + levels.arraySize);
        }

        static void IncludeVoxelShaders()
        {
            var paths = new[]
            {
                "Assets/Shaders/VoxelTerrain.shader",
                "Assets/Shaders/VoxelLeaves.shader",
                "Assets/Shaders/VoxelWater.shader",
                "Assets/Shaders/SkyboxPartlyCloudy.shader",
                "Assets/Shaders/InventoryVoxel.shader"
            };
            var shaders = new List<Shader>();
            foreach (var path in paths)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null)
                    throw new InvalidOperationException("Required voxel shader was not imported: " + path);
                shaders.Add(shader);
            }

            // Unity 6000.7 no longer exposes alwaysIncludedShaders as a C#
            // property. Edit the serialized project setting instead, retaining
            // any shaders already configured by the user.
            var settingsObject = GraphicsSettings.GetGraphicsSettings();
            if (settingsObject == null)
            {
                var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
                if (assets.Length > 0) settingsObject = assets[0];
            }
            if (settingsObject == null)
                throw new InvalidOperationException("Could not load GraphicsSettings for shader inclusion.");

            var serializedSettings = new SerializedObject(settingsObject);
            var alwaysIncluded = serializedSettings.FindProperty("m_AlwaysIncludedShaders");
            if (alwaysIncluded == null)
                throw new InvalidOperationException("GraphicsSettings.m_AlwaysIncludedShaders was not found.");

            foreach (var shader in shaders)
            {
                bool found = false;
                for (int i = 0; i < alwaysIncluded.arraySize; i++)
                {
                    if (alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    {
                        found = true;
                        break;
                    }
                }
                if (found) continue;
                int index = alwaysIncluded.arraySize;
                alwaysIncluded.arraySize = index + 1;
                alwaysIncluded.GetArrayElementAtIndex(index).objectReferenceValue = shader;
            }
            serializedSettings.ApplyModifiedProperties();
        }

        static void EnsureScene()
        {
            var sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (sceneAsset == null)
            {
                // Remove the old hand-written placeholder if it exists; it is
                // not a valid Unity scene and cannot be opened by BuildPlayer.
                if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (!EditorSceneManager.SaveScene(scene, ScenePath))
                    throw new InvalidOperationException("Could not save " + ScenePath);
                AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceSynchronousImport);
            }
            RegisterScene();
        }

        static void EnsureShaderMaterials()
        {
            CreateMaterialIfMissing("Assets/Resources/LC/Mat_VoxelTerrain.mat",
                "Assets/Shaders/VoxelTerrain.shader");
            CreateMaterialIfMissing("Assets/Resources/LC/Mat_VoxelLeaves.mat",
                "Assets/Shaders/VoxelLeaves.shader");
            CreateMaterialIfMissing("Assets/Resources/LC/Mat_VoxelWater.mat",
                "Assets/Shaders/VoxelWater.shader");
            CreateMaterialIfMissing("Assets/Resources/LC/Mat_Sky.mat",
                "Assets/Shaders/SkyboxPartlyCloudy.shader");
            CreateMaterialIfMissing("Assets/Resources/LC/Mat_InventoryVoxel.mat",
                "Assets/Shaders/InventoryVoxel.shader");
        }

        static void CreateMaterialIfMissing(string matPath, string shaderPath)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null) return;
            AssetDatabase.ImportAsset(shaderPath, ImportAssetOptions.ForceSynchronousImport);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (shader == null)
            {
                Debug.LogWarning($"[LestingCraft] Shader at '{shaderPath}' not found; material was not created.");
                return;
            }
            var mat = new Material(shader) { name = Path.GetFileNameWithoutExtension(matPath) };
            AssetDatabase.CreateAsset(mat, matPath);
            EditorUtility.SetDirty(mat);
        }

        static void RegisterScene()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == ScenePath)
                {
                    scenes[i].enabled = true;
                    found = true;
                    break;
                }
            }
            if (!found) scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
