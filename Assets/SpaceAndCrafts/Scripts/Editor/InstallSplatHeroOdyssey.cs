#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpaceAndCrafts.Art;
using SpaceAndCrafts.Player;
using SpaceAndCrafts.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpaceAndCrafts.EditorTools
{
    /// <summary>
    /// Installs the Blender-sculpted Splat_Hero_Odyssey rig, URP plush/twill materials,
    /// Splat_Odyssey_Playable AnimatorController, clean Splat_TEMP.prefab, and seats Splat
    /// flush on the ground in RainbowWorld_Arrival.unity and HomeMenu.unity.
    /// </summary>
    public static class InstallSplatHeroOdyssey
    {
        private const string AssetRoot = "Assets/SpaceAndCrafts/Art/Characters/Splat/OdysseyHero";
        private const string FbxPath = AssetRoot + "/Splat_Hero_Odyssey.fbx";
        private const string CapNormalPath = AssetRoot + "/Splat_CapTwill_Normal.png";
        private const string PlushNormalPath = AssetRoot + "/Splat_Plush_Normal.png";
        private const string MaterialsFolder = AssetRoot + "/Materials";
        private const string ControllerPath = AssetRoot + "/Splat_Odyssey_Playable.controller";
        private const string PlayerPrefabPath = "Assets/SpaceAndCrafts/Prefabs/Characters/Splat_TEMP.prefab";
        private const string ArrivalScenePath = "Assets/SpaceAndCrafts/Scenes/RainbowWorld/RainbowWorld_Arrival.unity";
        private const string HomeMenuScenePath = "Assets/SpaceAndCrafts/Scenes/Menus/HomeMenu.unity";

        private static readonly string[] CampaignWorldScenePaths =
        {
            "Assets/SpaceAndCrafts/Scenes/Worlds/World02_CorkscrewCanopy.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World03_MagnetMarsh.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World04_BubbleBazaar.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World05_ClockworkCrater.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World06_FrostedFilament.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World07_EchoAtelier.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World08_TideTinkerYard.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World09_NebulaNursery.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World10_ScrapCathedral.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World11_PaperSkiesObservatory.unity",
            "Assets/SpaceAndCrafts/Scenes/Worlds/World12_RibbonRidgeCanyon.unity",
        };

        // Local Y offset aligning flat soles (Y=0) to CharacterController bottom (center.y=0.55 - height/2=0.575 - skin=0.03 ≈ -0.055)
        private const float VisualLocalY = -0.048f;
        private const float VisualLocalScale = 1.12f;
        // World 1 reference hero scale: Splat_TEMP (0.60) * VisualLocalScale (1.12) = 0.672 world units.
        private const float TargetWorldVisualScale = 0.60f * VisualLocalScale;
        private const float MinimumWalkableGroundNormalY = 0.65f;

        [MenuItem("Space & Crafts/Install Splat Hero Odyssey (Model + Anim + Scenes) %&#s")]
        public static void InstallAll()
        {
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                ConfigureNormalMaps();
                var materials = CreateOrUpdateMaterials();
                var avatar = ConfigureFbxAndClips(materials);
                var controller = BuildPlayableController();

                InstallInArrivalScene(avatar, controller, materials);
                InstallInHomeMenuScene(avatar, controller, materials);
                var updatedWorlds = InstallInCampaignWorlds(avatar, controller);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log($"[InstallSplatHeroOdyssey] SUCCESS: Installed Splat_Hero_Odyssey, materials, controller, Splat_TEMP.prefab, RainbowWorld_Arrival, HomeMenu, and {updatedWorlds} campaign worlds (Worlds 02-12).");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        [MenuItem("Space & Crafts/Install Splat Hero Odyssey (Arrival Only)")]
        public static void InstallArrivalOnly()
        {
            var avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isValid);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (avatar == null || controller == null)
                throw new InvalidOperationException("The authored Splat avatar and controller must be available.");

            InstallInArrivalScene(avatar, controller, null);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Space & Crafts/Install Splat Hero Odyssey (Worlds 02-12 Only)")]
        public static void InstallCampaignWorldsOnly()
        {
            try
            {
                var avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isValid);
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                if (avatar == null || controller == null)
                {
                    InstallAll();
                    return;
                }

                var updatedWorlds = InstallInCampaignWorlds(avatar, controller);
                AssetDatabase.SaveAssets();
                Debug.Log($"[InstallSplatHeroOdyssey] SUCCESS: Installed Splat_Hero_Odyssey in {updatedWorlds} campaign worlds (Worlds 02-12).");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        [MenuItem("Space & Crafts/Refresh Splat Prefab Face Details (Clean Authored Face)")]
        public static void RefreshPrefabFaceOnly()
        {
            var prefabContents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var visual = SplatMeshyVisualMode.ResolveVisual(prefabContents.transform);
                if (visual == null)
                {
                    throw new InvalidOperationException("Splat_TEMP prefab has no resolvable Meshy/Odyssey visual root.");
                }

                StripLegacyFaceAndCapOverlays(visual);

                var savedPrefab = PrefabUtility.SaveAsPrefabAsset(prefabContents, PlayerPrefabPath, out var saveSucceeded);
                if (!saveSucceeded || savedPrefab == null)
                {
                    throw new IOException("Unity did not save the Splat_TEMP prefab face cleanup.");
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.ImportAsset(PlayerPrefabPath, ImportAssetOptions.ForceUpdate);
                Debug.Log("[InstallSplatHeroOdyssey] Cleaned Splat_TEMP prefab: stripped legacy pupil spheres & duplicate rear cap bill; authored Odyssey face preserved.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabContents);
            }
        }

        private static void ConfigureNormalMaps()
        {
            foreach (var texPath in new[] { CapNormalPath, PlushNormalPath })
            {
                var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (importer == null) continue;
                var changed = false;
                if (importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    changed = true;
                }
                if (importer.wrapMode != TextureWrapMode.Repeat)
                {
                    importer.wrapMode = TextureWrapMode.Repeat;
                    changed = true;
                }
                if (changed) importer.SaveAndReimport();
            }
        }

        private static Dictionary<string, Material> CreateOrUpdateMaterials()
        {
            EnsureFolder(MaterialsFolder);
            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? litShader;
            var capNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(CapNormalPath);
            var plushNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(PlushNormalPath);

            var specs = new (string name, Shader shader, Color baseColor, float smoothness, Texture2D normal, float bumpScale, float normalTile, Color? emission)[]
            {
                // Warm creamy porcelain-white matte plush body calibrated for URP ACES (no highlight blowout!)
                ("Mat_Splat_Body",       litShader,   new Color(0.960f, 0.945f, 0.920f, 1f), 0.16f, plushNormal, 0.09f, 4f, new Color(0.055f, 0.052f, 0.048f, 1f)),
                // Rich royal craft-violet backwards cap (calibrated against ACES so sunlit purple stays true violet, NOT neon magenta!)
                ("Mat_Splat_Cap",        litShader,   new Color(0.28f, 0.10f, 0.74f, 1f),    0.20f, capNormal,   0.24f, 6f, new Color(0.015f, 0.004f, 0.045f, 1f)),
                // Slightly brighter snapback strap & pegs
                ("Mat_Splat_CapStrap",   litShader,   new Color(0.36f, 0.15f, 0.84f, 1f),    0.30f, null,        0.0f,  1f, new Color(0.020f, 0.006f, 0.055f, 1f)),
                // Rich plush royal-violet mitten arms & pillow feet
                ("Mat_Splat_Limbs",      litShader,   new Color(0.32f, 0.11f, 0.80f, 1f),    0.22f, plushNormal, 0.10f, 4f, new Color(0.018f, 0.005f, 0.050f, 1f)),
                // Deep velvety dark-violet glossy eyes (solid dark purple oval matching SplatApprovedCapEyePortrait.png!)
                ("Mat_Splat_Eye",        litShader,   new Color(0.14f, 0.025f, 0.36f, 1f),   0.56f, null,        0.0f,  1f, new Color(0.010f, 0.002f, 0.028f, 1f)),
                // Retained material asset only for backwards compatibility (unused on OdysseyHero)
                ("Mat_Splat_Pupil",      litShader,   new Color(0.06f, 0.018f, 0.16f, 1f),   0.40f, null,        0.0f,  1f, null),
                // Crisp pure-white sparkling eye catchlights (Unlit so they ALWAYS pop cleanly!)
                ("Mat_Splat_Catchlight", unlitShader, Color.white,                           0.0f,  null,        0.0f,  1f, null),
                // Arched royal-violet eyebrows
                ("Mat_Splat_Brow",       litShader,   new Color(0.30f, 0.10f, 0.76f, 1f),    0.26f, null,        0.0f,  1f, new Color(0.015f, 0.004f, 0.045f, 1f)),
                // Rich dark espresso-black satin smile
                ("Mat_Splat_Smile",      litShader,   new Color(0.06f, 0.035f, 0.045f, 1f),  0.42f, null,        0.0f,  1f, null),
            };

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in specs)
            {
                var matPath = $"{MaterialsFolder}/{s.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(s.shader) { name = s.name };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = s.shader;
                }

                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", s.baseColor);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", s.baseColor);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", s.smoothness);
                if (mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", s.normal);
                    if (s.normal != null)
                    {
                        mat.EnableKeyword("_NORMALMAP");
                        mat.SetFloat("_BumpScale", s.bumpScale);
                        mat.SetTextureScale("_BaseMap", new Vector2(s.normalTile, s.normalTile));
                        mat.SetTextureScale("_BumpMap", new Vector2(s.normalTile, s.normalTile));
                    }
                    else
                    {
                        mat.DisableKeyword("_NORMALMAP");
                    }
                }
                if (mat.HasProperty("_EmissionColor"))
                {
                    if (s.emission.HasValue)
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", s.emission.Value);
                    }
                    else
                    {
                        mat.DisableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.black);
                    }
                }

                EditorUtility.SetDirty(mat);
                map[s.name] = mat;
            }
            AssetDatabase.SaveAssets();
            return map;
        }

        private static Avatar ConfigureFbxAndClips(Dictionary<string, Material> materials)
        {
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null)
                throw new FileNotFoundException("Missing Splat_Hero_Odyssey.fbx", FbxPath);

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            // Remap FBX materials to our authored URP materials!
            foreach (var kv in materials)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            }

            // First reimport to discover all NLA clips cleanly
            importer.SaveAndReimport();

            // Configure exact looping flags on discovered clips
            var loopingClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Splat_Idle", "Splat_Walk", "Splat_Run", "Splat_Listen", "Splat_Victory"
            };
            var defaultClips = importer.defaultClipAnimations;
            if (defaultClips != null && defaultClips.Length > 0)
            {
                var configured = new ModelImporterClipAnimation[defaultClips.Length];
                for (var i = 0; i < defaultClips.Length; i++)
                {
                    var clip = defaultClips[i];
                    var cleanName = NormalizeClipName(clip.name);
                    clip.name = cleanName;
                    var shouldLoop = loopingClips.Contains(cleanName);
                    clip.loopTime = shouldLoop;
                    clip.loopPose = shouldLoop;
                    configured[i] = clip;
                }
                importer.clipAnimations = configured;
                importer.SaveAndReimport();
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isValid);
            if (avatar == null)
                throw new InvalidOperationException("Splat_Hero_Odyssey.fbx did not generate a valid Generic Avatar.");
            return avatar;
        }

        private static string NormalizeClipName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return rawName;
            // Strip Blender NLA prefix like "Armature|Splat_Idle" -> "Splat_Idle"
            var pipe = rawName.LastIndexOf('|');
            return pipe >= 0 && pipe < rawName.Length - 1 ? rawName.Substring(pipe + 1) : rawName;
        }

        private static AnimatorController BuildPlayableController()
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
                AssetDatabase.DeleteAsset(ControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.parameters = new[]
            {
                Param("MoveSpeed", AnimatorControllerParameterType.Float),
                Param("Jump", AnimatorControllerParameterType.Trigger),
                Param("Land", AnimatorControllerParameterType.Trigger),
                Param("Victory", AnimatorControllerParameterType.Trigger),
                Param("Personality", AnimatorControllerParameterType.Trigger),
                Param("PersonalityIdle", AnimatorControllerParameterType.Int),
                Param("Pickup", AnimatorControllerParameterType.Trigger),
                Param("Dodge", AnimatorControllerParameterType.Trigger),
                Param("AirAttack", AnimatorControllerParameterType.Trigger),
                Param("RunJumpRoll", AnimatorControllerParameterType.Trigger),
                Param("Hit", AnimatorControllerParameterType.Trigger),
                Param("UseInvention", AnimatorControllerParameterType.Trigger),
                Param("Discover", AnimatorControllerParameterType.Trigger),
                Param("Listen", AnimatorControllerParameterType.Trigger),
                Param("Oops", AnimatorControllerParameterType.Trigger),
            };

            var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<AnimationClip>()
                .Where(c => c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            AnimationClip Req(string suffix)
            {
                var found = clips.FirstOrDefault(c => c.name.Equals(suffix, StringComparison.OrdinalIgnoreCase))
                    ?? clips.FirstOrDefault(c => c.name.IndexOf(suffix, StringComparison.OrdinalIgnoreCase) >= 0);
                if (found == null)
                    throw new InvalidOperationException($"Clip '{suffix}' not found in {FbxPath}. Available: {string.Join(", ", clips.Select(c => c.name))}");
                return found;
            }

            var idle = Req("Splat_Idle");
            var walk = Req("Splat_Walk");
            var run = Req("Splat_Run");
            var jump = Req("Splat_Jump");
            var land = Req("Splat_Land");
            var wave = Req("Splat_Personality");
            var pickup = Req("Splat_Pickup");
            var discover = Req("Splat_Discover");
            var oops = Req("Splat_Oops");
            var listen = Req("Splat_Listen");
            var victory = Req("Splat_Victory");
            var useInv = Req("Splat_UseInvention");
            var hit = Req("Splat_Hit");
            var spin = Req("Splat_Spin");

            var sm = controller.layers[0].stateMachine;
            while (sm.states.Length > 0) sm.RemoveState(sm.states[0].state);

            var locomotion = sm.AddState("Locomotion");
            var blend = new BlendTree
            {
                name = "Splat Odyssey Idle Walk Run",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "MoveSpeed",
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy
            };
            blend.AddChild(idle, 0f);
            blend.AddChild(walk, 0.45f);
            blend.AddChild(run, 2f);
            AssetDatabase.AddObjectToAsset(blend, controller);
            locomotion.motion = blend;
            sm.defaultState = locomotion;

            var jumpState = sm.AddState("Jump"); jumpState.motion = jump;
            var landState = sm.AddState("Land"); landState.motion = land;
            var waveState = sm.AddState("Personality"); waveState.motion = wave;
            var pickupState = sm.AddState("Pickup"); pickupState.motion = pickup;
            var discoverState = sm.AddState("Discover"); discoverState.motion = discover;
            var oopsState = sm.AddState("Oops"); oopsState.motion = oops;
            var listenState = sm.AddState("Listen"); listenState.motion = listen;
            var victoryState = sm.AddState("Victory"); victoryState.motion = victory;
            var useInvState = sm.AddState("UseInvention"); useInvState.motion = useInv;
            var hitState = sm.AddState("Hit"); hitState.motion = hit;
            var dodgeState = sm.AddState("Dodge"); dodgeState.motion = spin;
            var attackState = sm.AddState("AirAttack"); attackState.motion = spin;
            var rollState = sm.AddState("RunJumpRoll"); rollState.motion = spin;

            // Crisp Mario-style locomotion/jump/land transitions
            var toJump = locomotion.AddTransition(jumpState);
            toJump.hasExitTime = false; toJump.duration = 0.06f;
            toJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            var landToJump = landState.AddTransition(jumpState);
            landToJump.hasExitTime = false; landToJump.duration = 0.05f;
            landToJump.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

            var toLand = jumpState.AddTransition(landState);
            toLand.hasExitTime = false; toLand.duration = 0.05f;
            toLand.AddCondition(AnimatorConditionMode.If, 0f, "Land");

            var invToLand = useInvState.AddTransition(landState);
            invToLand.hasExitTime = false; invToLand.duration = 0.06f;
            invToLand.AddCondition(AnimatorConditionMode.If, 0f, "Land");

            ExitTo(landState, locomotion, 0.88f, 0.08f);
            // Allow running out of Land immediately for snappy Mario feel!
            var landToRun = landState.AddTransition(locomotion);
            landToRun.hasExitTime = false; landToRun.duration = 0.08f;
            landToRun.AddCondition(AnimatorConditionMode.Greater, 0.35f, "MoveSpeed");

            // One-shot actions & reactions (AnyState so they ALWAYS trigger cleanly!)
            AddAnyStateOneShot(sm, locomotion, waveState, "Personality", 0.94f, true);
            AddAnyStateOneShot(sm, locomotion, pickupState, "Pickup", 0.90f, false);
            AddAnyStateOneShot(sm, locomotion, discoverState, "Discover", 0.92f, false);
            AddAnyStateOneShot(sm, locomotion, oopsState, "Oops", 0.92f, false);
            AddAnyStateOneShot(sm, locomotion, useInvState, "UseInvention", 0.92f, false);
            AddAnyStateOneShot(sm, locomotion, hitState, "Hit", 0.92f, false);
            AddAnyStateOneShot(sm, locomotion, dodgeState, "Dodge", 0.90f, false);
            AddAnyStateOneShot(sm, locomotion, attackState, "AirAttack", 0.90f, false);
            AddAnyStateOneShot(sm, locomotion, rollState, "RunJumpRoll", 0.90f, false);

            // Listen holds attentively until Victory arrives!
            var toListen = sm.AddAnyStateTransition(listenState);
            toListen.hasExitTime = false; toListen.duration = 0.08f; toListen.canTransitionToSelf = false;
            toListen.AddCondition(AnimatorConditionMode.If, 0f, "Listen");

            // Victory celebrates joyfully!
            var toVictory = sm.AddAnyStateTransition(victoryState);
            toVictory.hasExitTime = false; toVictory.duration = 0.08f; toVictory.canTransitionToSelf = false;
            toVictory.AddCondition(AnimatorConditionMode.If, 0f, "Victory");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void AddAnyStateOneShot(AnimatorStateMachine sm, AnimatorState locomotion,
            AnimatorState target, string trigger, float exitTime, bool interruptOnMove)
        {
            var t = sm.AddAnyStateTransition(target);
            t.hasExitTime = false;
            t.duration = 0.07f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            ExitTo(target, locomotion, exitTime, 0.10f);
            if (interruptOnMove)
            {
                var moveOut = target.AddTransition(locomotion);
                moveOut.hasExitTime = false;
                moveOut.duration = 0.10f;
                moveOut.AddCondition(AnimatorConditionMode.Greater, 0.15f, "MoveSpeed");
            }
        }

        private static void ExitTo(AnimatorState src, AnimatorState dst, float exitTime, float duration)
        {
            var t = src.AddTransition(dst);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = duration;
        }

        private static void InstallInArrivalScene(Avatar avatar, AnimatorController controller,
            IReadOnlyDictionary<string, Material> materials)
        {
            var scene = EditorSceneManager.OpenScene(ArrivalScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException($"Could not open arrival scene: {ArrivalScenePath}");

            var splat = GameObject.Find("Splat_TEMP");
            if (splat == null)
                throw new InvalidOperationException("Splat_TEMP not found in RainbowWorld_Arrival.unity");

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset == null)
                throw new FileNotFoundException("Could not load Splat_Hero_Odyssey.fbx", FbxPath);

            // Remove ALL stale Meshy children (both duplicate Iter1791 & old Iter1858!)
            for (var i = splat.transform.childCount - 1; i >= 0; i--)
            {
                var child = splat.transform.GetChild(i);
                if (child.name == OrganicSplatBuilder.VisualRootName)
                {
                    child.gameObject.SetActive(false);
                    continue;
                }
                if (child.name.Contains("Meshy") || child.name.Contains("Odyssey")
                    || child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null
                    || child.GetComponentInChildren<Animator>(true) != null)
                {
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
                }
            }

            // Strip any stale MeshyPropLife / MeshyIdleAnim on Splat_TEMP so generic prop pulsing NEVER hijacks the player hero!
            foreach (var staleLife in splat.GetComponentsInChildren<MeshyPropLife>(true))
                UnityEngine.Object.DestroyImmediate(staleLife);
            foreach (var staleIdle in splat.GetComponentsInChildren<MeshyIdleAnim>(true))
                UnityEngine.Object.DestroyImmediate(staleIdle);

            // Instantiate clean Splat_Hero_Odyssey as the ONE AND ONLY ART_MeshySplatVisual!
            // Splat_Hero_Odyssey already includes sculpted curved backwards visor, solid glossy deep-violet eyes,
            // and crisp unlit catchlights — do NOT overlay legacy pupil spheres or a second rear cap bill!
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, splat.transform);
            visual.name = SplatMeshyVisualMode.MeshyVisualRootName;
            visual.SetActive(true);
            visual.transform.localPosition = new Vector3(0f, VisualLocalY, 0f);
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * VisualLocalScale;
            StripLegacyFaceAndCapOverlays(visual.transform);

            var animator = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var motor = splat.GetComponent<SplatMotor>();
            var driver = visual.GetComponent<SplatMeshyAnimatorDriver>() ?? visual.AddComponent<SplatMeshyAnimatorDriver>();
            var driverSo = new SerializedObject(driver);
            driverSo.FindProperty("animator").objectReferenceValue = animator;
            driverSo.FindProperty("motor").objectReferenceValue = motor;
            driverSo.ApplyModifiedPropertiesWithoutUndo();

            var personality = visual.GetComponent<SplatMeshyIdlePersonalityDriver>() ?? visual.AddComponent<SplatMeshyIdlePersonalityDriver>();
            var persSo = new SerializedObject(personality);
            persSo.FindProperty("animator").objectReferenceValue = animator;
            persSo.FindProperty("motor").objectReferenceValue = motor;
            persSo.ApplyModifiedPropertiesWithoutUndo();

            // Update SplatMeshyVisualMode preferred controller
            var mode = splat.GetComponent<SplatMeshyVisualMode>() ?? splat.AddComponent<SplatMeshyVisualMode>();
            mode.enabled = true;
            var modeSo = new SerializedObject(mode);
            modeSo.FindProperty("preferredAnimatorControllerName").stringValue = controller.name;
            modeSo.ApplyModifiedPropertiesWithoutUndo();

            // Disable legacy SplatSkeletonAnimator
            var legacyAnim = splat.GetComponent<SplatSkeletonAnimator>();
            if (legacyAnim != null) legacyAnim.enabled = false;

            // Bind SplatFeelPresenter to the new visual root
            var feel = splat.GetComponent<SplatFeelPresenter>();
            if (feel != null)
            {
                var feelSo = new SerializedObject(feel);
                feelSo.FindProperty("visualRoot").objectReferenceValue = visual.transform;
                feelSo.FindProperty("skinnedLandSquash").vector3Value = new Vector3(1.06f, 0.90f, 1.06f);
                feelSo.FindProperty("skinnedGroundPoundSquash").vector3Value = new Vector3(1.12f, 0.82f, 1.12f);
                feelSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // Ensure crisp Mario contact shadow exists on Splat_TEMP!
            if (splat.GetComponent<PlayerLandingShadow>() == null)
            {
                splat.AddComponent<PlayerLandingShadow>();
            }

            // Keep the production field kit on the same player root and action
            // asset as movement so keyboard, mouse, and gamepad remain aligned.
            var abilityReader = splat.GetComponent<SplatInputReader>();
            var abilities = splat.GetComponent<SplatAbilityController>()
                ?? splat.AddComponent<SplatAbilityController>();
            var abilitySo = new SerializedObject(abilities);
            abilitySo.FindProperty("input").objectReferenceValue = abilityReader;
            abilitySo.FindProperty("aimCamera").objectReferenceValue = Camera.main;
            abilitySo.ApplyModifiedPropertiesWithoutUndo();
            var abilityHud = splat.GetComponent<SplatAbilityHud>() ?? splat.AddComponent<SplatAbilityHud>();
            var abilityHudSo = new SerializedObject(abilityHud);
            abilityHudSo.FindProperty("abilities").objectReferenceValue = abilities;
            abilityHudSo.FindProperty("input").objectReferenceValue = abilityReader;
            abilityHudSo.ApplyModifiedPropertiesWithoutUndo();
            abilityHud.Bind(abilities, abilityReader);

            // Hide the harsh neon-purple torus MeshRenderer on the spawn marker (ART_Checkpoint_Shelf)
            // right beneath Splat's ankles while keeping its Transform, SphereCollider, and CheckpointVolume intact!
            var spawnCheckpoint = GameObject.Find("ART_Checkpoint_Shelf");
            if (spawnCheckpoint != null)
            {
                var cpRenderer = spawnCheckpoint.GetComponent<MeshRenderer>();
                if (cpRenderer != null) cpRenderer.enabled = false;
            }

            // Seat Splat_TEMP cleanly on the actual spawn ground surface so Splat NEVER floats on Frame 1 or in Edit Mode!
            Physics.SyncTransforms();
            var spawnPos = splat.transform.position;
            var scaleY = Mathf.Abs(splat.transform.lossyScale.y);
            var ground = FindWalkableSpawnSupport(splat.transform, spawnPos, motor);
            var groundY = ground.point.y;
            var groundName = ground.collider.name;
            var seatedY = groundY - VisualLocalY * scaleY;
            splat.transform.position = new Vector3(spawnPos.x, seatedY, spawnPos.z);
            Debug.Log($"[InstallSplatHeroOdyssey] Seated Splat_TEMP on {groundName} at groundY={groundY:F3} -> rootY={seatedY:F3}");

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException($"Failed to save arrival scene: {ArrivalScenePath}");

            // Also save a clean reusable Splat_TEMP.prefab!
            EnsureFolder(Path.GetDirectoryName(PlayerPrefabPath)!.Replace('\\', '/'));
            if (PrefabUtility.SaveAsPrefabAsset(splat, PlayerPrefabPath) == null)
                throw new IOException($"Failed to save Splat player prefab: {PlayerPrefabPath}");
            Debug.Log($"[InstallSplatHeroOdyssey] Saved clean prefab at {PlayerPrefabPath}");
        }

        private static RaycastHit FindWalkableSpawnSupport(Transform playerRoot, Vector3 spawnPosition,
            SplatMotor motor)
        {
            var controller = playerRoot.GetComponent<CharacterController>();
            if (controller == null)
                throw new InvalidOperationException("Splat_TEMP needs a CharacterController before it can be grounded.");

            var groundMask = motor != null ? motor.GroundSupportMask : SplatMotor.DefaultWalkableGroundMask;
            var origin = spawnPosition + Vector3.up * 8f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 20f, groundMask, QueryTriggerInteraction.Ignore);
            var expectedGroundY = controller.bounds.min.y - controller.skinWidth;
            var bestVerticalDelta = float.PositiveInfinity;
            var found = false;
            var bestHit = default(RaycastHit);
            for (var i = 0; i < hits.Length; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.normal.y < MinimumWalkableGroundNormalY
                    || hit.transform == playerRoot || hit.transform.IsChildOf(playerRoot)
                    || hit.point.y > expectedGroundY + 0.10f)
                    continue;

                var verticalDelta = Mathf.Abs(hit.point.y - expectedGroundY);
                if (verticalDelta < bestVerticalDelta)
                {
                    bestVerticalDelta = verticalDelta;
                    bestHit = hit;
                    found = true;
                }
            }

            if (!found || bestVerticalDelta > 3f)
                throw new InvalidOperationException(
                    $"No walkable spawn support found beneath Splat at {spawnPosition}. "
                    + $"The nearest walkable surface was {(found ? bestVerticalDelta.ToString("F2") : "not") } m from the capsule base; "
                    + $"check the arrival route and Splat ground mask ({groundMask}).");

            return bestHit;
        }

        private static void InstallInHomeMenuScene(Avatar avatar, AnimatorController controller,
            IReadOnlyDictionary<string, Material> materials)
        {
            if (!File.Exists(HomeMenuScenePath)) return;
            var scene = EditorSceneManager.OpenScene(HomeMenuScenePath, OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException($"Could not open home menu scene: {HomeMenuScenePath}");
            var titleSplat = GameObject.Find("ART_TitleSplat");
            if (titleSplat == null) return;

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset == null) return;

            // Replace outdated purple ART_SplatVisual with clean Splat_Hero_Odyssey!
            for (var i = titleSplat.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(titleSplat.transform.GetChild(i).gameObject);
            }
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, titleSplat.transform);
            visual.name = "ART_SplatVisual";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            visual.transform.localScale = Vector3.one * 1.15f;
            StripLegacyFaceAndCapOverlays(visual.transform);
            var anim = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
            anim.avatar = avatar;
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException($"Failed to save home menu scene: {HomeMenuScenePath}");
        }

        private static int InstallInCampaignWorlds(Avatar avatar, AnimatorController controller)
        {
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset == null)
                throw new FileNotFoundException("Could not load Splat_Hero_Odyssey.fbx", FbxPath);

            var updated = 0;
            foreach (var scenePath in CampaignWorldScenePaths)
            {
                if (!File.Exists(scenePath)) continue;
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                if (!scene.IsValid() || !scene.isLoaded)
                    throw new InvalidOperationException($"Could not open campaign scene: {scenePath}");

                var splat = GameObject.Find("Splat_TEMP");
                if (splat == null)
                {
                    Debug.LogWarning($"[InstallSplatHeroOdyssey] Skipping {scenePath}: Splat_TEMP not found.");
                    continue;
                }

                // Deactivate legacy procedural ART_SplatVisual (kept for rollback) and strip stale Meshy/Odyssey rigs.
                for (var i = splat.transform.childCount - 1; i >= 0; i--)
                {
                    var child = splat.transform.GetChild(i);
                    if (child.name == OrganicSplatBuilder.VisualRootName)
                    {
                        child.gameObject.SetActive(false);
                        continue;
                    }
                    if (child.name.Contains("Meshy") || child.name.Contains("Odyssey")
                        || child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null
                        || child.GetComponentInChildren<Animator>(true) != null)
                    {
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
                    }
                }

                foreach (var staleLife in splat.GetComponentsInChildren<MeshyPropLife>(true))
                    UnityEngine.Object.DestroyImmediate(staleLife);
                foreach (var staleIdle in splat.GetComponentsInChildren<MeshyIdleAnim>(true))
                    UnityEngine.Object.DestroyImmediate(staleIdle);

                var rootScaleY = Mathf.Max(0.1f, Mathf.Abs(splat.transform.lossyScale.y));
                var localScale = TargetWorldVisualScale / rootScaleY;
                var cc = splat.GetComponent<CharacterController>();
                var localY = cc != null
                    ? cc.center.y - cc.height * 0.5f - cc.skinWidth + 0.007f
                    : VisualLocalY;

                var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, splat.transform);
                visual.name = SplatMeshyVisualMode.MeshyVisualRootName;
                visual.SetActive(true);
                visual.transform.localPosition = new Vector3(0f, localY, 0f);
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one * localScale;
                StripLegacyFaceAndCapOverlays(visual.transform);

                var animator = visual.GetComponent<Animator>() ?? visual.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var motor = splat.GetComponent<SplatMotor>();
                var driver = visual.GetComponent<SplatMeshyAnimatorDriver>() ?? visual.AddComponent<SplatMeshyAnimatorDriver>();
                var driverSo = new SerializedObject(driver);
                driverSo.FindProperty("animator").objectReferenceValue = animator;
                driverSo.FindProperty("motor").objectReferenceValue = motor;
                driverSo.ApplyModifiedPropertiesWithoutUndo();

                var personality = visual.GetComponent<SplatMeshyIdlePersonalityDriver>() ?? visual.AddComponent<SplatMeshyIdlePersonalityDriver>();
                var persSo = new SerializedObject(personality);
                persSo.FindProperty("animator").objectReferenceValue = animator;
                persSo.FindProperty("motor").objectReferenceValue = motor;
                persSo.ApplyModifiedPropertiesWithoutUndo();

                var mode = splat.GetComponent<SplatMeshyVisualMode>() ?? splat.AddComponent<SplatMeshyVisualMode>();
                mode.enabled = true;
                var modeSo = new SerializedObject(mode);
                modeSo.FindProperty("preferredAnimatorControllerName").stringValue = controller.name;
                modeSo.ApplyModifiedPropertiesWithoutUndo();

                var legacyAnim = splat.GetComponent<SplatSkeletonAnimator>();
                if (legacyAnim != null) legacyAnim.enabled = false;

                var feel = splat.GetComponent<SplatFeelPresenter>();
                if (feel != null)
                {
                    var feelSo = new SerializedObject(feel);
                    feelSo.FindProperty("visualRoot").objectReferenceValue = visual.transform;
                    feelSo.FindProperty("skinnedLandSquash").vector3Value = new Vector3(1.06f, 0.90f, 1.06f);
                    feelSo.FindProperty("skinnedGroundPoundSquash").vector3Value = new Vector3(1.12f, 0.82f, 1.12f);
                    feelSo.ApplyModifiedPropertiesWithoutUndo();
                }

                if (splat.GetComponent<PlayerLandingShadow>() == null)
                    splat.AddComponent<PlayerLandingShadow>();

                var abilityReader = splat.GetComponent<SplatInputReader>();
                if (abilityReader != null)
                {
                    var abilities = splat.GetComponent<SplatAbilityController>()
                        ?? splat.AddComponent<SplatAbilityController>();
                    var abilitySo = new SerializedObject(abilities);
                    abilitySo.FindProperty("input").objectReferenceValue = abilityReader;
                    abilitySo.FindProperty("aimCamera").objectReferenceValue = Camera.main;
                    abilitySo.ApplyModifiedPropertiesWithoutUndo();

                    var abilityHud = splat.GetComponent<SplatAbilityHud>() ?? splat.AddComponent<SplatAbilityHud>();
                    var abilityHudSo = new SerializedObject(abilityHud);
                    abilityHudSo.FindProperty("abilities").objectReferenceValue = abilities;
                    abilityHudSo.FindProperty("input").objectReferenceValue = abilityReader;
                    abilityHudSo.ApplyModifiedPropertiesWithoutUndo();
                    abilityHud.Bind(abilities, abilityReader);
                }

                // Seat Splat_TEMP cleanly onto the walkable spawn ground surface below it (e.g. when a world
                // upgrades from a raised graybox slab to continuous open-land terrain at y=0) so Splat
                // starts grounded on frame 1 instead of spawning 1.2m in mid-air!
                Physics.SyncTransforms();
                var spawnPos = splat.transform.position;
                var mask = motor != null ? motor.GroundSupportMask : SplatMotor.DefaultWalkableGroundMask;
                var hits = Physics.RaycastAll(spawnPos + Vector3.up * 4f, Vector3.down, 12f, mask, QueryTriggerInteraction.Ignore);
                var bestDist = float.PositiveInfinity;
                var foundGround = false;
                var groundY = spawnPos.y;
                for (var h = 0; h < hits.Length; h++)
                {
                    var hit = hits[h];
                    if (hit.collider == null || hit.normal.y < MinimumWalkableGroundNormalY
                        || hit.transform == splat.transform || hit.transform.IsChildOf(splat.transform)
                        || hit.point.y > spawnPos.y + 0.5f)
                        continue;
                    var dy = Mathf.Abs(spawnPos.y - hit.point.y);
                    if (dy < bestDist)
                    {
                        bestDist = dy;
                        groundY = hit.point.y;
                        foundGround = true;
                    }
                }
                if (foundGround && bestDist <= 5f)
                {
                    var seatedY = groundY - localY * rootScaleY + 0.01f;
                    splat.transform.position = new Vector3(spawnPos.x, seatedY, spawnPos.z);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException($"Failed to save campaign scene: {scenePath}");

                Debug.Log($"[InstallSplatHeroOdyssey] Upgraded {Path.GetFileNameWithoutExtension(scenePath)}: rootScaleY={rootScaleY:F2} -> localScale={localScale:F3}, localY={localY:F3}, seated={(foundGround ? splat.transform.position.y.ToString("F3") : "unchanged")}");
                updated++;
            }

            return updated;
        }

        private static void StripLegacyFaceAndCapOverlays(Transform visual)
        {
            if (visual == null) return;
            var all = visual.GetComponentsInChildren<Transform>(true);
            for (var i = all.Length - 1; i >= 0; i--)
            {
                var t = all[i];
                if (t == null) continue;
                if (t.name.StartsWith("ART_SplatPupil_", StringComparison.Ordinal)
                    || t.name.StartsWith("ART_SplatCatchlight_", StringComparison.Ordinal)
                    || t.name == SplatBackwardCapBillProduction.BillObjectName)
                {
                    UnityEngine.Object.DestroyImmediate(t.gameObject);
                }
            }
        }

        private static AnimatorControllerParameter Param(string name, AnimatorControllerParameterType type) =>
            new AnimatorControllerParameter { name = name, type = type };

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            var parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            var leaf = Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif
