using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Object = UnityEngine.Object;
using static CheeseStorm.Palette;

namespace CheeseStorm
{
    public static class PrototypeBuilder
    {
        const string Root = "Assets/prototype/";
        public const string ScenePath = Root + "Scenes/CheeseStorm.unity";
        static Material paint;

        // 시작 씬 목록과 기존 3D 씬은 건드리지 않는다.
        public static void Build()
        {
            Scene sc = EditorSceneManager.GetActiveScene();
            if (sc.path != ScenePath || sc.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("저장된 CheeseStorm 씬에서만 만들 수 있습니다.");
            if (sc.rootCount != 0) throw new InvalidOperationException("이미 구성한 장면을 덮어쓸 수 없습니다.");
            paint = Material("Clay", "Cheese Storm/Painted Clay", Paper);
            var root = new GameObject("CHEESE STORM");
            var game = root.AddComponent<StormGame>();
            var view = game.view = root.AddComponent<StormView>();
            view.paint = paint;
            game.sharedState = AssetDatabase.LoadAssetAtPath<StormReplica>(Root + "Prefabs/StormReplica.prefab");
            var net = new GameObject("Network • NGO");
            var transport = net.AddComponent<UnityTransport>();
            var manager = net.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig {
                NetworkTransport = transport, EnableSceneManagement = false,
                ConnectionApproval = true, TickRate = 20, ProtocolVersion = StormRoom.Protocol
            };
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList>
            {
                AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(Root + "Prefabs/NetworkPrefabs.asset")
            };
            game.network = manager;
            RenderSetup(view);
            Particles(view);
            Winter(view);
            EditorUtility.SetDirty(game);
            EditorUtility.SetDirty(view);
            EditorUtility.SetDirty(manager);
            EditorSceneManager.MarkSceneDirty(sc);
            if (!EditorSceneManager.SaveScene(sc, ScenePath)) throw new InvalidOperationException("Scene saving failed");
            SceneView.lastActiveSceneView?.LookAt(new Vector3(0,0,3f), Quaternion.Euler(47,0,0), 10f);
        }

        static Material Material(string name, string shader, Color color)
        {
            string path = Root + "Materials/" + name + ".mat";
            var value = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (value != null) return value;
            var sh = Shader.Find(shader);
            if (sh == null || !sh.isSupported) throw new InvalidOperationException("Shader " + shader);
            value = new Material(sh) { name = name };
            if (value.HasProperty("_BaseColor")) value.SetColor("_BaseColor", color);
            if (value.HasProperty("_Smoothness")) value.SetFloat("_Smoothness", .13f);
            AssetDatabase.CreateAsset(value, path);
            return value;
        }

        static Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static GameObject Put(GameObject prefab, Transform parent, Vector3 pos, float yaw=0)
        {
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            obj.transform.SetPositionAndRotation(pos, Quaternion.Euler(0,yaw,0));
            return obj;
        }

        static Mesh MeshAsset(string name, Clay geometry)
        {
            string path = Root + "Meshes/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = name };
                geometry.Apply(mesh);
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                geometry.Apply(mesh);
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }
            return mesh;
        }

        static MeshFilter StaticMesh(string name, Transform parent, Mesh asset)
        {
            var obj = Group(name, parent).gameObject;
            var f = obj.AddComponent<MeshFilter>();
            f.sharedMesh = asset;
            obj.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return f;
        }

        static void Winter(StormView view)
        {
            const string models = "Assets/Synty/PolygonGeneric/Prefabs/Characters/SM_Gen_Chr_";
            view.operatorModel = AssetDatabase.LoadAssetAtPath<GameObject>(models + "Jumpsuit_Male_01.prefab");
            view.residentModel = AssetDatabase.LoadAssetAtPath<GameObject>(models + "Street_Female_01.prefab");
            if (!view.operatorModel || !view.residentModel)
                throw new InvalidOperationException("Synty Polygon Generic 캐릭터가 필요합니다.");

            Transform village = Group("Snow village");
            view.shops = WinterVillage.Build(Group("Cottages and pines", village), paint, MeshAsset);
            Ground(village);
            Dressing(Group("Synty • supplies and trees", village));
            Benches(view, Group("Park benches", village));
            var field = view.field;
            if (!field)
            {
                field = view.field = Group("Snow").gameObject.AddComponent<CheeseField>();
                field.surfaces = new MeshFilter[Town.Areas.Length];
            }
            field.name = "Snow • 1,632 cells";
            var world = new StormWorld();
            for (int i = 0; i < Town.Areas.Length; i++)
            {
                string name = "Winter_Snow_" + (i + 1);
                string path = Root + "Meshes/" + name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create = !mesh;
                if (create) mesh = new Mesh { name = name };
                CheeseField.Build(mesh, world, i);
                if (create) AssetDatabase.CreateAsset(mesh, path);
                else { EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh); }
                var surface = field.surfaces[i];
                if (!surface) field.surfaces[i] = StaticMesh(Town.Areas[i].Name, field.transform, mesh);
                else { surface.sharedMesh = mesh; surface.name = Town.Areas[i].Name; }
            }

            var main = view.crumbs.main;
            main.startColor = Color.white;
            var flakes = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Synty/PolygonGeneric/Prefabs/FX/FX_Snow_01.prefab");
            view.snowfall = Put(flakes, village, new Vector3(0, 6, 0)).GetComponent<ParticleSystem>();
            // 입자 설정과 진입로 눈둑은 마지막 단계에서 같이 맞춘다.
            view.crumbs.name = "Powder and sparks";
            RenderSettings.skybox = Material("WinterSky", "Cheese Storm/Winter Sky", Color.white);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex(0xD5E9FF);
            RenderSettings.ambientEquatorColor = Hex(0xC1D7E6);
            RenderSettings.ambientGroundColor = Hex(0xADC2DE);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex(0xD8E7F4);
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 200f;
            var sun = RenderSettings.sun;
            sun.transform.rotation = Quaternion.Euler(42, 41, 0);
            sun.color = Hex(0xFFF4E5);
            sun.intensity = 1.09f;
            sun.shadowStrength = .91f;
            sun.shadowBias = .035f;
            sun.shadowNormalBias = .30f;
            var cam = view.output;
            cam.GetComponent<CinemachineBrain>().enabled = false;
            cam.orthographic = false;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = Hex(0xC2DEF2);
            cam.farClipPlane = 245;
            cam.fieldOfView = 46;
            cam.transform.SetPositionAndRotation(new Vector3(-2.8f, 2.4f, -5), Quaternion.Euler(14, 14, 0));
            var lens = view.rig.Lens;
            lens.FarClipPlane = cam.farClipPlane;
            view.rig.Lens = lens;
            view.rig.gameObject.SetActive(false);
            DeepSnow(view);
        }

        static void DeepSnow(StormView view)
        {
            var root = Group("Winter • doorways and village life");
            var details = Group("Village life", root);
            WinterDetails.Build(details, view.shops, paint, MeshAsset);
            view.workwear = Material("WinterWorkwear", "Cheese Storm/Winter Workwear", Color.white);
            var outfit = view.operatorModel.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
            view.workwear.SetTexture("_BaseMap", outfit.GetTexture("_Albedo_Map"));
            EditorUtility.SetDirty(view.workwear);
            AssetDatabase.SaveAssetIfDirty(view.workwear);
            var houses = view.houses = root.gameObject.AddComponent<HouseSnow>();
            houses.banks = new MeshFilter[view.shops.Length];
            houses.ornaments = new Transform[view.shops.Length];
            for (int i = 0; i < houses.banks.Length; ++i)
            {
                string name = "Winter_Doorway_" + i;
                string path = Root + "Meshes/" + name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create = !mesh;
                if (create) mesh = new Mesh { name = name };
                HouseSnow.Preview(mesh, i);
                if (create) AssetDatabase.CreateAsset(mesh, path);
                else { EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh); }
                houses.banks[i] = StaticMesh("Snowbank " + i, root, mesh);
                houses.ornaments[i] = details.Find("House " + i);
            }
            DressRoad(view);
            RenderSettings.sun.intensity = .99f;
            RenderSettings.sun.transform.rotation = Quaternion.Euler(34, 46, 0);
            RenderSettings.fogStartDistance = 35;
            RenderSettings.fogEndDistance = 232;
            var cam = view.output;
            var start = Quaternion.Euler(14, -22, 0);
            cam.transform.SetPositionAndRotation(new Vector3(-1.5f, 1.09f, -.5f) +
                start * (Vector3.back * 4.9f + Vector3.right * .24f), start);
        }

        public static void DressRoad(StormView view)
        {
            paint = view.paint;
            Transform village = view.snowfall.transform.parent;
            const string name = "Winter_Approach";
            const string path = Root + "Meshes/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool create = !mesh;
            if (create) mesh = new Mesh { name = name };
            var points = CheeseField.CreateGrid(mesh, new Rect(-4.5f, -9, 6, 9.5f), 10);
            var colors = new Color32[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                var p = new Vector2(points[i].x, points[i].z);
                float y = CheeseField.ApproachBank(p);
                points[i].y = y - .03f;
                colors[i] = CheeseField.SnowColor(y, 0);
            }
            mesh.vertices = points;
            mesh.colors32 = colors;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (create) AssetDatabase.CreateAsset(mesh, path);
            else { EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh); }
            if (!village.Find("Plowed entrance")) StaticMesh("Plowed entrance", village, mesh);

            var flakes = view.snowfall;
            var snow = flakes.main;
            snow.simulationSpace = ParticleSystemSimulationSpace.World;
            snow.maxParticles = 1400;
            snow.startSize = new ParticleSystem.MinMaxCurve(.014f, .046f);
            snow.startLifetime = new ParticleSystem.MinMaxCurve(7.5f, 9.5f);
            snow.gravityModifier = .031f;
            snow.startColor = new Color(1, 1, 1, .78f);
            var emission = flakes.emission;
            emission.rateOverTime = 125;
            var shape = flakes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.radiusThickness = 1;
            shape.rotation = Vector3.zero;
            shape.scale = new Vector3(24, .8f, 24);
            var speed = flakes.limitVelocityOverLifetime;
            speed.enabled = false;
            var velocity = flakes.velocityOverLifetime;
            velocity.enabled = false;
            var size = flakes.sizeOverLifetime;
            size.enabled = false;
            var color = flakes.colorOverLifetime;
            color.enabled = false;
            var noise = flakes.noise;
            noise.strength = .16f;
            noise.frequency = .44f;
            var renderer = flakes.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Synty/PolygonGeneric/Materials/FX/Generic_Circle_Soft_01.mat");
            renderer.maxParticleSize = .009f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            PrefabUtility.RecordPrefabInstancePropertyModifications(flakes);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        static Vector3 BorderDrift(float x, float z, float radius, float length)
        {
            // 제설차가 이동 경계에서 회전할 때도 배경 눈더미와 겹치지 않게 한다.
            if (Mathf.Abs(z - 45) >= 54)
                z = 45 + Mathf.Sign(z - 45) * Mathf.Max(Mathf.Abs(z - 45), 53 + length);
            else
                x = Mathf.Sign(x) * Mathf.Max(Mathf.Abs(x), 18 + radius);
            return new Vector3(x, 0, z);
        }

        static void Ground(Transform parent)
        {
            var ground = new ToyMesh();
            ground.Tile(0xEAF3FB, 0, 45, 480, 480, -.017f);
            foreach (var d in Town.Areas)
                ground.Tile(0x737D87, d.Gate.x, d.Z + d.Length * .5f, d.Width, d.Length);
            ground.Tile(0x737D87, -1.5f, -4, 1.46f, 8);
            var mesh = StaticMesh("Snow and road", parent, MeshAsset("Winter_Ground", ground.G));
            var asphalt = Material("WinterRoad", "Cheese Storm/Painted Clay", Color.white);
            asphalt.SetFloat("_WinterGround", 1);
            EditorUtility.SetDirty(asphalt);
            AssetDatabase.SaveAssetIfDirty(asphalt);
            mesh.GetComponent<MeshRenderer>().sharedMaterial = asphalt;

            var hummock = new ToyMesh();
            hummock.Ball(0xEFF6FF, 0, -.09f, 0, 2, .79f, 2, 14);
            var drift = MeshAsset("Winter_Drift", hummock.G);
            void Mound(float x, float z, float r, float h, float length)
            {
                var pile = StaticMesh("Drift", parent, drift).transform;
                pile.localPosition = BorderDrift(x, z, r, length);
                pile.localScale = new Vector3(r, h, length);
            }
            var random = new System.Random(820);
            float Vary() => (float)random.NextDouble();
            foreach (int sign in new[] { -1, 1 })
            {
                for (int i = 0; i < 37; ++i)
                {
                    Mound(sign * (17.5f + Vary() * 6.5f), -7 + i * 3, 1.2f + Vary() * 3f,
                        .85f + Vary() * 2.6f, 2f + Vary() * 3.4f);
                }
                for (int i = 0; i < 13; ++i)
                    Mound(-25 + 4 * i, 45 + sign * (54 + Vary() * 8), 4 + 3 * Vary(),
                        1.1f + Vary() * 1.7f, 3 + Vary() * 3);
            }
        }

        static void Dressing(Transform root)
        {
            const string kit = "Assets/Synty/PolygonGeneric/Prefabs/";
            GameObject Prop(string folder, string name, float x, float z, float yaw, float scale, float y = 0)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(kit + folder + "/SM_Gen_" + name + ".prefab");
                var obj = Put(prefab, root, new Vector3(x, y, z), yaw);
                obj.transform.localScale = Vector3.one * scale;
                return obj;
            }
            foreach (int sign in new[] { -1, 1 })
            {
                Prop("Environment", "Env_Tree_Dead_01", sign * 16.9f, 11f, 38 * sign, .84f);
                Prop("Environment", "Env_Tree_Pine_01", sign * 16.6f, 34f, 24 * sign, .74f);
                Prop("Environment", "Env_Tree_Pine_01", sign * 18.8f, 68.3f, 14 * sign, .85f);
                Prop("Environment", "Env_Tree_Pine_01", sign * 17.3f, 86.2f, 26 * sign, .66f);
                Prop("Environment", "Env_Rock_04", sign * 16.7f, 15, -46 * sign, .73f, -.24f);
                Prop("Environment", "Env_Rock_04", sign * 15.82f, 51, -23 * sign, .50f, -.14f);
            }
            Prop("Props", "Prop_Crate_01", -9.2f, -.36f, -8, .77f);
            Prop("Props", "Prop_Barrel_Wood_01", -10.18f, -.28f, -12, .92f);
            Prop("Props", "Prop_Sack_01", -9.79f, -.86f, 21, .95f);
            Prop("Props", "Prop_Barrel_Wood_01", 12.7f, -.2f, 8, 1.05f);
            Prop("Props", "Prop_Sack_01", 12f, -.24f, -9, 1.05f);
            Prop("Props", "Prop_Crate_01", -.45f, 23.71f, 3, .64f);
            Prop("Props", "Prop_Barrel_Wood_01", -3.67f, 31.8f, 47, .84f);
            Prop("Props", "Prop_Manhole_01", -1.52f, 4.9f, 15, .5f, -.021f);
            Prop("Props", "Prop_Manhole_01", 4.6f, 21.5f, 18, .54f, -.024f);
            var house = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/PolygonStarter/Prefabs/SM_PolygonApocalypse_Bld_House_01.prefab");
            var car = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/PolygonStarter/Prefabs/SM_PolygonCity_Veh_Car_Small_01.prefab");
            Put(house, root, new Vector3(-23, 0, 43), 62).transform.localScale = Vector3.one * .84f;
            Put(car, root, new Vector3(-17.6f, .03f, 47.2f), -12);
        }

        static void Benches(StormView view, Transform root)
        {
            var model = new ToyMesh();
            foreach (int side in new[] { -1, 1 })
            {
                model.Box(0x364959, .75f * side, .24f, 0, .094f, .48f, .48f);
                model.Box(0x364959, .75f * side, .64f, .22f, .08f, .62f, .08f);
            }
            for (int i = 0; i < 3; i++)
            {
                model.Box(0xA96246, 0, .48f, -.18f + .17f * i, 1.96f, .07f, .15f);
                model.Box(0xBB7753, 0, .63f + .14f * i, .21f, 1.96f, .12f, .08f);
            }
            var bench = MeshAsset("Winter_Bench", model.G);
            var lantern = new ToyMesh();
            lantern.Post(0x425868, 0, .65f, 0, .052f, .032f, 1.3f);
            lantern.Box(0xFFE395, 0, 1.36f, 0, .23f, .3f, .23f);
            lantern.Post(0x364959, 0, 1.55f, 0, .22f, .05f, .14f, 6);
            lantern.Ball(0xF0F8FF, 0, 1.61f, 0, .27f, .11f, .27f);
            var signal = MeshAsset("Winter_Lantern", lantern.G);
            view.benches = new Transform[Town.Benches.Length];
            view.signals = new GameObject[Town.Benches.Length];
            for (int i = 0; i < Town.Benches.Length; i++)
            {
                var p = StormView.At(Town.Benches[i]);
                view.benches[i] = StaticMesh("Bench", root, bench).transform;
                view.benches[i].position = p;
                view.benches[i].gameObject.SetActive(false);
                view.signals[i] = StaticMesh("Restored lantern", root, signal).gameObject;
                view.signals[i].transform.position = p + new Vector3(1.27f, 0, .16f);
                view.signals[i].SetActive(false);
            }
            view.stationLight = StaticMesh("Entrance lantern", root, signal).gameObject;
            view.stationLight.transform.position = StormView.At(Town.Benches[0]) + new Vector3(-1.27f, 0, .16f);
            view.stationLight.SetActive(false);
        }

        static void Particles(StormView view)
        {
            var ps = view.crumbs = Group("Powder and sparks",view.transform).gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var settings=ps.main;
            settings.playOnAwake = false;
            settings.loop = false;
            settings.startLifetime = .6f;
            settings.startColor = Color.white;
            settings.gravityModifier = .96f;
            settings.maxParticles = 256;
            settings.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape; shape.enabled = false;
            var emission = ps.emission; emission.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = Material("Confetti","Universal Render Pipeline/Particles/Unlit",Paper);
        }

        static void RenderSetup(StormView view)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex(0xD8EAFF);
            RenderSettings.ambientEquatorColor = Hex(0xB9CEDE);
            RenderSettings.ambientGroundColor = Hex(0xB5938B);
            RenderSettings.fog = false;
            var sun = Group("Daylight").gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48,-34,0);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .82f;
            sun.intensity = 1.23f;
            sun.color = Hex(0xFFF2DE);
            RenderSettings.sun = sun;
            var cam = view.output = Group("Main Camera").gameObject.AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.gameObject.AddComponent<AudioListener>();
            cam.gameObject.AddComponent<CinemachineBrain>();
            cam.orthographic = true;
            cam.orthographicSize = 3.6f;
            cam.fieldOfView = 40;
            cam.nearClipPlane = .1f;
            cam.farClipPlane = 130;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Mint;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var rig = view.rig = Group("Station follow").gameObject.AddComponent<CinemachineCamera>();
            view.focus = Group("Camera focus");
            view.focus.position = new Vector3(-.83f,1.13f,-.66f);
            rig.Follow = view.focus;
            var lens = rig.Lens;
            lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            lens.OrthographicSize = 3.6f;
            lens.NearClipPlane = .1f;
            lens.FarClipPlane = 130;
            rig.Lens = lens;
            view.follow = rig.gameObject.AddComponent<CinemachineFollow>();
            view.follow.TrackerSettings.BindingMode = BindingMode.WorldSpace;
            view.follow.TrackerSettings.PositionDamping = Vector3.one * .24f;
            rig.transform.rotation = Quaternion.Euler(28,-12,0);
            view.follow.FollowOffset = rig.transform.rotation * Vector3.back * 38;
            rig.transform.position = view.focus.position + view.follow.FollowOffset;
            cam.transform.SetPositionAndRotation(rig.transform.position, rig.transform.rotation);
            var volume = Group("Daylight grading").gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            const string path = Root + "Art/Morning.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
                profile.Add<Tonemapping>().mode.Override(TonemappingMode.None);
                var bloom = profile.Add<Bloom>();
                bloom.intensity.Override(.29f);
                bloom.threshold.Override(1.1f);
                var edge = profile.Add<Vignette>();
                edge.intensity.Override(.17f);
                var grade = profile.Add<ColorAdjustments>();
                grade.saturation.Override(1f); grade.contrast.Override(3f);
                foreach (var item in profile.components) AssetDatabase.AddObjectToAsset(item, profile);
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssetIfDirty(profile);
            }
            volume.sharedProfile = profile;
        }
    }
}
