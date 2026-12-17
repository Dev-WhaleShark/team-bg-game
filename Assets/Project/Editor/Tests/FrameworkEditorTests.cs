using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using whaleshark.Config;
using whaleshark.Core;
using whaleshark.Editor;
using whaleshark.Gameplay;
using Object = UnityEngine.Object;

namespace whaleshark.Tests
{
    public class FrameworkEditorTests
    {
        Scene scene;

        [SetUp]
        public void SetUp() => scene = EditorSceneManager.NewPreviewScene();

        [TearDown]
        public void TearDown() => EditorSceneManager.ClosePreviewScene(scene);

        GameObject CreateObject(string name)
        {
            var item = new GameObject(name);
            SceneManager.MoveGameObjectToScene(item, scene);
            return item;
        }

        SimplePool CreatePool(GameObject prefab = null)
        {
            var pool = CreateObject("Pool").AddComponent<SimplePool>();
            using var serialized = new SerializedObject(pool);
            serialized.FindProperty("prefab").objectReferenceValue = prefab != null ? prefab : CreateObject("Prefab");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return pool;
        }

        [Test]
        public void DoubleReturnCannotHandOutOneObjectTwice()
        {
            var pool = CreatePool();
            pool.WarmUp(1);
            var first = pool.Spawn(Vector3.zero, Quaternion.identity);
            Assert.IsTrue(pool.TryDespawn(first));
            Assert.IsFalse(pool.TryDespawn(first));
            Assert.IsFalse(first.activeSelf);

            var reused = pool.Spawn(Vector3.forward, Quaternion.identity);
            var another = pool.Spawn(Vector3.zero, Quaternion.identity);
            Assert.AreSame(first, reused);
            Assert.AreNotSame(reused, another);
            Assert.AreEqual(Vector3.forward, reused.transform.position);
            Assert.IsTrue(reused.activeSelf);
        }

        [Test]
        public void NestedRentDuringSpawnInvalidatesOriginalRequest()
        {
            var prefab = CreateObject("Returning Prefab");
            prefab.AddComponent<ReturnOnFirstSpawn>();
            var pool = CreatePool(prefab);
            var outer = pool.Spawn(Vector3.zero, Quaternion.identity);
            var probe = pool.GetComponentInChildren<ReturnOnFirstSpawn>();
            Assert.IsNull(outer);
            Assert.IsNotNull(probe);
            Assert.AreSame(probe.gameObject, probe.nested);
            Assert.AreEqual(2, probe.spawns);
            Assert.AreEqual(1, probe.despawns);
        }

        [Test]
        public void ReturningToWrongPoolLeavesOwnerAndActivityIntact()
        {
            var owner = CreatePool();
            var other = CreatePool();
            var item = owner.Spawn(Vector3.zero, Quaternion.identity);
            Assert.IsFalse(other.TryDespawn(null));
            Assert.IsFalse(other.TryDespawn(item));
            Assert.IsTrue(item.activeSelf);
            Assert.AreSame(owner.transform, item.transform.parent);
            Assert.IsTrue(owner.TryDespawn(item));
        }

        [Test]
        public void DestroyedIdleItemIsSkipped()
        {
            var pool = CreatePool();
            var item = pool.Spawn(Vector3.zero, Quaternion.identity);
            pool.Despawn(item);
            Object.DestroyImmediate(item);
            var replacement = pool.Spawn(Vector3.one, Quaternion.identity);
            Assert.IsTrue(replacement != null && replacement.activeSelf);
        }

        [Test]
        public void SceneDropdownMatchesEnabledBuildScenes()
        {
            var paths = EditorBuildSettings.scenes.Where(s => s.enabled && AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) != null)
                .Select(s => s.path).ToArray();
            CollectionAssert.AreEqual(paths, BuildScene.GetPaths());
            foreach (var path in paths)
                Assert.IsTrue(BuildScene.IsAvailable(path));

            Assert.IsFalse(BuildScene.IsAvailable(""));
            Assert.IsFalse(BuildScene.IsAvailable("Assets/MissingSceneForTest.unity"));
        }

        [Test]
        public void InvalidSceneRequestCreatesNoLoader()
        {
            int roots = SceneManager.GetActiveScene().rootCount;
            Assert.IsFalse(SceneLoader.TryLoad(null));
            Assert.IsFalse(SceneLoader.TryLoad("Assets/MissingSceneForTest.unity"));
            Assert.IsNull(SceneLoader.Instance);
            Assert.AreEqual(roots, SceneManager.GetActiveScene().rootCount);
            Assert.IsEmpty(scene.GetRootGameObjects());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GroundCheckIgnoresOwnBodyAndTriggers(bool use2D)
        {
            var config = ScriptableObject.CreateInstance<MoveConfig>();
            try
            {
                config.groundMask = 1;
                var player = CreateObject("Player");
                var floor = CreateObject("Floor");
                if (use2D)
                {
                    player.AddComponent<BoxCollider2D>();
                    player.AddComponent<PlayerController2D>().config = config;
                    floor.AddComponent<BoxCollider2D>().isTrigger = true;
                }
                else
                {
                    player.AddComponent<BoxCollider>();
                    player.AddComponent<PlayerController3D>().config = config;
                    floor.AddComponent<BoxCollider>().isTrigger = true;
                }

                var issues = new List<Object>();
                Assert.AreEqual(1, SceneValidator.Validate(scene, (message, target) => issues.Add(target)));
                Assert.AreSame(player, ((Component)issues.Single()).gameObject);
                if (use2D) floor.GetComponent<BoxCollider2D>().isTrigger = false;
                else floor.GetComponent<BoxCollider>().isTrigger = false;

                Assert.AreEqual(0, SceneValidator.Validate(scene, null));
                floor.layer = 2;
                Assert.AreEqual(1, SceneValidator.Validate(scene, null));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ValidationReportsMissingConfigurationWithoutChangingIt()
        {
            var player = CreateObject("Player");
            player.AddComponent<BoxCollider>();
            player.AddComponent<PlayerController3D>();
            var pool = CreateObject("Pool");
            pool.AddComponent<SimplePool>();
            var issues = new List<Object>();
            Assert.AreEqual(2, SceneValidator.Validate(scene, (message, target) => issues.Add(target)));
            CollectionAssert.AreEquivalent(new Object[] { player.GetComponent<PlayerController3D>(), pool.GetComponent<SimplePool>() }, issues);
            Assert.IsNull(player.GetComponent<PlayerController3D>().config);
        }
    }

    public sealed class ReturnOnFirstSpawn : MonoBehaviour, IPoolable
    {
        public int spawns;
        public int despawns;
        public GameObject nested;

        public void OnSpawned()
        {
            if (++spawns != 1) return;
            var pool = GetComponentInParent<SimplePool>();
            pool.Despawn(gameObject);
            nested = pool.Spawn(Vector3.one, Quaternion.identity);
        }

        public void OnDespawned() => despawns++;
    }
}
