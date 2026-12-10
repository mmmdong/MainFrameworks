using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using R3;
using UIFramework.Samples;
using StatefulUI.Runtime.Core;
using StatefulUI.Runtime.References;
using StatefulUI.Runtime.States;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UIFramework.Tests
{
    public class StatefulAdapterTests
    {
        // Plain enum: consumers own the attributed role enums, any enum works with the adapter.
        enum TestRole { Unknown = 0, Main = 1, Second = 2 }

        const int Main = 1, Missing = 99, On = 1, Off = 2, Anim = 3;
        const string EditorLoopLog = "Editor update loop finished"; // StatefulUiUtils.StartEditorUpdateLoop

        GameObject root, target;
        StatefulComponent c;
        Button button;
        Toggle toggle;
        Text text;
        Image image;
        AnimationClip clip;
        readonly List<Object> created = new List<Object>();
        bool editorLoopFinished;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("StatefulRoot");
            button = Child<Button>("Button");
            toggle = Child<Toggle>("Toggle");
            text = Child<Text>("Text");
            image = Child<Image>("Image");
            target = Child<Transform>("Target").gameObject;

            clip = new AnimationClip();
            clip.SetCurve("", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 0.2f, 1f));
            created.Add(clip);

            c = root.AddComponent<StatefulComponent>();
            c.LocalizeOnEnable = false;
            c.Validate(); // collects child Button/Toggle/Text with role 0 (not Images)
            c.Buttons.Find(r => r.Button == button).Role = Main;
            c.Toggles.Find(r => r.Toggle == toggle).Role = Main;
            var textRef = c.Texts.Find(r => r.Text == text);
            textRef.Role = Main;
            textRef.Localize = false;
            c.Images.Add(new ImageReference { Role = Main, Image = image });
            c.States = new List<StateReference>
            {
                State(On, new StateDescription { Type = StateDescriptionTargetType.GameObject, GameObject = target, GameObjectIsActive = true }),
                State(Off, new StateDescription { Type = StateDescriptionTargetType.GameObject, GameObject = target, GameObjectIsActive = false }),
                State(Anim, new StateDescription
                {
                    Type = StateDescriptionTargetType.Animation, AnimationImpactType = AnimationImpactType.StartAnimation,
                    AnimationClip = clip, AnimationTarget = target,
                }),
            };
            // Update() also processes the initial state; a code-built component must not leave it incomplete.
            typeof(StatefulComponent).GetField("_initialState", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(c, State(-1));

            editorLoopFinished = false;
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            Object.DestroyImmediate(root);
            foreach (var o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        void OnLog(string message, string stackTrace, LogType type)
        {
            if (message == EditorLoopLog) editorLoopFinished = true;
        }

        T Child<T>(string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root.transform);
            var existing = go.GetComponent<T>(); // RectTransform for T = Transform
            return existing != null ? existing : go.AddComponent<T>();
        }

        static StateReference State(int role, params StateDescription[] description) =>
            new StateReference { Role = role, NodeData = new NodeData(), Description = new List<StateDescription>(description) };

        Sprite NewSprite()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            created.Add(sprite);
            return sprite;
        }

        UniTask EditorLoopFinished() =>
            UniTask.WaitUntil(() => editorLoopFinished).Timeout(TimeSpan.FromSeconds(10), DelayType.Realtime);

        [Test]
        public void OnClickAsObservable_IntRole_EmitsOnClick()
        {
            var clicks = 0;
            using (c.OnClickAsObservable(Main).Subscribe(_ => clicks++))
                button.onClick.Invoke();
            Assert.AreEqual(1, clicks);
        }

        [Test]
        public void OnClickAsObservable_EnumRole_EmitsOnClick()
        {
            var clicks = 0;
            using (c.OnClickAsObservable(TestRole.Main).Subscribe(_ => clicks++))
                button.onClick.Invoke();
            Assert.AreEqual(1, clicks);
        }

        [Test]
        public void OnToggleAsObservable_EmitsOnChangeOnly_AndGetToggleByRoleFindsToggle()
        {
            // StatefulUI 1.0.8 GetItem<ToggleReference> always returns null; the adapter must not.
            Assert.AreSame(toggle, c.GetToggleByRole(Main));
            Assert.AreSame(toggle, c.GetToggleByRole(TestRole.Main));

            var start = toggle.isOn;
            var values = new List<bool>();
            using (c.OnToggleAsObservable(Main).Subscribe(values.Add))
                toggle.isOn = !start;
            using (c.OnToggleAsObservable(TestRole.Main).Subscribe(values.Add))
                toggle.isOn = start;

            CollectionAssert.AreEqual(new[] { !start, start }, values, "one value per change, none on subscribe");
        }

        [Test]
        public void SetTextByRole_IntAndEnum_SetText()
        {
            c.SetTextByRole(Main, 42);
            Assert.AreEqual("42", text.text);
            c.SetTextByRole(TestRole.Main, "Potion");
            Assert.AreEqual("Potion", text.text);
        }

        [Test]
        public void SetImageByRole_IntAndEnum_SetSprite()
        {
            var a = NewSprite();
            var b = NewSprite();
            c.SetImageByRole(Main, a);
            Assert.AreSame(a, image.sprite);
            c.SetImageByRole(TestRole.Main, b);
            Assert.AreSame(b, image.sprite);
        }

        [Test]
        public void SetStateAsync_GameObjectState_AppliesAndCompletesSynchronously()
        {
            target.SetActive(false);
            var task = c.SetStateAsync(On);
            Assert.AreEqual(UniTaskStatus.Succeeded, task.Status);
            Assert.IsTrue(target.activeSelf);

            task = c.SetStateAsync(TestRole.Second);
            Assert.AreEqual(UniTaskStatus.Succeeded, task.Status);
            Assert.IsFalse(target.activeSelf);
        }

        [Test]
        public void SetStateAsync_AlreadyCancelled_ThrowsWithoutApplying()
        {
            target.SetActive(false);
            var cts = new CancellationTokenSource();
            cts.Cancel();

            var task = c.SetStateAsync(On, cts.Token);

            Assert.AreEqual(UniTaskStatus.Canceled, task.Status);
            Assert.Catch<OperationCanceledException>(() => task.GetAwaiter().GetResult());
            Assert.IsFalse(target.activeSelf, "state not applied");
        }

        [UnityTest]
        public IEnumerator SetStateAsync_AnimationState_WaitsClipLengthInRealtime() => UniTask.ToCoroutine(async () =>
        {
            LogAssert.Expect(LogType.Log, EditorLoopLog);
            var elapsed = Stopwatch.StartNew();

            var task = c.SetStateAsync(Anim);
            Assert.IsFalse(task.Status.IsCompleted(), "waits for the non-looping clip");
            await task;

            Assert.GreaterOrEqual(elapsed.Elapsed.TotalSeconds, clip.length - 0.02);
            await EditorLoopFinished();
        });

        [UnityTest]
        public IEnumerator SetStateAsync_CancelDuringAnimation_Throws() => UniTask.ToCoroutine(async () =>
        {
            LogAssert.Expect(LogType.Log, EditorLoopLog);
            var cts = new CancellationTokenSource();

            var task = c.SetStateAsync(Anim, cts.Token);
            cts.Cancel();

            try
            {
                await task;
                Assert.Fail("expected OperationCanceledException");
            }
            catch (OperationCanceledException) { }
            await EditorLoopFinished();
        });

        [Test]
        public void MissingRole_EveryMethodThrows()
        {
            Assert.Throws<InvalidOperationException>(() => c.OnClickAsObservable(Missing));
            Assert.Throws<InvalidOperationException>(() => c.OnClickAsObservable((TestRole)Missing));
            Assert.Throws<InvalidOperationException>(() => c.OnToggleAsObservable(Missing));
            Assert.Throws<InvalidOperationException>(() => c.GetToggleByRole(Missing));
            Assert.Throws<InvalidOperationException>(() => c.SetTextByRole(Missing, "x"));
            Assert.Throws<InvalidOperationException>(() => c.SetImageByRole(Missing, null));
            Assert.Throws<InvalidOperationException>(() => c.SetStateAsync(Missing).GetAwaiter().GetResult());
            LogAssert.NoUnexpectedReceived();
        }
    }

    public class ItemDetailPopupPrefabTests
    {
        const string Path = "Assets/UIFramework/Samples/Prefabs/ItemDetailPopup.prefab";

        static string NameOf<T>(List<T> list, int role, Func<T, int> roleOf, Func<T, Object> target)
        {
            var matches = list.FindAll(r => roleOf(r) == role);
            Assert.AreEqual(1, matches.Count, typeof(T).Name + " role " + role);
            return target(matches[0]).name;
        }

        [Test]
        public void ItemDetailPopupPrefab_StatefulComponentMatchesItemDetailRoles()
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            var c = prefab.GetComponent<StatefulComponent>();
            Assert.IsNotNull(c, "StatefulComponent on the root");
            Assert.AreSame(c, new UnityEditor.SerializedObject(prefab.GetComponent<ItemDetailPopupView>()).FindProperty("stateful").objectReferenceValue);
            Assert.IsFalse(c.LocalizeOnEnable, "no localization pass over the texts");

            Assert.AreEqual("NameText", NameOf(c.Texts, ItemDetailRoles.Texts.Name, r => r.Role, r => r.Text));
            Assert.AreEqual("QuantityText", NameOf(c.Texts, ItemDetailRoles.Texts.Quantity, r => r.Role, r => r.Text));
            Assert.IsTrue(c.Texts.TrueForAll(r => !r.Localize));
            Assert.AreEqual("DeleteButton", NameOf(c.Buttons, ItemDetailRoles.Buttons.Delete, r => r.Role, r => r.Button));
            Assert.AreEqual("CloseButton", NameOf(c.Buttons, ItemDetailRoles.Buttons.Close, r => r.Role, r => r.Button));
            Assert.AreEqual("FavoriteToggle", NameOf(c.Toggles, ItemDetailRoles.Toggles.Favorite, r => r.Role, r => r.Toggle));

            foreach (var (role, active) in new[] { (ItemDetailRoles.States.Favorite, true), (ItemDetailRoles.States.NotFavorite, false) })
            {
                var state = c.States.Find(s => s.Role == role);
                Assert.IsNotNull(state, "state " + role);
                Assert.AreEqual(1, state.Description.Count);
                Assert.AreEqual(StateDescriptionTargetType.GameObject, state.Description[0].Type);
                Assert.AreEqual("FavoriteStar", state.Description[0].GameObject.name);
                Assert.AreEqual(active, state.Description[0].GameObjectIsActive);
            }
        }
    }
}
