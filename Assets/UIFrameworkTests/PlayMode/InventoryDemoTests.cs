using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Coffee.UIExtensions;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UIFramework.Samples;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace UIFramework.Tests
{
    /// <summary>The MCP-built InventoryDemo scene end to end: real LifetimeScope, registry loader, GPM list and UI/Cancel.</summary>
    public class InventoryDemoTests
    {
        const string ScenePath = "Assets/UIFramework/Samples/InventoryDemo.unity";

        Scene scene;
        InventoryLifetimeScope scope;
        InputOverride input;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            input?.Dispose();
            input = null;
            if (scope != null) scope.DisposeCore(); // container (Navigator.Dispose) before the scene's objects are destroyed
            scope = null;
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            scene = default;
        }

        static UniTask Frames() => UniTask.DelayFrame(2);

        [UnityTest]
        public IEnumerator InventoryDemo_FullFlow_BackAtEveryStep() => UniTask.ToCoroutine(async () =>
        {
            input = new InputOverride();
#if UNITY_EDITOR
            await UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Additive));
#else
            throw new NotSupportedException("The demo scene is loaded by asset path (editor only).");
#endif
            scene = SceneManager.GetSceneByPath(ScenePath);
            Assert.IsTrue(scene.isLoaded);
            Assert.IsTrue(Object.FindAnyObjectByType<StandaloneInputModule>() == null, "no legacy StandaloneInputModule");

            scope = Object.FindAnyObjectByType<InventoryLifetimeScope>();
            var model = scope.Container.Resolve<InventoryModel>();
            var nav = scope.Container.Resolve<Navigator>();
            for (var i = 0; i < 60 && nav.ScreenCount == 0; i++) await UniTask.NextFrame();
            Assert.AreEqual(1, nav.ScreenCount, "entry point pushed Home");
            var home = Object.FindAnyObjectByType<HomeScreenView>();

            // Escape on the root screen is a no-op.
            input.PressEscape();
            await Frames();
            Assert.AreEqual(1, nav.ScreenCount);
            Assert.IsTrue(home.gameObject.activeSelf);

            PlayModeRig.Click("OpenInventoryButton");
            await Frames();
            var inventory = Object.FindAnyObjectByType<InventoryScreenView>();
            Assert.AreEqual(2, nav.ScreenCount);
            Assert.IsTrue(inventory.gameObject.activeSelf);
            Assert.IsFalse(home.gameObject.activeSelf);
            Assert.That(inventory.GetComponentsInChildren<ListItem>(true).Length, Is.InRange(1, 99), "only viewport items are instantiated");
            Assert.AreEqual(1000, model.Items.Count);

            // Asserted synchronously: UIParticleRenderer stops the short burst a few frames later.
            var addEffect = inventory.GetComponentInChildren<UIParticle>(true).particles.Single();
            Assert.IsTrue(addEffect.isStopped, "Add burst idle before the click");
            PlayModeRig.Click("AddButton");
            Assert.IsFalse(addEffect.isStopped, "Add click -> presenter -> PlayAddEffect -> UIParticle.Play");
            await Frames();
            Assert.AreEqual(1001, model.Items.Count);
            PlayModeRig.Click("RemoveButton");
            await Frames();
            Assert.AreEqual(1000, model.Items.Count);

            ClickVisibleItem(inventory);
            await Frames();
            Assert.AreEqual(1, nav.PopupCount, "item click opened the detail popup");
            var detail = Object.FindAnyObjectByType<ItemDetailPopupView>();

            // Modality: a full-stretch raycast-blocking root that is the first hit over the screen's Add button.
            var root = (RectTransform)detail.transform;
            Assert.AreEqual(Vector2.zero, root.anchorMin);
            Assert.AreEqual(Vector2.one, root.anchorMax);
            Assert.AreEqual(Vector2.zero, root.offsetMin);
            Assert.AreEqual(Vector2.zero, root.offsetMax);
            Assert.IsTrue(detail.GetComponent<Image>().raycastTarget);
            var addButton = GameObject.Find("AddButton");
            var pointer = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, addButton.transform.position) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, "raycast hit nothing");
            Assert.IsTrue(hits.Exists(h => h.gameObject == addButton), "the point is over the Add button");
            Assert.IsTrue(hits[0].gameObject.transform.IsChildOf(detail.transform), "first hit '" + hits[0].gameObject.name + "' is outside the popup");

            input.PressEscape();
            await Frames();
            Assert.AreEqual(0, nav.PopupCount, "Escape closed the detail popup");

            ClickVisibleItem(inventory);
            await Frames();
            Assert.AreEqual(1, nav.PopupCount);
            Assert.AreSame(detail, Object.FindAnyObjectByType<ItemDetailPopupView>(), "same pooled instance");

            PlayModeRig.Click("DeleteButton");
            await Frames();
            Assert.AreEqual(2, nav.PopupCount, "confirm opened over the detail popup");
            input.PressEscape();
            await Frames();
            Assert.AreEqual(1, nav.PopupCount, "Escape closed only the confirm");
            Assert.AreEqual(1000, model.Items.Count, "Back on confirm deletes nothing");

            PlayModeRig.Click("DeleteButton");
            await Frames();
            Assert.AreEqual(2, nav.PopupCount);
            PlayModeRig.Click("YesButton");
            await Frames();
            Assert.AreEqual(999, model.Items.Count);
            Assert.AreEqual(0, nav.PopupCount);

            input.PressEscape();
            await Frames();
            Assert.AreEqual(1, nav.ScreenCount);
            Assert.IsTrue(home.gameObject.activeSelf);
            StringAssert.Contains("999", GameObject.Find("CountText").GetComponent<Text>().text);
        });

        static void ClickVisibleItem(InventoryScreenView inventory)
        {
            var visible = inventory.GetComponentsInChildren<ListItem>(false);
            Assert.IsNotEmpty(visible, "no visible list item");
            visible[0].GetComponent<Button>().onClick.Invoke();
        }
    }
}
