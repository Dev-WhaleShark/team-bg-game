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
                ConnectionApproval = true, TickRate = 20, ProtocolVersion = 1
            };
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList>
            {
                AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(Root + "Prefabs/NetworkPrefabs.asset")
            };
            game.network = manager;
            var actor = MouseWorkshop.Build(Tint);
            var workerAsset = PrefabUtility.SaveAsPrefabAsset(actor, Root + "Prefabs/MouseWorker.prefab");
            Object.DestroyImmediate(actor);
            view.worker = workerAsset.GetComponent<MouseActor>();
            var hero = Put(workerAsset, root.transform, new Vector3(-1.5f,0,-.5f));
            view.firstWorker = hero.GetComponent<MouseActor>();
            RenderSetup(view);
            Surface(view);
            Props(view);
            Particles(view);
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

        static Material Tint(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return Material("Pigment_" + hex, "Universal Render Pipeline/Lit", c);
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

        static GameObject Model(string name, ToyMesh model)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshRenderer>().sharedMaterial = paint;
            go.GetComponent<MeshFilter>().sharedMesh = MeshAsset(name, model.G);
            var asset = PrefabUtility.SaveAsPrefabAsset(go, Root + "Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(go);
            return asset;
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

        static void Surface(StormView view)
        {
            Transform land = Group("Village • paving and gardens");
            var terrain = new ToyMesh();
            terrain.Tile(0x81C672, 0, 45, 220, 220, -.12f);
            terrain.Tile(0x5CA39C, 0, 45, 32.08f, 104.08f, -.04f);
            for (int i = -16; i < 16; ++i)
            for (int j = -7; j < 97; ++j)
            {
                int hash = Math.Abs(461 * i + 541 * j + 83 * i * j) % 11;
                bool path = j > 8 && j < 13 || j >= 47 && j < 51;
                int c = hash < 3 ? 0x90D1BE : hash < 8 ? 0x9CD9C7 : 0x98D5C3;
                if (path) c = hash < 4 ? 0x82C4B5 : 0x89CCBC;
                if (i == -16 || i == 15 || j == -7 || j == 96) c = hash < 6 ? 0xF4DFC0 : 0xEED19D;
                terrain.Tile(c, i + .5f, j + .5f, .975f, .975f);
            }
            for (int i = -6; i <= 6; ++i)
            {
                terrain.Tile(0xFAE7B8, i * .75f, 11, .40f, 2.56f, .009f);
                terrain.Tile(0xFAE7B8, i * .75f, 49, .40f, 2.56f, .009f);
            }
            for (int i = -1; i <= 1; i += 2)
            {
                terrain.Box(0xD2AB84, i * 16.3f,.075f,45,.53f,.22f,103.9f,.04f);
                terrain.Box(0x6BB76F, i * 22.1f,.02f,45,11.03f,.20f,117f);
                for(int j = -7; j < 98; j += 3)
                    terrain.Box(j % 2 == 0 ? 0x278B6B : 0x30986D, i * 16.82f, .34f, j,.97f,.81f, 2.94f,.17f);
            }
            StaticMesh("Mint pavements", land, MeshAsset("Pavement", terrain.G));
            var field = view.field = Group("Cheese • 1,632 cells").gameObject.AddComponent<CheeseField>();
            field.surfaces = new MeshFilter[4];
            var world = new StormWorld();
            var g = new Clay();
            for (int i = 0; i < 4; ++i)
            {
                string name = "Cheese_" + (i+1);
                string path = Root + "Meshes/" + name + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create = mesh == null;
                if (create) mesh = new Mesh {name = name};
                CheeseField.Build(g, mesh, world, i);
                if (create) AssetDatabase.CreateAsset(mesh, path);
                else {EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);}
                field.surfaces[i] = StaticMesh(Town.Areas[i].Name, field.transform, mesh);
            }
        }

        static GameObject Beacon(Transform t, Vector3 position, float scale)
        {
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(dot.GetComponent<Collider>());
            dot.name = "Restored";
            dot.transform.SetParent(t, false);
            dot.transform.localScale = Vector3.one * scale;
            dot.transform.position = position;
            dot.GetComponent<Renderer>().sharedMaterial = Material("Lime signal","Universal Render Pipeline/Unlit", Green * 2.2f);
            dot.SetActive(false);
            return dot;
        }

        static void Props(StormView view)
        {
            var stop = Group("01 • Bus stop");
            var market = Group("02 • Market and plaza");
            var park = Group("03 • Promenade");
            var bench = Model("RedBench", Village.Bench());
            view.benches = new Transform[Town.Benches.Length];
            view.signals = new GameObject[Town.Benches.Length];
            for (int i = 0; i < Town.Benches.Length; ++i)
            {
                Vector3 pos = StormView.At(Town.Benches[i]);
                var area = i == 0 ? stop : park;
                view.benches[i] = Put(bench, area, pos).transform;
                view.signals[i] = Beacon(area, pos + new Vector3(1.86f,1.73f,.38f), .235f);
            }
            Put(Model("BusSign", Village.BusStop()), stop, new Vector3(-3.52f,0,3.6f));
            view.stationLight = Beacon(stop,new Vector3(-3.52f,3.77f,3.6f),.46f);
            var lamp = Model("Lantern", Village.Lamp());
            var flower = Model("FlowerBox", Village.FlowerBox());
            var tree = new[] { Model("AppleTree", Village.Tree(0)), Model("MintTree", Village.Tree(1)), Model("BlossomTree", Village.Tree(2)) };
            var shop = new[] { Model("Bakery", Village.Shop(0)), Model("TeaShop", Village.Shop(1)), Model("Bookshop", Village.Shop(2)) };
            view.shops = new GameObject[Town.Shops.Length];
            for (int i = 0; i < Town.Shops.Length; i++)
            {
                Rect rect = Town.Shops[i];
                var house = Put(shop[i%3], i<2?stop:market, StormView.At(rect.center));
                house.transform.localScale = new Vector3(rect.width/6f, i<2?1:.85f, rect.height/5f);
                view.shops[i] = house;
            }
            Put(Model("MarketClock", Village.Clock()), market, new Vector3(-2f,0,42));
            var gardens = Group("Tree line");
            var random = new System.Random(212);
            foreach (int sign in new[]{-1,1})
            {
                Put(flower,stop,new Vector3(sign*5.32f,0,-1.27f));
                Put(lamp,stop,new Vector3(sign*6.85f,0,5.9f));
                Put(tree[sign+1],stop,new Vector3(sign*7.5f,0,8.2f));
                Put(tree[0],stop,new Vector3(sign*8.4f,0,-3.55f));
                Put(flower,stop,new Vector3(sign*10.5f,0,7.3f));
                Put(lamp,market,new Vector3(sign*14.35f,0,16.2f));
                for (int row = 0; row < 5; row++)
                {
                    Put(lamp, park, new Vector3(sign*13.49f,0,55 + row*8));
                    Put(flower, park, new Vector3(sign*13.62f,0,58.8f + row*8),90);
                    Put(tree[row%3],park,new Vector3(sign*14.5f,0,60.83f+row*8));
                }
                for (int j = 0; j < 29; ++j)
                {
                    var pos = new Vector3((17.75f + .9f*(float)random.NextDouble())*sign,0,-7f+j*3.9f);
                    Put(tree[random.Next(3)],gardens,pos,random.Next(180)).transform.localScale =
                        Vector3.one * (1 + .45f * (float)random.NextDouble());
                    if (j%2==0) Put(shop[random.Next(3)],gardens,new Vector3(23f*sign,0,pos.z), -sign * 90);
                }
                for (int j=0;j<4;j++)
                {
                    Put(tree[j%3],market,new Vector3(14.63f*sign,0,22+j*6.5f));
                    Put(flower,market,new Vector3(14.09f*sign,0,25+j*6.5f),90);
                }
            }
            for (int j=-5;j<=5;j++)
            {
                Put(tree[(j+8)%3], gardens, new Vector3(j*3.53f,0,98));
                Put(tree[(j+6)%3], gardens, new Vector3(j*3.47f,0,-14f));
            }
        }

        static void Particles(StormView view)
        {
            var ps = view.crumbs = Group("Sparks and crumbs",view.transform).gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var settings=ps.main;
            settings.playOnAwake = false;
            settings.loop = false;
            settings.startLifetime = .6f;
            settings.startColor = Cheese;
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
