using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using R3;
using UIFramework.Samples;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace UIFramework.Tests
{
    /// <summary>Registry loader, pooling and BackInput against the MCP-built sample prefabs and the real presenters.</summary>
    public class SampleNavigationTests
    {
        interface IUnknownView : IPopupView { }

        GameObject rig;
        UILayers layers;
        IObjectResolver container;
        InputOverride input;
        DefaultInputActions actions;
        BackInput back;

        [SetUp]
        public void SetUp()
        {
            (rig, layers) = PlayModeRig.CreateLayers();
            container = PlayModeRig.BuildContainer(PlayModeRig.LoadSampleRegistry(), layers);
        }

        [TearDown]
        public void TearDown()
        {
            back?.Dispose();
            actions?.Dispose();
            input?.Dispose();
            back = null;
            actions = null;
            input = null;
            container.Dispose(); // LIFO: Navigator.Dispose, then the loader's pools, before the rig goes
            Object.Destroy(rig);
        }

        IViewLoader Loader => container.Resolve<IViewLoader>();
        Navigator Navigator => container.Resolve<Navigator>();

        [UnityTest]
        public IEnumerator RegistryLoader_LoadsPrefabByViewInterface() => UniTask.ToCoroutine(async () =>
        {
            var go = await Loader.LoadAsync(typeof(IConfirmPopupView), layers.Popups, default);

            Assert.IsNotNull(go.GetComponent<ConfirmPopupView>());
            Assert.AreSame(layers.Popups, go.transform.parent);
            Assert.Throws<InvalidOperationException>(() => Loader.LoadAsync(typeof(IUnknownView), layers.Popups, default));
            Loader.Release(typeof(IConfirmPopupView), go);
        });

        [UnityTest]
        public IEnumerator RegistryLoader_DestroysNonPooled_ReusesPooledUpToMaxSize() => UniTask.ToCoroutine(async () =>
        {
            var confirm = await Loader.LoadAsync(typeof(IConfirmPopupView), layers.Popups, default);
            Loader.Release(typeof(IConfirmPopupView), confirm);
            Assert.IsFalse(confirm.activeSelf, "non-pooled: inactive immediately");
            await UniTask.NextFrame();
            Assert.IsTrue(confirm == null, "non-pooled: destroyed one frame later");

            var detail = typeof(IItemDetailPopupView);
            var a = await Loader.LoadAsync(detail, layers.Popups, default);
            Loader.Release(detail, a);
            Assert.IsFalse(a.activeSelf, "pooled: inactive in the pool");
            var b = await Loader.LoadAsync(detail, layers.Popups, default);
            Assert.AreSame(a, b, "pooled instance reused");
            Assert.IsTrue(b.activeSelf);

            var c = await Loader.LoadAsync(detail, layers.Popups, default);
            var d = await Loader.LoadAsync(detail, layers.Popups, default);
            Assert.AreNotSame(c, d);
            Loader.Release(detail, c);
            Loader.Release(detail, d);
            await UniTask.NextFrame();
            Assert.AreEqual(1, new[] { c, d }.Count(g => g == null), "maxSize 1: one released instance kept, the other destroyed");
            Loader.Release(detail, b);

            Object.Destroy(new[] { c, d }.Single(g => g != null)); // dies while pooled, e.g. with its parent
            await UniTask.NextFrame();
            var fresh = await Loader.LoadAsync(detail, layers.Popups, default);
            Assert.IsTrue(fresh != null && fresh.activeSelf, "a destroyed pooled instance is skipped");
            Loader.Release(detail, fresh);
        });

        [UnityTest]
        public IEnumerator PooledItemDetail_ReopenShowsOnlyNewPresenterState() => UniTask.ToCoroutine(async () =>
        {
            var nav = Navigator;
            var model = container.Resolve<InventoryModel>();
            var itemA = model.Items[0];
            var itemB = model.Items[1];

            var first = nav.ShowPopupAsync<IItemDetailPopupView, ItemData, Unit>(itemA);
            var viewA = layers.Popups.GetComponentInChildren<ItemDetailPopupView>();
            var star = viewA.transform.Find("Panel/FavoriteStar").gameObject; // StatefulUI Favorite/NotFavorite states
            Assert.AreEqual(itemA.Favorite, star.activeSelf, "star shows A's model value");
            var toggleA = PlayModeRig.Find<Toggle>("FavoriteToggle");
            toggleA.isOn = true;
            Assert.IsTrue(star.activeSelf, "star follows the toggle on");
            toggleA.isOn = false;
            Assert.IsFalse(star.activeSelf, "star follows the toggle off");
            toggleA.isOn = true;
            Assert.IsTrue(model.Items[0].Favorite, "toggle reached the model for A");
            Assert.IsTrue(await nav.BackAsync());
            await first;

            var second = nav.ShowPopupAsync<IItemDetailPopupView, ItemData, Unit>(itemB);
            Assert.AreSame(viewA, layers.Popups.GetComponentInChildren<ItemDetailPopupView>(), "same pooled instance");
            Assert.AreEqual(itemB.Name, PlayModeRig.Find<Text>("NameText").text);
            Assert.AreEqual("Quantity: " + itemB.Quantity, PlayModeRig.Find<Text>("QuantityText").text);
            var toggle = PlayModeRig.Find<Toggle>("FavoriteToggle");
            Assert.IsFalse(toggle.isOn, "no leftover toggle state");
            Assert.IsFalse(star.activeSelf, "no leftover star state");

            var changes = new List<ListChange<ItemData>>();
            using (model.Items.Changes.Subscribe(changes.Add))
                toggle.isOn = true;
            Assert.AreEqual(1, changes.Count, "exactly one change: A's presenter subscription is gone");
            Assert.AreEqual(ListChangeKind.Replace, changes[0].Kind);
            Assert.AreEqual(itemB.Id, changes[0].Item.Id);

            Assert.IsTrue(await nav.BackAsync());
            await second;
        });

        [UnityTest]
        public IEnumerator BackInput_UICancel_ClosesTopPopupWithDefaultResult() => UniTask.ToCoroutine(async () =>
        {
            input = new InputOverride();
            actions = new DefaultInputActions();
            var nav = Navigator;
            back = new BackInput(actions.UI.Cancel, nav);
            back.Initialize();

            var result = nav.ShowPopupAsync<IConfirmPopupView, string, bool>("Delete?");
            Assert.AreEqual(1, nav.PopupCount);

            input.PressEscape();

            Assert.AreEqual(0, nav.PopupCount, "UI/Cancel closed the popup");
            Assert.IsFalse(await result);
        });
    }
}
