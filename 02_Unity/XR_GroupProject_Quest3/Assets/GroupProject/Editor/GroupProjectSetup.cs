using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using L = XRE.GroupProject.TrainingRoomLayout;
using Object = UnityEngine.Object;

namespace XRE.GroupProject.EditorTools
{
    // Project setup and the shared builder of the three ITE scenes, ITE_Final_VR, ITE_Final_AR and ITE_Final_Desktop
    public static class GroupProjectSetup
    {
        // The scene being built or checked
        static IteSceneVariant building = IteScenes.VR;
        static string ScenePath => building.ScenePath;
        const string SourceScene = "Assets/Scenes/SampleScene.unity";
        const string MaterialFolder = "Assets/GroupProject/Materials";
        const string MaterialPath = MaterialFolder + "/Skeleton.mat";
        const string EnvMaterialFolder = MaterialFolder + "/Environment";
        const string EnvironmentFolder = "Assets/Environment/Unfinished Building";
        const string XFactoryFolder = "Assets/ThirdParty/XFactory";
        const string StarterAssets = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets";
        const string RigPrefab = StarterAssets + "/Prefabs/XR Origin (XR Rig).prefab";
        const string InputActions = StarterAssets + "/XRI Default Input Actions.inputactions";
        const string FontFolder = "Assets/GroupProject/Fonts";
        const string FontPath = FontFolder + "/Inter SDF.asset";
        const string InterTtf = "Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular.ttf";
        const string InterStatic = "Assets/VRTemplateAssets/Fonts/Inter/Inter-Regular SDF.asset";
        const string RoundSprite = "Assets/Samples/XR Interaction Toolkit/3.5.1/Spatial Keyboard/Sprites/Round Radius 42.png";
        const string LightingSettingsPath = EnvMaterialFolder + "/Room Lighting.lighting";
        const string PolyHavenFolder = "Assets/ThirdParty/PolyHaven";
        const string ReducedFolder = "Assets/ThirdParty/UnfinishedBuilding/Reduced";
        const string WorkerFolder = "Assets/ThirdParty/SafeJoints/Worker";
        const string WorkerModel = WorkerFolder + "/Worker_Clean.fbx";
        const float WallThickness = 0.2f;

        // Colour tokens of the UI design
        static class Tok
        {
            public const string HiVis = "#F2C230", HiVisMuted = "#C8AD56", TapeWhite = "#EEF1F4", SignFace = "#121921",
                SignText = "#E5ECF2", Muted = "#9AA9BA", Backdrop = "#0B1016", Surface = "#121921", Surface3 = "#212C38",
                WallPaint = "#5A5650", Sun = "#FFE6C7", Lamp = "#FFF1E0";
        }

        const float AmbientLift = 2.0f;
        const float LampIntensity = 6.0f, LampRange = 8f;
        const float GrazerIntensity = 2.0f, EndWallGrazerIntensity = 2.8f, GrazerAngle = 100f, GrazerInner = 50f, GrazerOut = 0.35f, GrazerAim = 1.0f;
        static readonly float[] GrazerZ = { -2.15f, 4.15f };
        static readonly float[] GrazerX = { -3.15f, 3.15f };
        const string BackdropAlbedo = "#8C867E", BackdropJointAlbedo = "#4F4B46";

        public static void BatchSetup()
        {
            ConfigureOpenXr();
            IteScenes.BuildAll();
            building = IteScenes.VR;
            RenderScenePreview();
        }

        public static void BatchInspect()
        {
            DumpScene();
            RenderEnvironmentSheet();
        }

        [MenuItem("ITE/Setup/Configure OpenXR for Vive")]
        public static void ConfigureOpenXr()
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
            var vive = settings != null ? settings.GetFeature<HTCViveControllerProfile>() : null;
            if (vive != null && !vive.enabled)
            {
                vive.enabled = true;
                EditorUtility.SetDirty(vive);
            }
            var handFeatures = new List<string>();
            if (settings != null)
                foreach (var feature in settings.GetFeatures())
                {
                    string n = feature.GetType().Name;
                    if ((n == "HandTracking" || n == "MetaHandTrackingAim") && feature.enabled)
                    {
                        feature.enabled = false;
                        EditorUtility.SetDirty(feature);
                        handFeatures.Add(n);
                    }
                }
            if (settings != null)
            {
                settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                EditorUtility.SetDirty(settings);
            }
            ConfigureQuality();
            AssetDatabase.SaveAssets();
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            string loaders = general != null && general.Manager != null ? string.Join(", ", general.Manager.activeLoaders.Select(l => l.name)) : "none";
            Debug.Log($"[XRE] Standalone OpenXR: HTC Vive Controller Profile enabled = {vive != null && vive.enabled}. " +
                      $"Hand tracking features switched off: {(handFeatures.Count > 0 ? string.Join(", ", handFeatures) : "none were on")}. " +
                      $"Loaders: {loaders}. Initialize XR on startup: {general != null && general.InitManagerOnStart}.");
        }

        const int QualityLevel = 5;
        const string QualityPipeline = "Assets/Settings/Project Configuration/Quality URP Config.asset";
        const float ShadowDistance = 12f;

        static void ConfigureQuality()
        {
            var quality = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").FirstOrDefault();
            if (quality != null)
            {
                var qs = new SerializedObject(quality);
                qs.FindProperty("m_CurrentQuality").intValue = QualityLevel;
                qs.ApplyModifiedPropertiesWithoutUndo();
            }
            QualitySettings.SetQualityLevel(QualityLevel, true);
            var pipeline = AssetDatabase.LoadMainAssetAtPath(QualityPipeline);
            if (pipeline != null)
            {
                var ps = new SerializedObject(pipeline);
                SetNumber(ps, "m_ShadowDistance", ShadowDistance);
                SetNumber(ps, "m_ShadowCascadeCount", 2);
                SetNumber(ps, "m_ReflectionProbeBoxProjection", 1);
                ps.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pipeline);
            }
            Debug.Log($"[XRE] Quality level {QualitySettings.names[QualitySettings.GetQualityLevel()]}, shadow distance {ShadowDistance} m, box-projected reflections.");
        }

        static void SetNumber(SerializedObject so, string name, float value)
        {
            var p = so.FindProperty(name);
            if (p == null) return;
            switch (p.propertyType)
            {
                case SerializedPropertyType.Boolean: p.boolValue = value != 0f; break;
                case SerializedPropertyType.Integer: p.intValue = Mathf.RoundToInt(value); break;
                case SerializedPropertyType.Float: p.floatValue = value; break;
            }
        }

        [MenuItem("ITE/Play Mode/Use Headset")]
        public static void UseHeadset() => SetInitXr(true);

        [MenuItem("ITE/Play Mode/Desktop Window")]
        public static void UseDesktop() => SetInitXr(false);

        static void SetInitXr(bool on)
        {
            var general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (general == null) return;
            general.InitManagerOnStart = on;
            EditorUtility.SetDirty(general);
            AssetDatabase.SaveAssets();
            Debug.Log("[XRE] Initialize XR on startup (Standalone): " + on);
        }

        // The shared build of every ITE scene
        public static void BuildScene(IteSceneVariant variant)
        {
            building = variant;
            Directory.CreateDirectory("Assets/GroupProject/Scenes");
            Directory.CreateDirectory(MaterialFolder + "/Room");
            Directory.CreateDirectory(EnvMaterialFolder);
            AssetDatabase.Refresh();
            ConfigureQuality();
            PrepareSurfaceTextures();
            PrepareXFactory();
            PrepareReducedTextures();
            TMP_FontAsset font = InterFont();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lighting = new GameObject("Lighting").transform;
            BuildLighting(lighting);
            var room = new GameObject("Training Room").transform;
            BuildShell(room);
            MarkerRefs marker = BuildWorkCell(room, font);
            BuildStaging(room, marker);
            BuildSigns(room, font);
            PlaceProps(Group(room, "Props"));
            BuildRack(room);
            BuildProbes(lighting);
            var (leftModel, rightModel, trackingSpace) = BuildRig();
            Transform realRoom = BuildRealRoom(trackingSpace);

            var root = new GameObject("GroupProject");
            Material mat = SkeletonMaterial();
            GameObject worker = PrepareWorker();
            var learner = Skeleton(root.transform, "Learner", L.MirrorFigure, SkeletonView.SourceKind.Kinect, true, mat, "You", worker, false, font);
            var ghost = Skeleton(root.transform, "Ghost", L.MirrorFigure, SkeletonView.SourceKind.Demo, true, mat, "", worker, true, font);
            ghost.gameObject.SetActive(false);
            var demo = Skeleton(root.transform, "Demonstrator", L.Demonstrator, SkeletonView.SourceKind.Demo, false, mat, "Demonstration", worker, false, font);
            BuildDemoBox(demo);
            demo.gameObject.SetActive(false);
            var keyboard = BuildKeyboard(root.transform, L.KeyboardCentre);
            var monitor = BuildMonitor(root.transform, L.MonitorCentre, learner, demo);
            BuildBox(root.transform);
            new GameObject("Narrator", typeof(AudioSource), typeof(Narrator)).transform.SetParent(root.transform, false);

            var editor = root.AddComponent<TutorialEditor>();
            var flow = root.AddComponent<TrainingFlowManager>();
            var aligner = root.AddComponent<RoomAligner>();
            Set(flow, "learner", learner);
            Set(flow, "demonstrator", demo);
            Set(flow, "ghost", ghost);
            Set(flow, "editor", editor);
            Set(flow, "monitor", monitor);
            Set(editor, "learner", learner);
            Set(editor, "demonstrator", demo);
            Set(editor, "flow", flow);
            Set(aligner, "learner", learner);
            Set(aligner, "standMark", marker.Stand);
            Set(aligner, "kinectSpot", marker.Spot);
            Set(aligner, "leftController", leftModel);
            Set(aligner, "rightController", rightModel);
            Set(aligner, "flow", flow);
            var tablet = BuildTablet(root.transform, L.TabletCentre, flow, aligner, keyboard);
            var handsFree = root.AddComponent<HandsFreeRecording>();
            Set(handsFree, "editor", editor);
            Set(handsFree, "learner", learner);
            Set(handsFree, "tablet", tablet);
            Set(marker.Glow, "flow", flow);
            var cameraStands = realRoom.GetComponentInChildren<CameraStands>(true);
            Set(cameraStands, "tablet", tablet);
            Set(cameraStands, "aligner", aligner);
            root.AddComponent<DesktopView>();
            root.AddComponent<CameraFusion>();
            FigurePlatforms.Build(root.transform, learner, ghost, demo, mat);
            var objects = root.AddComponent<TrainingObjects>();
            Set(objects, "flow", flow);
            Set(objects, "aligner", aligner);
            Set(objects, "trackingSpace", trackingSpace);
            var info = root.AddComponent<IteScene>();
            var infoSo = new SerializedObject(info);
            infoSo.FindProperty("kind").enumValueIndex = (int)variant.Kind;
            infoSo.ApplyModifiedPropertiesWithoutUndo();

            var origin = Object.FindFirstObjectByType<XROrigin>();
            variant.Build(new IteBuildContext
            {
                Root = root.transform, Room = room, Lighting = lighting, TrackingSpace = trackingSpace,
                Rig = origin != null ? origin.transform : null, Camera = origin != null ? origin.Camera : Camera.main,
                LeftController = leftModel, RightController = rightModel, Flow = flow, Tablet = tablet, Aligner = aligner,
                Editor = editor, Learner = learner, Ghost = ghost, Demonstrator = demo, Monitor = monitor, Keyboard = keyboard,
                Scene = info, Font = font,
            });

            EditorSceneManager.SaveScene(scene, ScenePath);
            IteScenes.RegisterInBuildSettings();
            AssetDatabase.SaveAssets();
            if (variant.Bake && BakeWanted()) BakeRoomLighting();
            Debug.Log($"[XRE] Built {ScenePath} ({variant.Kind}): loading bay of {L.RoomRight - L.RoomLeft:0.0} by {L.RoomFront - L.RoomBack:0.0} m round the real walkable area, " +
                      "work cell with the STAND and BOX marks, stage, Kinect, real boundary and tripods in tracking space, teleport, Vive controllers.");
        }

        static void BuildLighting(Transform lighting)
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#8796AA") * AmbientLift;
            RenderSettings.ambientEquatorColor = Hex("#5F656E") * AmbientLift;
            RenderSettings.ambientGroundColor = Hex("#34312E") * AmbientLift;
            RenderSettings.reflectionIntensity = 0.8f;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(lighting, false);
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.color = Hex("#FFE6C7");
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.transform.rotation = Quaternion.Euler(L.SunAngles);
            RenderSettings.sun = sun;

            Material housing = EnvMat("Env Lamp Housing", "#D9DDE2", 0.45f, 0.1f);
            Material diffuser = EnvMat("Env Lamp Diffuser", "#FFFFFF", 0.3f, 0f, Hex("#FFF1E0") * 1.5f);
            Material rod = EnvMat("Env Dark Metal", "#2C3036", 0.5f, 0.6f);
            Mesh rodMesh = RoomMeshes.Cylinder(0.004f, 1f, 8);
            foreach (Vector2 at in L.Lamps)
            {
                var lamp = Group(lighting, $"Lamp {at.x:+0.00;-0.00} {at.y:0.00}");
                lamp.localPosition = new Vector3(at.x, L.LampHeight, at.y);
                Box(lamp, "Lamp Housing", new Vector3(0f, 0.025f, 0f), new Vector3(L.LampLength, 0.05f, L.LampWidth), housing, false);
                var glow = Box(lamp, "Lamp Diffuser", new Vector3(0f, -0.002f, 0f), new Vector3(L.LampLength - 0.04f, 0.006f, L.LampWidth - 0.025f), diffuser, false);
                glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                foreach (float x in new[] { -L.LampRodOffset, L.LampRodOffset })
                {
                    var r = MeshObj(lamp, "Lamp Rod", rodMesh, rod, Vector3.zero, Quaternion.identity);
                    RoomMeshes.Span(r.transform, new Vector3(x, 0.05f, 0f), new Vector3(x, L.RoomHeight - L.LampHeight, 0f));
                }
                var spot = new GameObject("Lamp Light").AddComponent<Light>();
                spot.transform.SetParent(lamp, false);
                spot.transform.localPosition = new Vector3(0f, -0.03f, 0f);
                spot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                spot.type = LightType.Spot;
                spot.spotAngle = 150f;
                spot.innerSpotAngle = 70f;
                spot.range = LampRange;
                spot.intensity = LampIntensity;
                spot.color = Hex(Tok.Lamp);
                spot.shadows = LightShadows.None;
                spot.lightmapBakeType = LightmapBakeType.Mixed;
            }
            BuildWallGrazers(lighting);
        }

        static void BuildWallGrazers(Transform lighting)
        {
            var spots = new List<(string name, Vector3 at, Vector3 aim, Vector3 up)>();
            foreach (float z in GrazerZ)
                foreach (float wall in new[] { L.RoomLeft, L.RoomRight })
                    spots.Add((wall < 0f ? "Wall Grazer Left" : "Wall Grazer Right",
                        new Vector3(wall + (wall < 0f ? 1f : -1f) * GrazerOut, L.RoomHeight - 0.25f, z), new Vector3(wall, GrazerAim, z), Vector3.forward));
            foreach (float x in GrazerX)
                foreach (float wall in new[] { L.RoomBack, L.RoomFront })
                    spots.Add((wall < 0f ? "Wall Grazer Back" : "Wall Grazer Front",
                        new Vector3(x, L.RoomHeight - 0.25f, wall + (wall < 0f ? 1f : -1f) * GrazerOut), new Vector3(x, GrazerAim, wall), Vector3.right));
            foreach (var (name, at, aim, up) in spots)
            {
                var grazer = new GameObject(name).AddComponent<Light>();
                grazer.transform.SetParent(lighting, false);
                grazer.transform.SetPositionAndRotation(at, Quaternion.LookRotation(aim - at, up));
                grazer.type = LightType.Spot;
                grazer.spotAngle = GrazerAngle;
                grazer.innerSpotAngle = GrazerInner;
                grazer.range = 6f;
                grazer.intensity = name.EndsWith("Front") || name.EndsWith("Back") ? EndWallGrazerIntensity : GrazerIntensity;
                grazer.color = Hex(Tok.Lamp);
                grazer.shadows = LightShadows.None;
                grazer.lightmapBakeType = LightmapBakeType.Baked;
            }
        }

        static void BuildProbes(Transform lighting)
        {
            var probes = new GameObject("Light Probes").AddComponent<LightProbeGroup>();
            probes.transform.SetParent(lighting, false);
            var points = new List<Vector3>();
            const int nx = 8, nz = 9;
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    float x = Mathf.Lerp(L.RoomLeft + 0.3f, L.RoomRight - 0.3f, i / (nx - 1f));
                    float z = Mathf.Lerp(L.RoomBack + 0.3f, L.RoomFront - 0.3f, k / (nz - 1f));
                    foreach (float y in new[] { 0.15f, 0.9f, 1.7f, 2.6f }) points.Add(new Vector3(x, y, z));
                }
            probes.probePositions = points.ToArray();

            var reflection = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
            reflection.transform.SetParent(lighting, false);
            reflection.transform.position = new Vector3((L.RoomLeft + L.RoomRight) / 2f, 1.5f, (L.RoomBack + L.RoomFront) / 2f);
            reflection.size = new Vector3(L.RoomRight - L.RoomLeft, L.RoomHeight, L.RoomFront - L.RoomBack);
            reflection.center = new Vector3(0f, L.RoomHeight / 2f - 1.5f, 0f);
            reflection.boxProjection = true;
            reflection.mode = ReflectionProbeMode.Realtime;
            reflection.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            reflection.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            reflection.resolution = 128;
            reflection.hdr = false;
        }

        static bool BakeWanted() =>
            Environment.GetEnvironmentVariable("XRE_NO_BAKE") != "1" && !Environment.GetCommandLineArgs().Contains("-xreNoBake");

        // Bakes the indirect light of the sun and the lamps into lightmaps and the light probes
        [MenuItem("ITE/Bake Room Lighting")]
        public static void BakeRoomLighting()
        {
            var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (active.path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Lightmapping.lightingSettings = RoomLightingSettings();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool ok;
            try { ok = Lightmapping.Bake(); }
            catch (Exception e)
            {
                ok = false;
                Debug.LogWarning("[XRE] Lighting bake failed: " + e.Message);
            }
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log(ok ? $"[XRE] Room lighting baked in {clock.Elapsed.TotalSeconds:0} s."
                         : "[XRE] Room lighting not baked; the room keeps its real-time light.");
        }

        static LightingSettings RoomLightingSettings()
        {
            var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            bool created = s == null;
            if (created) s = new LightingSettings { name = "Room Lighting" };
            s.bakedGI = true;
            s.realtimeGI = false;
            s.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            s.mixedBakeMode = MixedLightingMode.IndirectOnly;
            s.lightmapResolution = 10f;
            s.lightmapPadding = 2;
            s.lightmapMaxSize = 1024;
            s.directSampleCount = 32;
            s.indirectSampleCount = 256;
            s.environmentSampleCount = 128;
            s.maxBounces = 2;
            s.ao = true;
            s.aoMaxDistance = 0.6f;
            s.aoExponentIndirect = 1f;
            s.aoExponentDirect = 0f;
            s.directionalityMode = LightmapsMode.NonDirectional;
            s.lightmapCompression = LightmapCompression.NormalQuality;
            if (created) AssetDatabase.CreateAsset(s, LightingSettingsPath);
            else EditorUtility.SetDirty(s);
            return s;
        }

        static void BuildShell(Transform parent)
        {
            var room = Group(parent, "Shell");
            float left = L.RoomLeft, right = L.RoomRight, back = L.RoomBack, front = L.RoomFront, height = L.RoomHeight, t = WallThickness;
            float cx = (left + right) / 2f, cz = (back + front) / 2f, w = right - left, d = front - back;
            var floor = Box(room, "Floor", new Vector3(cx, -0.05f, cz), new Vector3(w + 2 * t, 0.1f, d + 2 * t),
                Surface("concrete_floor_worn_001", w + 2 * t, d + 2 * t), true);
            StaticGI(floor);
            floor.AddComponent<TeleportationArea>().interactionLayers = InteractionLayerMask.GetMask("Teleport");

            Rect sky = L.Skylight;
            Ceiling(room, "Ceiling Back", left, back, right, sky.yMin);
            Ceiling(room, "Ceiling Front", left, sky.yMax, right, front);
            Ceiling(room, "Ceiling Left", left, sky.yMin, sky.xMin, sky.yMax);
            Ceiling(room, "Ceiling Right", sky.xMax, sky.yMin, right, sky.yMax);
            Material reveal = Surface("concrete_wall_008", sky.width, 0.2f, 0.9f);
            Panel(room, "Ceiling Reveal Back", new Vector3(sky.center.x, height + 0.1f, sky.yMin), new Vector2(sky.width, 0.2f), Vector3.forward, reveal);
            Panel(room, "Ceiling Reveal Front", new Vector3(sky.center.x, height + 0.1f, sky.yMax), new Vector2(sky.width, 0.2f), Vector3.back, reveal);
            Panel(room, "Ceiling Reveal Left", new Vector3(sky.xMin, height + 0.1f, sky.center.y), new Vector2(sky.height, 0.2f), Vector3.right, reveal);
            Panel(room, "Ceiling Reveal Right", new Vector3(sky.xMax, height + 0.1f, sky.center.y), new Vector2(sky.height, 0.2f), Vector3.left, reveal);

            Material wallFrontBack = Surface("concrete_wall_008", w, height);
            Material wallSides = Surface("concrete_wall_008", d, height);
            Panel(room, "Wall Back", new Vector3(cx, height / 2f, back), new Vector2(w, height), Vector3.forward, wallFrontBack);
            Panel(room, "Wall Front", new Vector3(cx, height / 2f, front), new Vector2(w, height), Vector3.back, wallFrontBack);
            Panel(room, "Wall Left", new Vector3(left, height / 2f, cz), new Vector2(d, height), Vector3.right, wallSides);
            Panel(room, "Wall Right", new Vector3(right, height / 2f, cz), new Vector2(d, height), Vector3.left, wallSides);
            WallCollider(room, "Wall Back Collider", new Vector3(cx, height / 2f, back - t / 2f), new Vector3(w + 2 * t, height, t));
            WallCollider(room, "Wall Front Collider", new Vector3(cx, height / 2f, front + t / 2f), new Vector3(w + 2 * t, height, t));
            WallCollider(room, "Wall Left Collider", new Vector3(left - t / 2f, height / 2f, cz), new Vector3(t, height, d));
            WallCollider(room, "Wall Right Collider", new Vector3(right + t / 2f, height / 2f, cz), new Vector3(t, height, d));

            // A painted band on the lower walls and a dark skirting give the walls a base
            WallBand(room, "Wall Paint", 1.1f, 0.012f, Surface("concrete_wall_008", w, 1.1f, 0.62f), Surface("concrete_wall_008", d, 1.1f, 0.62f));
            Material skirting = EnvMat("Env Skirting", "#2A2F35", 0.3f);
            WallBand(room, "Skirting", 0.1f, 0.02f, skirting, skirting);

            float size = L.ColumnSize;
            Material column = Surface("rough_concrete", size, height, 0.85f);
            foreach (Vector2 c in L.Columns)
                StaticGI(Box(room, $"Column {c.x:+0.0;-0.0} {c.y:0.0}", new Vector3(c.x, height / 2f, c.y), new Vector3(size, height, size), column, true));

            BuildSkylight(room, sky);
            BuildBackdrop(room);
            BuildRollerDoor(room);
        }

        static void Ceiling(Transform room, string name, float x0, float z0, float x1, float z1)
        {
            if (x1 - x0 < 0.01f || z1 - z0 < 0.01f) return;
            Panel(room, name, new Vector3((x0 + x1) / 2f, L.RoomHeight, (z0 + z1) / 2f), new Vector2(x1 - x0, z1 - z0), Vector3.down,
                Surface("concrete_wall_008", x1 - x0, z1 - z0, 0.75f));
        }

        // A band along the foot of all four walls, a little in front of them
        static void WallBand(Transform room, string name, float height, float thick, Material frontBack, Material sides)
        {
            float left = L.RoomLeft, right = L.RoomRight, back = L.RoomBack, front = L.RoomFront;
            float cx = (left + right) / 2f, cz = (back + front) / 2f, w = right - left, d = front - back;
            Panel(room, name + " Back", new Vector3(cx, height / 2f, back + thick), new Vector2(w, height), Vector3.forward, frontBack);
            Panel(room, name + " Front", new Vector3(cx, height / 2f, front - thick), new Vector2(w, height), Vector3.back, frontBack);
            Panel(room, name + " Left", new Vector3(left + thick, height / 2f, cz), new Vector2(d, height), Vector3.right, sides);
            Panel(room, name + " Right", new Vector3(right - thick, height / 2f, cz), new Vector2(d, height), Vector3.left, sides);
        }

        static GameObject Panel(Transform parent, string name, Vector3 centre, Vector2 size, Vector3 normal, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localRotation = Quaternion.LookRotation(-normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.TwoSided;
            return StaticGI(go);
        }

        static void WallCollider(Transform parent, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name, typeof(BoxCollider));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.GetComponent<BoxCollider>().size = size;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }

        static void BuildSkylight(Transform room, Rect sky)
        {
            var g = Group(room, "Skylight");
            Material frame = EnvMat("Env Skylight Frame", "#3A4048", 0.5f, 0.5f);
            Material glass = EnvMat("Env Skylight Glass", "#FFFFFF", 0.6f, 0f, Hex("#F4F1EA") * 1.1f);
            float y = L.SkylightPaneHeight;
            var pane = Box(g, "Skylight Glass", new Vector3(sky.center.x, y, sky.center.y), new Vector3(sky.width, 0.01f, sky.height), glass, false);
            pane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            foreach (float x in MullionLines(sky.xMin, sky.xMax))
                Box(g, "Skylight Mullion", new Vector3(x, y - 0.04f, sky.center.y), new Vector3(0.05f, 0.08f, sky.height), frame, false);
            foreach (float z in MullionLines(sky.yMin, sky.yMax))
                Box(g, "Skylight Mullion", new Vector3(sky.center.x, y - 0.04f, z), new Vector3(sky.width, 0.08f, 0.05f), frame, false);
        }

        // Where the skylight's mullions run across one side of it, from `from` to `to`
        static List<float> MullionLines(float from, float to)
        {
            var lines = new List<float> { from };
            for (float v = Mathf.Ceil((from + 0.1f) / L.RailPitch) * L.RailPitch; v < to - 0.1f; v += L.RailPitch) lines.Add(v);
            lines.Add(to);
            return lines;
        }

        // The backdrop behind the figures is a freestanding set piece on the stage
        static void BuildBackdrop(Transform room)
        {
            Vector3 b = L.Backdrop;
            float cx = (b.x + b.y) / 2f, w = b.y - b.x, h = b.z, face = L.BackdropZ;
            var g = Group(room, "Backdrop");
            const float board = 0.012f, carcass = 0.045f;
            float back = face + L.BackdropJointDepth;
            Material joint = EnvMat("Env Backdrop Joint", BackdropJointAlbedo, 0.12f);
            StaticGI(Box(g, "Backdrop Backing", new Vector3(cx, h / 2f, back + carcass / 2f), new Vector3(w - 0.004f, h, carcass), joint, false));
            var edges = new List<float> { b.x };
            foreach (float x in L.BackdropJoints()) { edges.Add(x - L.BackdropJointWidth / 2f); edges.Add(x + L.BackdropJointWidth / 2f); }
            edges.Add(b.y);
            Material paint = PaintedWall(L.BackdropJointPitch, h);
            for (int i = 0; i + 1 < edges.Count; i += 2)
                StaticGI(Box(g, "Backdrop Board", new Vector3((edges[i] + edges[i + 1]) / 2f, h / 2f, face + board / 2f),
                    new Vector3(edges[i + 1] - edges[i], h, board), paint, false));
            float cap = L.BackdropCapHeight, capFront = face - 0.06f, capBack = back + carcass + 0.01f;
            StaticGI(Box(g, "Backdrop Cap", new Vector3(cx, h + cap / 2f, (capFront + capBack) / 2f), new Vector3(w + 0.04f, cap, capBack - capFront),
                EnvMat("Env Backdrop Cap", "#3A4048", 0.55f, 0.1f), false));
            var line = Box(g, "Backdrop Light Line", new Vector3(cx, h - 0.004f, face - 0.036f), new Vector3(w, 0.008f, 0.025f),
                EnvMat("Env Light Line", "#FFFFFF", 0.3f, 0f, Hex(Tok.Sun) * 1.4f), false);
            line.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box(g, "Backdrop Skirting", new Vector3(cx, 0.05f, face - 0.008f), new Vector3(w, 0.1f, 0.02f), EnvMat("Env Skirting", "#2A2F35", 0.3f), false);

            Material metal = EnvMat("Env Dark Metal", "#2C3036", 0.5f, 0.6f);
            float floor = L.StageThickness, footFront = back + carcass, footBack = face + L.BackdropDepth;
            Mesh braceMesh = RoomMeshes.Cylinder(0.012f, 1f, 12);
            foreach (float x in new[] { b.x + 0.15f, cx, b.y - 0.15f })
            {
                StaticGI(Box(g, "Backdrop Foot", new Vector3(x, floor + 0.015f, (footFront + footBack) / 2f), new Vector3(0.06f, 0.03f, footBack - footFront), metal, false));
                var brace = MeshObj(g, "Backdrop Brace", braceMesh, metal, Vector3.zero, Quaternion.identity);
                RoomMeshes.Span(brace.transform, new Vector3(x, floor + 0.03f, footBack - 0.02f), new Vector3(x, 1.10f, footFront + 0.012f));
                Static(brace);
            }

            Mesh headMesh = RoomMeshes.Cylinder(0.045f, 0.13f, 20), rodMesh = RoomMeshes.Cylinder(0.006f, 1f, 8);
            int n = 0;
            foreach (var (at, aim) in L.Washes())
            {
                var wash = Group(g, $"Wash {++n}");
                wash.localPosition = at;
                Vector3 dir = (aim - at).normalized;
                Static(MeshObj(wash, "Lamp Wash Head", headMesh, metal, Vector3.zero, Quaternion.FromToRotation(Vector3.up, dir)));
                var rod = MeshObj(wash, "Lamp Wash Rod", rodMesh, metal, Vector3.zero, Quaternion.identity);
                RoomMeshes.Span(rod.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0f, L.RoomHeight - at.y, 0f));
                Static(rod);
                var light = new GameObject("Wash Light").AddComponent<Light>();
                light.transform.SetParent(wash, false);
                light.transform.localPosition = dir * 0.08f;
                light.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
                light.type = LightType.Spot;
                light.spotAngle = L.WashAngle;
                light.innerSpotAngle = L.WashInner;
                light.range = 4.5f;
                light.intensity = L.WashIntensity;
                light.color = Hex(Tok.Sun);
                light.shadows = LightShadows.None;
                light.lightmapBakeType = LightmapBakeType.Baked;
            }
        }

        // The backdrop's paint
        static Material PaintedWall(float u, float v)
        {
            Material m = EnvMat("Env Backdrop", BackdropAlbedo, 0.12f);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PolyHavenFolder}/concrete_wall_008/concrete_wall_008_nor_gl_2k.jpg");
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 0.35f);
                m.EnableKeyword("_NORMALMAP");
                m.SetTextureScale("_BaseMap", new Vector2(u / 2f, v / 2f));
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // A closed roller door in the front wall
        static void BuildRollerDoor(Transform room)
        {
            Vector3 door = L.RollerDoor;
            float width = door.y - door.x, height = door.z;
            var g = Group(room, "Roller Door");
            g.localPosition = new Vector3((door.x + door.y) / 2f, 0f, L.RoomFront);
            g.localRotation = Quaternion.identity;
            Material metal = EnvMat("Env Door Metal", "#8E979F", 0.45f, 0.35f);
            Material dark = EnvMat("Env Dark Metal", "#2C3036", 0.5f, 0.6f);
            var curtain = MeshObj(g, "Door Curtain", RoomMeshes.Ribbed(width, height, 0.09f, 0.012f), metal, new Vector3(0f, 0f, -0.035f), Quaternion.identity);
            GameObjectUtility.SetStaticEditorFlags(curtain, StaticEditorFlags.BatchingStatic);
            Box(g, "Door Guide Left", new Vector3(-width / 2f - 0.04f, height / 2f, -0.05f), new Vector3(0.08f, height, 0.1f), dark, false);
            Box(g, "Door Guide Right", new Vector3(width / 2f + 0.04f, height / 2f, -0.05f), new Vector3(0.08f, height, 0.1f), dark, false);
            Box(g, "Door Housing", new Vector3(0f, height + 0.14f, -0.15f), new Vector3(width + 0.16f, 0.28f, 0.3f), metal, false);
            Box(g, "Door Bottom Rail", new Vector3(0f, 0.025f, -0.05f), new Vector3(width, 0.05f, 0.06f), dark, false);
        }

        sealed class MarkerRefs
        {
            public Transform Stand, Spot;
            public StandMarkGlow Glow;
        }

        // The work cell holds only the STAND mark, the BOX mark and the box
        static MarkerRefs BuildWorkCell(Transform parent, TMP_FontAsset font)
        {
            var cell = Group(parent, "Work Cell");
            Material white = EnvMat("Env Tape White", Tok.TapeWhite, 0.2f);
            Rect s = L.StandMark;
            var centre = new Vector3(s.center.x, 0f, s.center.y);

            var standPoint = Group(cell, "Stand Point");
            standPoint.localRotation = Quaternion.LookRotation(new Vector3(L.KinectSpot.x, 0f, L.KinectSpot.z).normalized, Vector3.up);

            var mark = Group(cell, "Stand Mark");
            MeshObj(mark, "Outline", RoomMeshes.RoundedRectBand(s.width / 2f, s.height / 2f, 0.05f, new[] { -0.04f, 0f }, null, 0.004f),
                white, centre, Quaternion.identity);
            foreach (bool leftFoot in new[] { true, false })
                MeshObj(mark, leftFoot ? "Footprint Left" : "Footprint Right",
                    RoomMeshes.RingBand(RoomMeshes.Footprint(0.20f, 0.085f, leftFoot, 0.011f), RoomMeshes.Footprint(0.20f, 0.085f, leftFoot), 0.0045f), white,
                    new Vector3(leftFoot ? -0.085f : 0.085f, 0f, s.yMin + 0.03f), Quaternion.identity);
            var glowGo = MeshObj(mark, "Glow", RoomMeshes.RoundedRectBand(s.width / 2f, s.height / 2f, 0.05f,
                new[] { 0.004f, 0.03f, 0.075f, 0.16f }, new[] { 0f, 0.85f, 0.35f, 0f }, 0.006f), GlowMaterial(), centre, Quaternion.identity);
            var glowRenderer = glowGo.GetComponent<Renderer>();
            glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            glowRenderer.enabled = false;
            var glow = glowGo.AddComponent<StandMarkGlow>();
            Set(glow, "glow", glowRenderer);
            // The word sits between the toes and the front tape
            FloorText(cell, "Stand Label", "STAND", new Vector3(0f, 0f, s.yMax - 0.078f), 70f, font, Tok.TapeWhite, new Vector2(400f, 80f));

            var anchorBox = Box(cell, "Stand Teleport Anchor", new Vector3(centre.x, 0.01f, centre.z), new Vector3(s.width, 0.02f, s.height), white, true);
            anchorBox.GetComponent<Renderer>().enabled = false;
            var anchor = anchorBox.AddComponent<TeleportationAnchor>();
            anchor.teleportAnchorTransform = standPoint;
            anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
            anchor.interactionLayers = InteractionLayerMask.GetMask("Teleport");

            Vector3 b = L.BoxCentre, size = L.BoxSize;
            MeshObj(cell, "Box Mark", RoomMeshes.RoundedRectBand(size.x / 2f, size.z / 2f, 0.015f, new[] { 0f, 0.04f }, null, 0.004f),
                white, new Vector3(b.x, 0f, b.z), Quaternion.identity);
            FloorText(cell, "Box Label", "BOX", new Vector3(b.x, 0f, b.z), 110f, font, Tok.TapeWhite, new Vector2(400f, 150f));
            return new MarkerRefs { Stand = standPoint, Glow = glow };
        }

        static void BuildStaging(Transform parent, MarkerRefs refs)
        {
            var staging = Group(parent, "Staging");
            Color white = Hex(Tok.TapeWhite);
            Material zoneTape = SeeThroughEnvMat("Env Tape White Zone", new Color(white.r, white.g, white.b, 0.7f), false);
            Rect st = L.Stage;
            float mat = L.StageThickness;
            StaticGI(Box(staging, "Stage Mat", new Vector3(st.center.x, mat / 2f, st.center.y), new Vector3(st.width, mat, st.height),
                EnvMat("Env Stage Mat", "#2B3139", 0.15f), false));
            Static(MeshObj(staging, "Stage Corners", RoomMeshes.CornerBrackets(RectCorners(st), 0.05f, 0.30f, 0.004f), zoneTape, Vector3.zero, Quaternion.identity));
            Static(MeshObj(staging, "Materials Zone Tape", RoomMeshes.PolygonBand(RectCorners(L.MaterialsZone), -0.05f, 0f, 0.003f), zoneTape, Vector3.zero, Quaternion.identity));
            KinectMarker(staging, refs);
        }

        static List<Vector3> RectCorners(Rect r) => new List<Vector3>
        {
            new Vector3(r.xMax, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMax), new Vector3(r.xMin, 0f, r.yMax), new Vector3(r.xMin, 0f, r.yMin),
        };

        // The layout's Kinect spot
        static void KinectMarker(Transform parent, MarkerRefs refs)
        {
            var g = Group(parent, "Kinect Spot");
            g.localPosition = L.KinectSpot;
            g.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            refs.Spot = g;
        }

        // The real Kinect v2 in the real layer
        static void KinectTwinModel(Transform realRoom, Material dim)
        {
            var g = Group(realRoom, "Kinect Marker");
            Material metal = EnvMat("Env Tripod Metal", "#2C2F33", 0.5f, 0.6f);
            Material body = EnvMat("Env Kinect Body", "#141517", 0.55f);
            Material face = EnvMat("Env Kinect Face", "#050506", 0.92f);
            Material rubber = EnvMat("Env Rubber", "#1A1C1F", 0.2f);
            Vector3 at = RealRoom.KinectTracking;
            float h = at.y - 0.04f;
            var pole = MeshObj(g, "Stand", RoomMeshes.Cylinder(0.013f, 1f, 16), metal, new Vector3(at.x, h / 2f, at.z), Quaternion.identity);
            pole.transform.localScale = new Vector3(1f, h, 1f);

            var feet = Group(g, "Stand Feet");
            Set(feet.gameObject.AddComponent<FollowPoleFoot>(), "pole", pole.transform);
            MeshObj(feet, "Collar", RoomMeshes.Cylinder(0.022f, 0.05f, 16), metal, new Vector3(0f, 0.2f, 0f), Quaternion.identity);
            Mesh leg = RoomMeshes.Cylinder(0.007f, 1f, 8), pad = RoomMeshes.Cylinder(0.015f, 0.012f, 12);
            for (int i = 0; i < 3; i++)
            {
                float a = (90f + 120f * i) * Mathf.Deg2Rad;
                var foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.24f;
                var l = MeshObj(feet, "Leg", leg, metal, Vector3.zero, Quaternion.identity);
                RoomMeshes.Span(l.transform, new Vector3(0f, 0.19f, 0f) + foot.normalized * 0.018f, foot + Vector3.up * 0.01f);
                MeshObj(feet, "Foot", pad, rubber, foot + Vector3.up * 0.006f, Quaternion.identity);
            }

            var sensor = Group(g, "Sensor");
            sensor.localPosition = at;
            Vector3 look = RealRoom.StandInTracking - at;
            look.y = 0f;
            sensor.localRotation = Quaternion.LookRotation(look.sqrMagnitude > 1e-6f ? look.normalized : Vector3.forward, Vector3.up) * Quaternion.Euler(RealRoom.KinectTiltDegrees, 0f, 0f);
            MeshObj(sensor, "Body", RoomMeshes.RoundedSlab(0.249f, 0.066f, 0.067f, 0.012f), body, Vector3.zero, Quaternion.identity);
            MeshObj(sensor, "Face", RoomMeshes.RoundedSlab(0.236f, 0.052f, 0.003f, 0.008f), face, new Vector3(0f, 0f, 0.0335f), Quaternion.Euler(0f, 180f, 0f));
            Box(sensor, "Mount", new Vector3(0f, -0.038f, 0f), new Vector3(0.06f, 0.012f, 0.05f), metal, false);
            Box(sensor, "Power Light", new Vector3(-0.108f, 0f, 0.0352f), new Vector3(0.004f, 0.004f, 0.001f),
                EnvMat("Env Indicator", "#FFFFFF", 0.5f, 0f, Color.white * 1.2f), false);
            Material hivisRim = EnvMat("Env Tape Hi-vis", Tok.HiVis, 0.2f);
            Vector3 lens = KinectTwin.LensOnSensor;
            MeshObj(sensor, "Lens Rim", RoomMeshes.Cylinder(0.014f, 0.004f, 20), hivisRim, lens - new Vector3(0f, 0f, 0.002f), Quaternion.Euler(90f, 0f, 0f));
            MeshObj(sensor, "Lens Glass", RoomMeshes.Cylinder(0.010f, 0.004f, 20), face, lens, Quaternion.Euler(90f, 0f, 0f));

            var twin = g.gameObject.AddComponent<KinectTwin>();
            Set(twin, "sensor", sensor);
            Set(twin, "pole", pole.transform);
            Set(twin, "dim", dim);
            Set(twin, "font", InterFont());
            Set(twin, "plate", EnvMat("Env Phone", "#0E1013", 0.8f));
        }

        // Wall signs high on the hall's walls
        const float InterCap = 0.733f, InterLine = 1.21f;

        static void BuildSigns(Transform parent, TMP_FontAsset font)
        {
            var signs = Group(parent, "Signs");
            Material face = EnvMat("Env Sign Face", Tok.SignFace, 0.3f);
            Material bar = EnvMat("Env Sign Bar", Tok.Muted, 0.3f);
            float titleEm = L.SignTitleCap / InterCap * 1000f, lineEm = L.SignLineCap / InterCap * 1000f;
            foreach (var s in L.Signs)
            {
                var g = Group(signs, s.Name);
                g.localPosition = s.Centre;
                g.localRotation = Quaternion.Euler(0f, s.Yaw, 0f);
                Box(g, "Face", new Vector3(0f, 0f, 0.003f), new Vector3(s.Width, s.Height, 0.006f), face, false);
                Box(g, "Bar", new Vector3(-s.Width / 2f + 0.012f, 0f, -0.001f), new Vector3(0.024f, s.Height, 0.008f), bar, false);
                float w = s.Width * 1000f, h = s.Height * 1000f;
                const float left = 84f, top = 30f;
                var canvas = WorldCanvas(g, "Text", new Vector2(w, h), new Vector3(0f, 0f, -0.0015f), 0f, false);
                float titleBox = titleEm * InterLine;
                var title = Label(canvas.transform, "Title", s.Title, titleEm, new Vector2(left, top), new Vector2(w - left - 40f, titleBox), TextAlignmentOptions.TopLeft);
                Style(title, font, Tok.SignText, true, 6f);
                var line = Label(canvas.transform, "Line", s.Line, lineEm, new Vector2(left + 4f, top + titleBox + 8f),
                    new Vector2(w - left - 44f, h - top - titleBox - 8f), TextAlignmentOptions.TopLeft);
                Style(line, font, Tok.Muted, false, 0f);
                line.lineSpacing = -4f;
            }
        }

        static void Style(TextMeshProUGUI t, TMP_FontAsset font, string hex, bool bold, float spacing)
        {
            if (font != null) t.font = font;
            t.color = Hex(hex);
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.characterSpacing = spacing;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
        }

        // Text lying on the floor, read from the STAND mark looking toward the Kinect
        static void FloorText(Transform parent, string name, string text, Vector3 pos, float fontSize, TMP_FontAsset font, string hex, Vector2 size)
        {
            var canvas = WorldCanvas(parent, name, size, new Vector3(pos.x, 0.006f, pos.z), 0f, false);
            canvas.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var label = Label(canvas.transform, "Text", text, fontSize, Vector2.zero, size, TextAlignmentOptions.Center);
            Style(label, font, hex, true, 6f);
        }

        // Props of TrainingRoomLayout
        static void PlaceProps(Transform parent)
        {
            long triangles = 0;
            int placed = 0;
            foreach (var p in L.Props)
            {
                var go = InstantiateProp(p.Model, parent, out Material mat);
                if (go == null)
                {
                    Debug.LogWarning($"[XRE] Prop model {p.Model} not found; {p.Name} left out.");
                    continue;
                }
                go.name = p.Name;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (mat != null) r.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                go.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f) * go.transform.localRotation;
                if (!WorldBounds(go, out Bounds b)) continue;
                if (b.size.y > p.Height * 2.5f || b.size.y < p.Height / 2.5f)
                {
                    Debug.LogWarning($"[XRE] {p.Name} imported {b.size.y:0.00} m high, expected {p.Height:0.00} m; scaled to fit.");
                    go.transform.localScale *= p.Height / Mathf.Max(b.size.y, 1e-4f);
                    WorldBounds(go, out b);
                }
                go.transform.position += new Vector3(p.At.x - b.center.x, p.At.y - b.min.y, p.At.z - b.center.z);
                foreach (var t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null) triangles += mf.sharedMesh.triangles.LongLength / 3;
                placed++;
            }
            Debug.Log($"[XRE] Placed {placed} of {L.Props.Length} props, {triangles:N0} triangles in total.");
        }

        static GameObject InstantiateProp(string model, Transform parent, out Material mat)
        {
            mat = null;
            string path = null;
            if (model.StartsWith("scan:"))
            {
                string id = model.Substring(5);
                path = ReducedProp(id);
                mat = PropMaterial(id);
            }
            else if (model.StartsWith("xf:"))
            {
                string rel = model.Substring(3);
                path = $"{XFactoryFolder}/{rel}.fbx";
                if (!File.Exists(path)) path = null;
                mat = XfMaterial(rel.Split('/')[0]);
            }
            var asset = path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
            return asset != null ? (GameObject)PrefabUtility.InstantiatePrefab(asset, parent) : null;
        }

        static bool WorldBounds(GameObject go, out Bounds b)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            b = default;
            if (renderers.Length == 0) return false;
            b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return true;
        }

        // A single-bay pallet rack, two levels
        static void BuildRack(Transform parent)
        {
            var p = L.Rack;
            var g = Group(parent, p.Name);
            g.localPosition = new Vector3(p.At.x, 0f, p.At.z);
            g.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
            Material upright = EnvMat("Env Rack Upright", "#3E5068", 0.45f, 0.3f);
            Material beam = EnvMat("Env Rack Beam", "#A7AFB8", 0.5f, 0.4f);
            Material deck = EnvMat("Env Rack Deck", "#4A5058", 0.35f, 0.4f);
            float hx = p.Size.x / 2f - 0.035f, hz = p.Size.y / 2f - 0.035f, h = p.Height;
            foreach (float x in new[] { -hx, hx })
            {
                foreach (float z in new[] { -hz, hz })
                {
                    Box(g, "Upright", new Vector3(x, h / 2f, z), new Vector3(0.07f, h, 0.07f), upright, false);
                    Box(g, "Base Plate", new Vector3(x, 0.004f, z), new Vector3(0.12f, 0.008f, 0.12f), upright, false);
                }
                for (float y = 0.15f; y < h; y += 0.6f)
                {
                    Box(g, "Brace", new Vector3(x, y, 0f), new Vector3(0.025f, 0.025f, 2f * hz), upright, false);
                    if (y + 0.6f < h)
                    {
                        var diag = Box(g, "Brace", new Vector3(x, y + 0.3f, 0f), new Vector3(0.02f, 0.02f, Mathf.Sqrt(0.36f + 4f * hz * hz)), upright, false);
                        diag.transform.localRotation = Quaternion.Euler(Mathf.Atan2(0.6f, 2f * hz) * Mathf.Rad2Deg, 0f, 0f);
                    }
                }
            }
            foreach (float level in new[] { 1.25f, h - 0.05f })
            {
                foreach (float z in new[] { -hz, hz })
                    Box(g, "Rack Beam", new Vector3(0f, level, z), new Vector3(2f * hx - 0.07f, 0.1f, 0.05f), beam, false);
                Box(g, "Rack Deck", new Vector3(0f, level + 0.04f, 0f), new Vector3(2f * hx - 0.07f, 0.02f, 2f * hz - 0.05f), deck, false);
            }
        }

        // Under the XR Origin's Camera Offset, the real layer
        static Transform BuildRealRoom(Transform trackingSpace)
        {
            var g = Group(trackingSpace, "Real Room");
            Material hivis = EnvMat("Env Tape Hi-vis", Tok.HiVis, 0.2f);
            var boundaryGo = new GameObject("Boundary");
            boundaryGo.transform.SetParent(g, false);
            var boundary = boundaryGo.AddComponent<RoomBoundary>();
            Set(boundary, "stripeMaterial", EnvMat("Env Tape Hi-vis Muted", Tok.HiVisMuted, 0.2f));
            Set(boundary, "cornerMaterial", hivis);
            boundary.SetCorners(RealRoom.BoundaryTracking);

            var board = Group(g, "Calibration Board");
            Material tape = EnvMat("Env Tape White", Tok.TapeWhite, 0.2f);
            MeshObj(board, "Outline", RoomMeshes.PolygonBand(RealRoom.BoardTracking, -0.03f, 0f, 0.005f), tape, Vector3.zero, Quaternion.identity);
            board.gameObject.SetActive(false);

            var standsGo = new GameObject("Camera Stands");
            standsGo.transform.SetParent(g, false);
            var stands = standsGo.AddComponent<CameraStands>();
            Material waiting = SeeThroughEnvMat("Env Stand Waiting", new Color(0.62f, 0.66f, 0.72f, 0.28f), false);
            Set(stands, "metal", EnvMat("Env Tripod Metal", "#2C2F33", 0.5f, 0.6f));
            Set(stands, "phone", EnvMat("Env Phone", "#0E1013", 0.8f));
            Set(stands, "ring", hivis);
            Set(stands, "dim", waiting);
            Set(stands, "cone", SeeThroughEnvMat("Env View Cone", new Color(0.31f, 0.84f, 1f, 0.035f), true));
            Set(stands, "font", InterFont());
            Set(stands, "board", board);
            Set(stands, "boardMaterial", tape);
            stands.DrawFallback();
            KinectTwinModel(g, waiting);
            NotStatic(g.gameObject);   // it moves with the rig
            return g;
        }

        static Material PropMaterial(string id)
        {
            string matPath = $"{EnvMaterialFolder}/{id}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Texture2D baseMap = ScanTexture(id, "BaseColor", "Albedo");
            if (baseMap == null) return m;
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.15f);
            Texture2D ao = ScanTexture(id, "AO");
            if (ao != null)
            {
                m.SetTexture("_OcclusionMap", ao);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            if (created)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(matPath));
                AssetDatabase.CreateAsset(m, matPath);
            }
            else EditorUtility.SetDirty(m);
            return m;
        }

        const string ReducedTextures = ReducedFolder + "/Textures";

        // A scan's map
        static Texture2D ScanTexture(string id, params string[] kinds)
        {
            foreach (string kind in kinds)
            {
                var copy = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ReducedTextures}/{id}_2K_{kind}.jpg");
                if (copy != null) return copy;
            }
            string dir = $"{EnvironmentFolder}/{id}";
            if (!Directory.Exists(dir)) return null;
            return kinds.SelectMany(k => Directory.GetFiles(dir, "*_" + k + ".jpg"))
                .Select(f => AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\', '/')))
                .FirstOrDefault(t => t != null);
        }

        // The reduced copies of the scans' colour and occlusion maps
        static void PrepareReducedTextures()
        {
            if (!Directory.Exists(ReducedTextures)) return;
            var ids = new HashSet<string>();
            foreach (string file in Directory.GetFiles(ReducedTextures, "*_2K_*.jpg"))
            {
                string path = file.Replace('\\', '/');
                string name = Path.GetFileNameWithoutExtension(path);
                ids.Add(name.Substring(0, name.IndexOf("_2K_", StringComparison.Ordinal)));
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                bool ao = name.EndsWith("_AO");
                if (ti.maxTextureSize == 2048 && ti.sRGBTexture == !ao) continue;
                ti.maxTextureSize = 2048;
                ti.sRGBTexture = !ao;
                ti.SaveAndReimport();
            }
            foreach (string id in ids.OrderBy(i => i, StringComparer.Ordinal))
                if (AssetDatabase.LoadAssetAtPath<Material>($"{EnvMaterialFolder}/{id}.mat") != null) PropMaterial(id);
        }

        // URP material from an XFactory texture set
        static Material XfMaterial(string set)
        {
            string path = $"{EnvMaterialFolder}/XF {set}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            string dir = $"{XFactoryFolder}/{set}";
            Texture2D Tex(params string[] suffixes) => suffixes
                .Select(sfx => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{set}_{sfx}.png")).FirstOrDefault(t => t != null);
            var baseMap = Tex("C", "CO");
            if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", Color.white);
            var normal = Tex("N");
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
            }
            var gloss = Tex("MS", "MADS");
            if (gloss != null)
            {
                m.SetTexture("_MetallicGlossMap", gloss);
                m.SetFloat("_Smoothness", 1f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else m.SetFloat("_Smoothness", 0.25f);
            var ao = Tex("AO");
            if (ao != null)
            {
                m.SetTexture("_OcclusionMap", ao);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        static void PrepareXFactory()
        {
            if (!Directory.Exists(XFactoryFolder)) return;
            foreach (string file in Directory.GetFiles(XFactoryFolder, "*.png", SearchOption.AllDirectories))
            {
                string path = file.Replace('\\', '/');
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                bool normal = path.EndsWith("_N.png"), data = path.EndsWith("_MS.png") || path.EndsWith("_MADS.png") || path.EndsWith("_AO.png");
                if (ti.maxTextureSize <= 2048 && (!normal || ti.textureType == TextureImporterType.NormalMap) && (!data || !ti.sRGBTexture)) continue;
                ti.maxTextureSize = Mathf.Min(ti.maxTextureSize, 2048);
                if (normal) ti.textureType = TextureImporterType.NormalMap;
                if (data) ti.sRGBTexture = false;
                ti.SaveAndReimport();
            }
            foreach (string file in Directory.GetFiles(XFactoryFolder, "*.fbx", SearchOption.AllDirectories))
            {
                if (!(AssetImporter.GetAtPath(file.Replace('\\', '/')) is ModelImporter mi)) continue;
                if (mi.materialImportMode == ModelImporterMaterialImportMode.None && !mi.importAnimation && !mi.importCameras && !mi.importLights) continue;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importAnimation = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.SaveAndReimport();
            }
        }

        static string Staging(params string[] parts) =>
            Path.GetFullPath(Path.Combine(new[] { Directory.GetCurrentDirectory(), "..", "..", "04_Asset_Staging" }.Concat(parts).ToArray()));

        static string ReducedProp(string id)
        {
            string path = $"{ReducedFolder}/{id}_lod.fbx";
            if (!File.Exists(path))
            {
                string staged = Staging("Decimated", id + "_lod.fbx");
                if (!File.Exists(staged)) return null;
                Directory.CreateDirectory(ReducedFolder);
                File.Copy(staged, path);
                AssetDatabase.ImportAsset(path);
            }
            return path;
        }

        // The SafeJoints construction worker, imported as a Unity humanoid
        static GameObject PrepareWorker()
        {
            if (!File.Exists(WorkerModel))
            {
                string staged = Staging("SafeJoints", "Worker");
                if (!File.Exists(Path.Combine(staged, "Worker_Clean.fbx"))) return null;
                Directory.CreateDirectory(WorkerFolder + "/Textures");
                File.Copy(Path.Combine(staged, "Worker_Clean.fbx"), WorkerModel);
                foreach (string name in new[] { "Ch17_1001_Diffuse", "Ch17_1001_Normal", "Ch17_1002_Diffuse", "Ch17_1002_Normal" })
                {
                    string src = Path.Combine(staged, "Textures", name + ".png");
                    if (File.Exists(src)) File.Copy(src, $"{WorkerFolder}/Textures/{name}.png", true);
                }
                AssetDatabase.Refresh();
            }
            foreach (string tex in Directory.GetFiles(WorkerFolder + "/Textures", "*.png"))
                if (AssetImporter.GetAtPath(tex.Replace('\\', '/')) is TextureImporter ti)
                {
                    bool normal = tex.Contains("_Normal");
                    if (ti.maxTextureSize != 2048 || (normal && ti.textureType != TextureImporterType.NormalMap))
                    {
                        ti.maxTextureSize = 2048;
                        if (normal) ti.textureType = TextureImporterType.NormalMap;
                        ti.SaveAndReimport();
                    }
                }
            var importer = (ModelImporter)AssetImporter.GetAtPath(WorkerModel);
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            var avatar = AssetDatabase.LoadAllAssetsAtPath(WorkerModel).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"[XRE] Worker avatar: humanoid {(avatar != null && avatar.isHuman)}, valid {(avatar != null && avatar.isValid)}.");
            return AssetDatabase.LoadAssetAtPath<GameObject>(WorkerModel);
        }

        static Material WorkerMaterial(bool hair)
        {
            string id = hair ? "Ch17_1002" : "Ch17_1001";
            string path = $"{MaterialFolder}/Worker {(hair ? "Hair" : "Body")}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{WorkerFolder}/Textures/{id}_Diffuse.png"));
            m.SetColor("_BaseColor", Color.white);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{WorkerFolder}/Textures/{id}_Normal.png");
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", 0.25f);
            if (hair)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.4f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", 0f);   // both sides
            }
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        // A worker avatar under a skeleton view, turned to face the viewer, with feet on the floor
        static AvatarDriver AddWorker(GameObject worker, Transform view, bool ghost)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(worker, view);
            inst.name = "Worker Avatar";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Material body = ghost ? GhostMaterial() : WorkerMaterial(false), hair = ghost ? GhostMaterial() : WorkerMaterial(true);
            var renderers = inst.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                bool isHair = r.name.Contains("Hair") || r.name.Contains("Eyelash");
                r.sharedMaterials = Enumerable.Repeat(isHair ? hair : body, r.sharedMaterials.Length).ToArray();
                if (ghost) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                Debug.Log($"[XRE] Worker avatar height {b.size.y:0.00} m, feet at {b.min.y - view.position.y:0.00} m.");
                if (b.size.y > 2.5f || b.size.y < 1.2f) inst.transform.localScale *= 1.75f / b.size.y;
            }
            var driver = inst.GetComponent<Animator>() != null ? inst.AddComponent<AvatarDriver>() : null;
            inst.SetActive(false);
            return driver;
        }

        // See-through cyan for the ghost of the reference movement
        static Material GhostMaterial()
        {
            string path = $"{MaterialFolder}/Ghost.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.55f, 0.85f, 1f, 0.32f));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(0.1f, 0.3f, 0.45f));
            m.SetFloat("_Smoothness", 0.6f);
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        // Concrete from a Poly Haven texture set, repeated every 2 m on a face of u by v metres
        static Material Surface(string set, float u, float v, float shade = 1f)
        {
            string name = $"{set} {u:0.##}x{v:0.##}" + (shade < 1f ? $" shade {shade:0.##}" : "");
            string path = $"{MaterialFolder}/Room/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            string dir = $"{PolyHavenFolder}/{set}";
            var grey = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MaterialFolder}/Room/{set}_diff_grey.png");
            m.SetTexture("_BaseMap", grey != null ? grey : AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{set}_diff_2k.jpg"));
            m.SetColor("_BaseColor", new Color(shade, shade, shade));
            m.SetTextureScale("_BaseMap", new Vector2(Mathf.Max(0.2f, u / 2f), Mathf.Max(0.2f, v / 2f)));
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{set}_nor_gl_2k.jpg");
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{set}_ao_2k.jpg");
            if (ao != null)
            {
                m.SetTexture("_OcclusionMap", ao);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
            }
            var gloss = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MaterialFolder}/Room/{set}_metal_smooth.png");
            m.SetFloat("_Metallic", 0f);
            float smooth = set.StartsWith("concrete_floor") ? 1f : 0.5f;
            if (gloss != null)
            {
                m.SetTexture("_MetallicGlossMap", gloss);
                m.SetFloat("_Smoothness", smooth);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else m.SetFloat("_Smoothness", smooth * 0.4f);
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        static void PrepareSurfaceTextures()
        {
            foreach (string set in new[] { "concrete_floor_worn_001", "concrete_wall_008", "rough_concrete" })
            {
                string dir = $"{PolyHavenFolder}/{set}";
                if (AssetImporter.GetAtPath($"{dir}/{set}_nor_gl_2k.jpg") is TextureImporter n && n.textureType != TextureImporterType.NormalMap)
                {
                    n.textureType = TextureImporterType.NormalMap;
                    n.SaveAndReimport();
                }
                if (AssetImporter.GetAtPath($"{dir}/{set}_ao_2k.jpg") is TextureImporter a && a.sRGBTexture)
                {
                    a.sRGBTexture = false;
                    a.SaveAndReimport();
                }
                MakeGrey(set, $"{dir}/{set}_diff_2k.jpg");
                string outPath = $"{MaterialFolder}/Room/{set}_metal_smooth.png";
                if (File.Exists(outPath)) continue;
                var rough = new Texture2D(2, 2);
                rough.LoadImage(File.ReadAllBytes($"{dir}/{set}_rough_2k.jpg"));
                const int size = 1024;
                var gloss = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float r = rough.GetPixelBilinear((x + 0.5f) / size, (y + 0.5f) / size).r;
                        pixels[y * size + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt((1f - r) * 255f));
                    }
                gloss.SetPixels32(pixels);
                File.WriteAllBytes(outPath, gloss.EncodeToPNG());
                AssetDatabase.ImportAsset(outPath);
                if (AssetImporter.GetAtPath(outPath) is TextureImporter g)
                {
                    g.sRGBTexture = false;
                    g.alphaSource = TextureImporterAlphaSource.FromInput;
                    g.SaveAndReimport();
                }
            }
        }

        // A neutral grey copy of a colour map
        static void MakeGrey(string set, string source)
        {
            string outPath = $"{MaterialFolder}/Room/{set}_diff_grey.png";
            if (File.Exists(outPath) || !File.Exists(source)) return;
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(source));
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                float l = (0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b) / 255f;
                l = Mathf.Clamp01(0.08f + l * 1.05f);
                byte g = (byte)Mathf.RoundToInt(l * 255f), b = (byte)Mathf.RoundToInt(Mathf.Clamp01(l * 1.03f) * 255f);
                px[i] = new Color32(g, g, b, 255);
            }
            var outTex = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, true);
            outTex.SetPixels32(px);
            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            AssetDatabase.ImportAsset(outPath);
        }

        static TMP_FontAsset InterFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (existing != null)
            {
                TightBold(existing);
                return existing;
            }
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(InterStatic);
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(InterTtf);
            if (ttf == null) return fallback;
            try
            {
                Directory.CreateDirectory(FontFolder);
                var fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (fa == null) return fallback;
                fa.name = "Inter SDF";
                AssetDatabase.CreateAsset(fa, FontPath);
                if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
                {
                    fa.atlasTextures[0].name = "Inter SDF Atlas";
                    AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                }
                if (fa.material != null)
                {
                    fa.material.name = "Inter SDF Material";
                    AssetDatabase.AddObjectToAsset(fa.material, fa);
                }
                var liberation = TMP_Settings.defaultFontAsset;
                if (liberation != null && liberation != fa) fa.fallbackFontAssetTable = new List<TMP_FontAsset> { liberation };
                TightBold(fa);
                EditorUtility.SetDirty(fa);
                AssetDatabase.SaveAssets();
                Debug.Log("[XRE] Made the Inter font asset " + FontPath);
                return fa;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRE] Inter font asset not made (" + e.Message + "); using the static Inter asset.");
                return fallback;
            }
        }

        // Bold text keeps Inter's own letter spacing
        const float InterBoldSpacing = 1f;

        static void TightBold(TMP_FontAsset fa)
        {
            var so = new SerializedObject(fa);
            var p = so.FindProperty("boldSpacing") ?? so.FindProperty("m_BoldSpacing");
            if (p == null || p.propertyType != SerializedPropertyType.Float || Mathf.Approximately(p.floatValue, InterBoldSpacing)) return;
            p.floatValue = InterBoldSpacing;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(fa);
        }

        // The XR rig, placed so that tracking space lies on the scene frame as measured
        static (ViveControllerModel left, ViveControllerModel right, Transform trackingSpace) BuildRig()
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefab));
            rig.transform.SetPositionAndRotation(RealRoom.OriginInScene, RealRoom.OriginRotationInScene);
            var origin = rig.GetComponent<XROrigin>();
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            origin.CameraFloorOffsetObject.transform.localPosition = Vector3.zero;
            var locomotion = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Locomotion");
            if (locomotion != null)
                foreach (Transform child in locomotion)
                    child.gameObject.SetActive(child.name == "Teleportation");
            else Debug.LogWarning("[XRE] Locomotion object not found in the rig");
            foreach (string hand in new[] { "Left Controller", "Right Controller" })
            {
                var controller = rig.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == hand);
                if (controller == null) continue;
                foreach (var r in controller.GetComponentsInChildren<Renderer>(true))
                    if (!(r is LineRenderer)) r.enabled = false;
            }
            Material controllerMat = Mat("Vive Controller", Color.white, 0.45f);
            var models = new ViveControllerModel[2];
            for (int i = 0; i < 2; i++)
            {
                bool left = i == 0;
                var go = new GameObject(left ? "Vive Controller Left" : "Vive Controller Right");
                go.transform.SetParent(origin.CameraFloorOffsetObject.transform, false);
                models[i] = go.AddComponent<ViveControllerModel>();
                var so = new SerializedObject(models[i]);
                so.FindProperty("leftHand").boolValue = left;
                so.FindProperty("material").objectReferenceValue = controllerMat;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (Object.FindFirstObjectByType<XRInteractionManager>() == null) new GameObject("XR Interaction Manager", typeof(XRInteractionManager));
            if (Object.FindFirstObjectByType<InputActionManager>() == null)
            {
                var manager = new GameObject("Input Action Manager").AddComponent<InputActionManager>();
                manager.actionAssets = new List<InputActionAsset> { AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActions) };
            }
            if (Object.FindFirstObjectByType<EventSystem>() == null) new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
            return (models[0], models[1], origin.CameraFloorOffsetObject.transform);
        }

        static Material SkeletonMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.35f);
            AssetDatabase.CreateAsset(m, MaterialPath);
            return m;
        }

        static SkeletonView Skeleton(Transform parent, string name, Vector3 pos, SkeletonView.SourceKind source, bool mirror, Material mat, string title,
            GameObject worker, bool ghost, TMP_FontAsset font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, L.YawFacingStand(pos), 0f);
            var view = go.AddComponent<SkeletonView>();
            TextMeshProUGUI text = ghost ? null : FigureCaption(go.transform, font);
            var so = new SerializedObject(view);
            SetEnum(so, "source", (int)source);
            SetBool(so, "mirror", mirror);
            SetBool(so, "ghost", ghost);
            SetRef(so, "material", mat);
            SetRef(so, "caption", text);
            var titleProp = so.FindProperty("title");
            if (titleProp != null) titleProp.stringValue = title;
            if (worker != null) SetRef(so, "avatar", AddWorker(worker, go.transform, ghost));
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // The caption over a figure
        static TextMeshProUGUI FigureCaption(Transform figure, TMP_FontAsset font)
        {
            var canvas = WorldCanvas(figure, "Caption", new Vector2(1400f, 260f), new Vector3(0f, SkeletonView.CaptionHeight, 0f), 0f, false);
            var plate = new GameObject("Plate", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)plate.transform;
            rt.SetParent(canvas.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(320f, 140f);
            var img = plate.GetComponent<Image>();
            img.color = Hex(Tok.SignFace);
            img.raycastTarget = false;
            Rounded(img, 28f);
            img.enabled = false;   // shown with the caption
            var go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            var trt = (RectTransform)go.transform;
            trt.SetParent(canvas.transform, false);
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = trt.offsetMax = Vector2.zero;
            var text = go.GetComponent<TextMeshProUGUI>();
            text.text = "";
            text.fontSize = 90f;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            Style(text, font, Tok.SignText, false, 0f);
            Set(plate.AddComponent<CaptionPlate>(), "text", text);
            return text;
        }

        static void Rounded(Image img, float radius)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoundSprite);
            if (sprite == null) return;
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 42f / radius;
        }

        static Sprite CircleSprite() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        // A panel carried by the grip above it
        static Transform Handle(Transform parent, string name, Vector3 gripAt, float yaw, Quaternion tilt)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = gripAt;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var body = root.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            Material grip = EnvMat("Env Grip", Tok.Surface3, 0.5f);
            var bar = MeshObj(root, "Handle Bar", RoomMeshes.Capsule(L.GripLength, L.GripRadius), grip, Vector3.zero, Quaternion.identity);
            var hold = bar.AddComponent<BoxCollider>();
            hold.size = new Vector3(L.GripLength + 0.04f, 0.05f, 0.05f);
            Mesh stemMesh = RoomMeshes.Cylinder(L.StemRadius, 1f, 12);
            foreach (float x in new[] { -L.StemSpacing / 2f, L.StemSpacing / 2f })
            {
                var stem = MeshObj(root, "Handle Stem", stemMesh, grip, Vector3.zero, Quaternion.identity);
                RoomMeshes.Span(stem.transform, new Vector3(x, 0f, 0f), tilt * new Vector3(x, -(L.GripGap + 0.008f), 0.004f));
            }
            var grab = root.gameObject.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            grab.trackScale = false;
            root.gameObject.AddComponent<PanelHandle>();
            return root;
        }

        // A dark back plate behind a panel's canvas so the panel reads as an object
        static void BackPlate(Transform handle, Vector3 canvasAt, Quaternion canvasTilt, Vector2 size, float radius)
        {
            var plate = MeshObj(handle, "Back Plate", RoomMeshes.RoundedSlab(size.x, size.y, 0.012f, radius), EnvMat("Env Panel Back", Tok.Backdrop, 0.4f),
                canvasAt + canvasTilt * new Vector3(0f, 0f, 0.0085f), canvasTilt);
            plate.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // The one panel of the trainer
        static TrainerTablet BuildTablet(Transform parent, Vector3 centre, TrainingFlowManager flow, RoomAligner aligner, VirtualKeyboard keyboard)
        {
            float w = L.TabletSize.x * 1000f, h = L.TabletSize.y * 1000f;
            float yaw = L.YawFacingStand(centre);
            Quaternion tilt = Quaternion.Euler(L.TabletTilt, 0f, 0f);
            Vector3 hang = tilt * new Vector3(0f, -(h / 2000f + L.GripGap), 0f);
            var handle = Handle(parent, "Tablet", centre - Quaternion.Euler(0f, yaw, 0f) * hang, yaw, tilt);
            var canvas = WorldCanvas(handle, "Screen", new Vector2(w, h), hang, 0f, true);
            canvas.transform.localRotation = tilt;
            BackPlate(handle, hang, tilt, L.TabletSize, 0.032f);
            var tablet = canvas.gameObject.AddComponent<TrainerTablet>();
            Set(tablet, "area", canvas.GetComponent<RectTransform>());
            Set(tablet, "flow", flow);
            Set(tablet, "aligner", aligner);
            Set(tablet, "keyboard", keyboard);
            Set(tablet, "rounded", AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));
            Set(tablet, "circle", CircleSprite());
            return tablet;
        }

        static VirtualKeyboard BuildKeyboard(Transform parent, Vector3 centre)
        {
            const float w = 1000, h = 560;
            float yaw = L.YawFacingStand(centre);
            Quaternion tilt = Quaternion.Euler(35f, 0f, 0f);
            Vector3 hang = tilt * new Vector3(0f, -(h / 2000f + L.GripGap), 0f);
            var handle = Handle(parent, "Keyboard", centre - Quaternion.Euler(0f, yaw, 0f) * hang, yaw, tilt);
            var canvas = WorldCanvas(handle, "Keys", new Vector2(w, h), hang, 0f, true);
            canvas.transform.localRotation = tilt;
            Background(canvas.transform);
            var preview = Label(canvas.transform, "Preview", "", 28, new Vector2(30, 14), new Vector2(940, 50), TextAlignmentOptions.TopLeft);
            var keys = new GameObject("Key Area", typeof(RectTransform)).GetComponent<RectTransform>();
            keys.SetParent(canvas.transform, false);
            keys.anchorMin = keys.anchorMax = keys.pivot = new Vector2(0.5f, 1f);
            keys.anchoredPosition = new Vector2(0f, -80f);
            keys.sizeDelta = new Vector2(w, h - 80);
            var kb = handle.gameObject.AddComponent<VirtualKeyboard>();
            Set(kb, "keyArea", keys);
            Set(kb, "preview", preview);
            handle.gameObject.SetActive(false);
            return kb;
        }

        // The posture display ahead and to the right, past the right front corner
        static BodyDiagram BuildMonitor(Transform parent, Vector3 centre, SkeletonView learner, SkeletonView reference)
        {
            float w = L.MonitorSize.x * 1000f, h = L.MonitorSize.y * 1000f;
            float yaw = L.YawFacingStand(centre);
            var display = Group(parent, "Posture Display");
            display.localPosition = centre;
            display.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var canvas = WorldCanvas(display, "Screen", new Vector2(w, h), Vector3.zero, 0f, true);
            RoundedBackground(canvas.transform, Hex(Tok.Surface), 40f);
            Material satin = EnvMat("Env Panel Back", Tok.Backdrop, 0.4f);
            float f = 2f * L.MonitorFrame;
            var frame = MeshObj(display, "Frame", RoomMeshes.RoundedSlab(L.MonitorSize.x + f, L.MonitorSize.y + f, 0.012f, 0.064f),
                satin, new Vector3(0f, 0f, 0.0085f), Quaternion.identity);
            frame.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            DisplayStand(display, centre.y, satin);
            var diagram = canvas.gameObject.AddComponent<BodyDiagram>();
            Set(diagram, "area", canvas.GetComponent<RectTransform>());
            Set(diagram, "learner", learner);
            Set(diagram, "reference", reference);
            Set(diagram, "circle", CircleSprite());
            return diagram;
        }

        // The display's floor stand, in the frame's satin
        static void DisplayStand(Transform display, float height, Material satin)
        {
            var stand = Group(display, "Stand");
            float floor = -height, z = L.MonitorPostDepth;
            Mesh post = RoomMeshes.Cylinder(L.MonitorPostRadius, 1f, 24);
            float footLength = L.MonitorFootFront + L.MonitorFootBack, footZ = z + (L.MonitorFootBack - L.MonitorFootFront) / 2f;
            Mesh foot = RoomMeshes.RoundedSlab(L.MonitorFootWidth, footLength, L.MonitorFootHeight, L.MonitorFootWidth / 2f - 0.002f, 8);
            foreach (float x in new[] { -L.MonitorPostOffset, L.MonitorPostOffset })
            {
                var p = MeshObj(stand, "Stand Post", post, satin, Vector3.zero, Quaternion.identity);
                RoomMeshes.Span(p.transform, new Vector3(x, floor + L.MonitorFootHeight - 0.005f, z), new Vector3(x, 0.1f, z));
                // The slab lies flat
                MeshObj(stand, "Stand Foot", foot, satin, new Vector3(x, floor + L.MonitorFootHeight / 2f, footZ), Quaternion.Euler(90f, 0f, 0f));
            }
            var rail = MeshObj(stand, "Stand Rail", RoomMeshes.Cylinder(0.012f, 1f, 16), satin, Vector3.zero, Quaternion.identity);
            RoomMeshes.Span(rail.transform, new Vector3(-L.MonitorPostOffset, floor + 0.14f, z), new Vector3(L.MonitorPostOffset, floor + 0.14f, z));
            foreach (var r in stand.GetComponentsInChildren<Renderer>()) Static(r.gameObject);
        }

        // The virtual cardboard box on the BOX mark
        static void BuildBox(Transform parent)
        {
            Vector3 size = L.BoxSize, at = L.BoxCentre;
            var box = Box(parent, "Virtual Box", new Vector3(at.x, size.y / 2f + 0.001f, at.z), size, null, true);
            var carton = XfBox(box.transform, "Carton", Vector3.one, true);
            if (carton != null)
            {
                Object.DestroyImmediate(box.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(box.GetComponent<MeshFilter>());
            }
            else box.GetComponent<Renderer>().sharedMaterial = Mat("Cardboard", new Color(0.66f, 0.5f, 0.32f), 0.15f);
            Material hole = EnvMat("Env Hand Hole", "#2A1E12", 0.1f);
            foreach (float x in new[] { -0.5005f, 0.5005f })
                Box(box.transform, "Hand Hole", new Vector3(x, 0.2f, 0f), new Vector3(0.002f, 0.035f / size.y, 0.11f / size.z), hole, false);
            NotStatic(box);
            var body = box.AddComponent<Rigidbody>();
            body.mass = 2f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var grab = box.AddComponent<XRGrabInteractable>();
            grab.selectMode = InteractableSelectMode.Multiple;
            grab.useDynamicAttach = true;
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
            grab.throwOnDetach = false;
            box.AddComponent<GrabbableBox>();
        }

        static void BuildDemoBox(SkeletonView demo)
        {
            var holder = new GameObject("Demo Box").transform;
            holder.SetParent(demo.transform, false);
            holder.localPosition = new Vector3(0f, 0.001f, -L.DemoBoxAhead);   // the figure faces along its -z
            if (XfBox(holder, "Carton", L.DemoBoxSize, false) == null)
            {
                Object.DestroyImmediate(holder.gameObject);
                Debug.LogWarning("[XRE] XFactory Box_01a not found; the demonstration has no box.");
                return;
            }
            var carry = holder.gameObject.AddComponent<DemoBoxCarry>();
            Set(carry, "hands", demo.GetComponentInChildren<Animator>(true));
        }

        // The XFactory Box_01a carton with its material, fitted to `size` in the parent's units
        static GameObject XfBox(Transform parent, string name, Vector3 size, bool centred)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{XFactoryFolder}/Box_01a/Box_01a.fbx");
            if (asset == null) return null;
            var holder = new GameObject(name).transform;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, holder);
            Material mat = XfMaterial("Box_01a");
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
                r.shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            if (!WorldBounds(model, out Bounds b))
            {
                Object.DestroyImmediate(holder.gameObject);
                return null;
            }
            model.transform.localPosition -= centred ? b.center : b.center - new Vector3(0f, b.extents.y, 0f);
            holder.localScale = new Vector3(size.x / b.size.x, size.y / b.size.y, size.z / b.size.z);
            holder.SetParent(parent, false);
            NotStatic(holder.gameObject);
            return holder.gameObject;
        }

        [MenuItem("ITE/Setup/Check Kinect")]
        public static void CheckKinect()
        {
            var source = new KinectBodySource();
            var sample = new BodySample();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int frames = 0, withBody = 0;
            while (clock.Elapsed.TotalSeconds < 10)
            {
                if (source.Poll(sample, clock.Elapsed.TotalSeconds))
                {
                    frames++;
                    if (sample.HasBody) withBody++;
                }
                System.Threading.Thread.Sleep(10);
            }
            Debug.Log($"[XRE] Kinect check: {frames} frames in 10 s, {withBody} with a person, last status '{source.Status}', {source.FramesPerSecond:0.0} fps.");
            source.Dispose();
        }

        public static void RenderScenePreview()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = new GameObject("Preview Camera").AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, -0.05f), Quaternion.Euler(10f, 0f, 0f));
            cam.fieldOfView = 75f;
            Render(cam, "Logs/ite_preview.png");
            foreach (var r in SceneManagerRoots().SelectMany(g => g.GetComponentsInChildren<Renderer>()).Where(r => Overhead(r.name)))
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            cam.orthographic = true;
            cam.orthographicSize = (L.RoomFront - L.RoomBack) / 2f + 0.3f;
            cam.transform.SetPositionAndRotation(new Vector3((L.RoomLeft + L.RoomRight) / 2f, 10f, (L.RoomFront + L.RoomBack) / 2f), Quaternion.Euler(90f, 0f, 0f));
            Render(cam, "Logs/ite_top.png");
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[XRE] Previews written to Logs/midterm_preview.png and Logs/midterm_top.png");
        }

        // Pieces over the room, hidden in views from above
        public static bool Overhead(string name) =>
            name.StartsWith("Ceiling") || name.StartsWith("Beam") || name.StartsWith("Lamp") || name.StartsWith("Skylight") || name.StartsWith("Cable Tray");

        static void Render(Camera cam, string path)
        {
            var rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.GetFullPath(path), tex.EncodeToPNG());
            cam.targetTexture = null;
        }

        public static void DumpScene()
        {
            EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            var sb = new StringBuilder("[XRE] Scene dump of " + SourceScene + "\n");
            foreach (var root in SceneManagerRoots())
            {
                sb.AppendLine($"{(root.activeSelf ? "+" : "-")} {root.name} pos {root.transform.position} children {root.transform.childCount}");
                foreach (Transform child in root.transform)
                    sb.AppendLine($"    {(child.gameObject.activeSelf ? "+" : "-")} {child.name} pos {child.position}");
            }
            var origin = Object.FindFirstObjectByType<XROrigin>();
            if (origin != null)
                sb.AppendLine($"XR Origin '{origin.name}' at {origin.transform.position} forward {origin.transform.forward} tracking {origin.RequestedTrackingOriginMode}");
            Debug.Log(sb.ToString());
        }

        public static void RenderEnvironmentSheet()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            light.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.35f, 0.38f, 0.42f);
            cam.fieldOfView = 30f;
            const int cell = 256, cols = 8;
            string[] paths = AssetDatabase.FindAssets("t:Model", new[] { EnvironmentFolder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
            int rows = Mathf.CeilToInt(paths.Length / (float)cols);
            var rt = new RenderTexture(cell, cell, 24);
            cam.targetTexture = rt;
            var tile = new Texture2D(cell, cell, TextureFormat.RGB24, false);
            var sheet = new Texture2D(cols * cell, rows * cell, TextureFormat.RGB24, false);
            var sb = new StringBuilder("[XRE] Environment models (row-major, 8 per row, top row first)\n");
            for (int i = 0; i < paths.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]));
                var renderers = go.GetComponentsInChildren<Renderer>();
                var b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(go.transform.position, Vector3.one);
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float radius = Mathf.Max(b.extents.magnitude, 0.01f);
                float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                cam.transform.position = b.center + new Vector3(0.6f, 0.45f, -1f).normalized * dist;
                cam.transform.LookAt(b.center);
                cam.nearClipPlane = dist * 0.01f;
                cam.farClipPlane = dist * 3f;
                cam.Render();
                RenderTexture.active = rt;
                tile.ReadPixels(new Rect(0, 0, cell, cell), 0, 0);
                RenderTexture.active = null;
                int col = i % cols, row = rows - 1 - i / cols;
                sheet.SetPixels(col * cell, row * cell, cell, cell, tile.GetPixels());
                long tris = go.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null).Sum(m => m.sharedMesh.triangles.LongLength / 3);
                sb.AppendLine($"{i,2} {Path.GetFileNameWithoutExtension(paths[i])} size {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00} m, {tris:N0} triangles");
                Object.DestroyImmediate(go);
            }
            sheet.Apply();
            string outPath = Path.GetFullPath("Logs/environment_sheet.png");
            File.WriteAllBytes(outPath, sheet.EncodeToPNG());
            sb.AppendLine("Sheet: " + outPath);
            Debug.Log(sb.ToString());
        }

        static GameObject[] SceneManagerRoots() =>
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // Sets a reference field through serialization
        static void Set(Object target, string property, Object value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            if (SetRef(so, property, value)) so.ApplyModifiedPropertiesWithoutUndo();
        }

        static bool SetRef(SerializedObject so, string property, Object value)
        {
            var p = so.FindProperty(property);
            if (p == null || p.propertyType != SerializedPropertyType.ObjectReference)
            {
                Debug.LogWarning($"[XRE] {so.targetObject.GetType().Name} has no reference field '{property}'.");
                return false;
            }
            p.objectReferenceValue = value;
            return true;
        }

        static void SetBool(SerializedObject so, string property, bool value)
        {
            var p = so.FindProperty(property);
            if (p != null) p.boolValue = value;
            else Debug.LogWarning($"[XRE] {so.targetObject.GetType().Name} has no field '{property}'.");
        }

        static void SetEnum(SerializedObject so, string property, int value)
        {
            var p = so.FindProperty(property);
            if (p != null) p.enumValueIndex = value;
            else Debug.LogWarning($"[XRE] {so.targetObject.GetType().Name} has no field '{property}'.");
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        // A renderer for a procedural mesh
        static GameObject MeshObj(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            mesh.name = name;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // Shell pieces that never move and take part in the baked light
        static GameObject StaticGI(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        static GameObject Static(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static void NotStatic(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        static Material Mat(string name, Color color, float smoothness, Color? emission = null)
        {
            string path = $"{MaterialFolder}/Room/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        static Material EnvMat(string name, string hex, float smoothness, float metallic = 0f, Color? emission = null)
        {
            string path = $"{EnvMaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            m.SetColor("_BaseColor", Hex(hex));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        // A see-through colour for the room's helpers
        static Material SeeThroughEnvMat(string name, Color colour, bool unlit)
        {
            string path = $"{EnvMaterialFolder}/{name}.mat";
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(shader);
            else if (m.shader != shader) m.shader = shader;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", unlit ? 0f : 2f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", colour);
            if (!unlit) m.SetFloat("_Smoothness", 0.3f);
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        // The STAND mark's glow
        static Material GlowMaterial()
        {
            string path = $"{EnvMaterialFolder}/Env Stand Glow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = m == null;
            if (created) m = new Material(Shader.Find("Sprites/Default"));
            m.SetColor("_Color", new Color(0.31f, 0.84f, 1f, 1f));
            m.renderQueue = (int)RenderQueue.Transparent;
            if (created) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        static Canvas WorldCanvas(Transform parent, string name, Vector2 size, Vector3 localPos, float yaw, bool interactive)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.SetActive(false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.vertexColorAlwaysGammaSpace = true;
            go.AddComponent<CanvasScaler>();
            if (interactive)
            {
                go.AddComponent<GraphicRaycaster>();
                go.AddComponent<TrackedDeviceGraphicRaycaster>();
            }
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            rt.localPosition = localPos;
            rt.localRotation = Quaternion.Euler(0f, yaw, 0f);
            rt.localScale = Vector3.one * 0.001f;
            go.SetActive(true);
            return canvas;
        }

        static void Background(Transform canvas)
        {
            var go = new GameObject("Background", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0.08f, 0.1f, 0.13f, 0.92f);
        }

        // An opaque rounded panel filling a canvas, with the spatial keyboard's rounded sprite
        static void RoundedBackground(Transform canvas, Color color, float radius)
        {
            var go = new GameObject("Background", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoundSprite);
            if (sprite == null) return;
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 42f / radius;
        }

        // Places a rectangle by its top-left corner, in canvas pixels measured from the top-left
        static RectTransform Rect(GameObject go, Transform parent, Vector2 topLeft, Vector2 size)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            rt.sizeDelta = size;
            return rt;
        }

        static TextMeshProUGUI Label(Transform parent, string name, string text, float fontSize, Vector2 topLeft, Vector2 size, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            Rect(go, parent, topLeft, size);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = new Color(0.92f, 0.94f, 0.97f);
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }
    }
}
