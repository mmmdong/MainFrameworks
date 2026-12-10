using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using R3;
using UIFramework.Samples;
using UnityEngine.TestTools;

namespace UIFramework.Tests
{
    public class PresenterTests
    {
        TestRig rig;

        [SetUp]
        public void SetUp()
        {
            rig = new TestRig(b =>
            {
                b.RegisterView<IInventoryScreenView, InventoryScreenPresenter>(); // left unmapped in the loader: the open never completes
                b.RegisterView<IConfirmPopupView, ConfirmPopupPresenter>();
            });
            rig.Loader.Map<IConfirmPopupView, FakeConfirmPopupView>();
        }

        [TearDown]
        public void TearDown() => rig.Dispose();

        [Test]
        public void HomeScreenPresenter_ShowsModelCount_AndRequestsInventoryOnClick()
        {
            var view = new FakeHomeScreenView();
            var model = new InventoryModel();
            var presenter = new HomeScreenPresenter(view, model, rig.Navigator);

            presenter.Initialize();
            CollectionAssert.AreEqual(new[] { 1000 }, view.Counts);
            model.Add();
            CollectionAssert.AreEqual(new[] { 1000, 1001 }, view.Counts);

            view.ClickOpenInventory();
            CollectionAssert.AreEqual(new[] { typeof(IInventoryScreenView) }, rig.Loader.Requested);

            presenter.Dispose();
            model.Add();
            view.ClickOpenInventory();
            CollectionAssert.AreEqual(new[] { 1000, 1001 }, view.Counts, "no view call after Dispose");
            Assert.AreEqual(1, rig.Loader.Requested.Count, "no navigation after Dispose");
        }

        [Test]
        public void InventoryScreenPresenter_Add_ScrollsToNewItemAndPlaysEffectOnce()
        {
            var view = new FakeInventoryScreenView();
            var model = new InventoryModel();
            var presenter = new InventoryScreenPresenter(view, model, rig.Navigator);
            presenter.Initialize();

            view.ClickAdd();

            Assert.AreEqual(1, view.AddEffects);
            CollectionAssert.AreEqual(new[] { model.Items.Count - 1 }, view.ScrolledTo);
            presenter.Dispose();
        }

        [UnityTest]
        public IEnumerator ConfirmPopup_Yes_ReturnsTrue() => UniTask.ToCoroutine(async () =>
        {
            var task = rig.Navigator.ShowPopupAsync<IConfirmPopupView, string, bool>("Delete Item 7?");
            var view = rig.Loader.Created[0].GetComponent<FakeConfirmPopupView>();
            Assert.AreEqual("Delete Item 7?", view.Message);

            view.ClickYes();

            Assert.IsTrue(await task);
            Assert.AreEqual(0, rig.Navigator.PopupCount);
        });

        [UnityTest]
        public IEnumerator ConfirmPopup_Back_ReturnsFalse() => UniTask.ToCoroutine(async () =>
        {
            var task = rig.Navigator.ShowPopupAsync<IConfirmPopupView, string, bool>("Delete Item 7?");
            Assert.AreEqual(1, rig.Navigator.PopupCount);

            Assert.IsTrue(await rig.Navigator.BackAsync());

            Assert.IsFalse(await task);
            Assert.AreEqual(0, rig.Navigator.PopupCount);
        });

        [Test]
        public void ViewContracts_ExposeOnlyObservablesAndDisplayMethods()
        {
            var contracts = typeof(InventoryModel).Assembly.GetTypes()
                .Where(t => t.IsInterface && typeof(IView).IsAssignableFrom(t))
                .ToArray();
            CollectionAssert.AreEquivalent(
                new[] { typeof(IHomeScreenView), typeof(IInventoryScreenView), typeof(IItemDetailPopupView), typeof(IConfirmPopupView) },
                contracts);

            var listParameters = new List<string>();
            foreach (var contract in contracts)
            {
                foreach (var property in contract.GetProperties())
                {
                    var where = contract.Name + "." + property.Name;
                    Assert.IsTrue(property.PropertyType.IsConstructedGenericType
                        && property.PropertyType.GetGenericTypeDefinition() == typeof(Observable<>), where + " must be an Observable<>");
                    AssertNoModel(property.PropertyType, where);
                }

                foreach (var method in contract.GetMethods().Where(m => !m.IsSpecialName))
                {
                    var where = contract.Name + "." + method.Name;
                    Assert.IsTrue(method.ReturnType == typeof(void) || method.ReturnType == typeof(IDisposable), where + " must return void or IDisposable");
                    AssertNoModel(method.ReturnType, where);
                    foreach (var parameter in method.GetParameters())
                    {
                        AssertNoModel(parameter.ParameterType, where);
                        if (parameter.ParameterType.IsGenericType && parameter.ParameterType.GetGenericTypeDefinition() == typeof(ReactiveList<>))
                            listParameters.Add(where + "(" + parameter.ParameterType.GetGenericArguments()[0].Name + ")");
                    }
                }
            }

            CollectionAssert.AreEqual(new[] { "IInventoryScreenView.BindItems(ItemData)" }, listParameters,
                "BindItems(ReactiveList<ItemData>) is the single documented Passive View exception");
        }

        static void AssertNoModel(Type type, string where)
        {
            Assert.IsFalse(type.Name.EndsWith("Model", StringComparison.Ordinal), where + " exposes " + type.Name);
            if (type.HasElementType) AssertNoModel(type.GetElementType(), where);
            if (type.IsGenericType)
                foreach (var argument in type.GetGenericArguments()) AssertNoModel(argument, where);
        }
    }
}
