using System;
using System.Collections;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace UIFramework.Tests
{
    public class NavigatorTests
    {
        TestRig rig;
        Navigator nav;
        FakeViewLoader loader;
        Counter counter;

        [SetUp]
        public void SetUp()
        {
            rig = new TestRig(b =>
            {
                b.RegisterView<ITestScreenView, CountingScreenPresenter>();
                b.RegisterView<ITestPopupView, CountingPopupPresenter>();
            });
            rig.Loader.Map<ITestScreenView, TestScreenView>().Map<ITestPopupView, TestPopupView>();
            nav = rig.Navigator;
            loader = rig.Loader;
            counter = rig.Counter;
        }

        [TearDown]
        public void TearDown() => rig.Dispose();

        static async UniTask<Exception> Catch(UniTask task)
        {
            try { await task; return null; }
            catch (Exception e) { return e; }
        }

        static async UniTask<Exception> Catch<T>(UniTask<T> task)
        {
            try { await task; return null; }
            catch (Exception e) { return e; }
        }

        [UnityTest]
        public IEnumerator Push_Push_Pop_HidesPrevious_ShowsAgain_ReleasesTop() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var a = loader.Created[0];
            Assert.AreSame(rig.Screens.transform, a.transform.parent);
            Assert.IsTrue(a.activeSelf);

            await nav.PushAsync<ITestScreenView>();
            var b = loader.Created[1];
            Assert.AreEqual(2, nav.ScreenCount);
            Assert.IsFalse(a.activeSelf, "previous screen hidden");
            Assert.IsTrue(b.activeSelf);

            await nav.PopAsync();
            Assert.AreEqual(1, nav.ScreenCount);
            Assert.IsTrue(a.activeSelf, "previous screen shown again");
            Assert.IsTrue(loader.WasReleased(b));
            Assert.IsFalse(loader.WasReleased(a));
            Assert.IsTrue(b == null, "released top destroyed");
        });

        [UnityTest]
        public IEnumerator Open_ResolvesPresenterInChildScope_WithViewAndRootServices() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var first = counter.Last as CountingScreenPresenter;
            Assert.IsNotNull(first, "plain C# presenter resolved");
            Assert.AreSame(loader.Created[0].GetComponent<TestScreenView>(), first.View, "view injected");
            Assert.AreSame(counter, first.Counter, "root service injected");
            Assert.AreEqual(1, counter.Initialized);
            Assert.IsFalse(rig.Container.TryResolve(typeof(CountingScreenPresenter), out _), "presenter lives only in the child scope");
            Assert.IsFalse(rig.Container.TryResolve(typeof(ITestScreenView), out _), "view lives only in the child scope");

            await nav.PushAsync<ITestScreenView>();
            var second = (CountingScreenPresenter)counter.Last;
            Assert.AreNotSame(first, second, "new presenter per open");
            Assert.AreSame(loader.Created[1].GetComponent<TestScreenView>(), second.View);
            Assert.AreEqual(2, counter.Initialized);
        });

        [UnityTest]
        public IEnumerator Pop_DisposesPresenter_NoSubscriptionFiresAfter() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            await nav.PushAsync<ITestScreenView>();
            var top = loader.Created[1].GetComponent<TestScreenView>();
            top.Click();
            Assert.AreEqual(1, counter.Clicks);

            await nav.PopAsync();
            Assert.AreEqual(1, counter.Disposed);
            top.Click();
            Assert.AreEqual(1, counter.Clicks, "no subscription fires after Pop");
        });

        [UnityTest]
        public IEnumerator BackOnPopup_DisposesPresenter_NoSubscriptionFiresAfter() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var popup = nav.ShowPopupAsync<ITestPopupView, int>();
            var view = loader.Created[1].GetComponent<TestPopupView>();
            Assert.AreEqual(1, nav.PopupCount);

            Assert.IsTrue(await nav.BackAsync());
            Assert.AreEqual(0, nav.PopupCount);
            Assert.AreEqual(1, counter.Disposed);
            Assert.AreEqual(0, await popup);

            view.Submit(7);
            Assert.AreEqual(0, counter.Clicks, "no subscription fires after Back");
        });

        [UnityTest]
        public IEnumerator Back_ClosesTopPopupFirst_ThenPopsScreen_RootNoOpReturnsFalse() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            await nav.PushAsync<ITestScreenView>();
            var a = loader.Created[0];
            var b = loader.Created[1];
            var popup = nav.ShowPopupAsync<ITestPopupView, int>();

            Assert.IsTrue(await nav.BackAsync());
            Assert.AreEqual(0, nav.PopupCount);
            Assert.AreEqual(2, nav.ScreenCount, "popup closed first");
            Assert.IsTrue(b.activeSelf);
            Assert.AreEqual(0, await popup);

            Assert.IsTrue(await nav.BackAsync());
            Assert.AreEqual(1, nav.ScreenCount);
            Assert.IsTrue(a.activeSelf);

            Assert.IsFalse(await nav.BackAsync(), "root is a no-op");
            Assert.AreEqual(1, nav.ScreenCount);
            Assert.IsTrue(a.activeSelf);
        });

        [UnityTest]
        public IEnumerator Popup_ParentedToPopupLayer_LastSibling_TopScreenStaysActive() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var screen = loader.Created[0];
            new GameObject("Other").transform.SetParent(rig.Popups.transform, false);

            var first = nav.ShowPopupAsync<ITestPopupView, int>();
            var p1 = loader.Created[1];
            Assert.AreSame(rig.Popups.transform, p1.transform.parent);
            Assert.AreEqual(rig.Popups.transform.childCount - 1, p1.transform.GetSiblingIndex(), "last sibling");
            Assert.IsTrue(p1.activeSelf);
            Assert.IsTrue(screen.activeSelf, "screen under a popup stays active");

            var second = nav.ShowPopupAsync<ITestPopupView, int>();
            var p2 = loader.Created[2];
            Assert.AreSame(rig.Popups.transform, p2.transform.parent);
            Assert.AreEqual(rig.Popups.transform.childCount - 1, p2.transform.GetSiblingIndex(), "last sibling");
            Assert.IsTrue(screen.activeSelf);
            Assert.AreEqual(2, nav.PopupCount);

            Assert.IsTrue(await nav.BackAsync());
            Assert.IsTrue(await nav.BackAsync());
            Assert.AreEqual(0, await second);
            Assert.AreEqual(0, await first);
            Assert.AreEqual(0, nav.PopupCount);
        });

        [UnityTest]
        public IEnumerator ShowPopup_ReturnsResultCompletedByPresenter() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var popup = nav.ShowPopupAsync<ITestPopupView, int>();
            var go = loader.Created[1];

            go.GetComponent<TestPopupView>().Submit(42);
            Assert.AreEqual(42, await popup);
            Assert.AreEqual(0, nav.PopupCount);
            Assert.AreEqual(1, counter.Disposed);
            Assert.IsTrue(loader.WasReleased(go));
        });

        [UnityTest]
        public IEnumerator ShowPopup_ClosedByBack_ReturnsDefault() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var popup = nav.ShowPopupAsync<ITestPopupView, int>();
            var go = loader.Created[1];

            Assert.IsTrue(await nav.BackAsync());
            Assert.AreEqual(default(int), await popup);
            Assert.AreEqual(0, counter.Clicks, "the presenter never completed it");
            Assert.IsTrue(loader.WasReleased(go));
        });

        [UnityTest]
        public IEnumerator Push_CancelledWhileLoading_NoViewNoPresenter_PreviousScreenStillActive() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var a = loader.Created[0];
            loader.Gate = new UniTaskCompletionSource();
            var cts = new CancellationTokenSource();

            var push = nav.PushAsync<ITestScreenView>(cts.Token);
            Assert.AreEqual(2, loader.Requested.Count, "load started");
            cts.Cancel();
            Assert.IsInstanceOf<OperationCanceledException>(await Catch(push));

            loader.Gate.TrySetResult();
            Assert.AreEqual(1, loader.Created.Count, "no view");
            Assert.AreEqual(1, counter.Constructed, "no presenter");
            Assert.AreEqual(1, nav.ScreenCount);
            Assert.IsTrue(a.activeSelf, "previous screen still active");
        });

        [UnityTest]
        public IEnumerator Push_LoaderReturnsAfterCancel_InstanceReleased_NoPresenter_PreviousScreenStillActive() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var a = loader.Created[0];
            loader.Gate = new UniTaskCompletionSource();
            loader.IgnoreCancellation = true;
            var cts = new CancellationTokenSource();

            var push = nav.PushAsync<ITestScreenView>(cts.Token);
            cts.Cancel();
            Assert.AreEqual(UniTaskStatus.Pending, push.Status, "loader ignores ct");

            loader.Gate.TrySetResult();
            Assert.IsInstanceOf<OperationCanceledException>(await Catch(push));
            Assert.AreEqual(2, loader.Created.Count, "late instance was created");
            var late = loader.Created[1];
            Assert.IsTrue(loader.WasReleased(late), "late instance released");
            Assert.IsTrue(late == null);
            Assert.AreEqual(1, counter.Constructed, "no presenter");
            Assert.AreEqual(1, nav.ScreenCount);
            Assert.IsTrue(a.activeSelf, "previous screen still active");
        });

        [UnityTest]
        public IEnumerator ShowPopup_CancelledWhileOpen_ClosesAndThrowsOCE() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var screen = loader.Created[0];
            var cts = new CancellationTokenSource();
            var popup = nav.ShowPopupAsync<ITestPopupView, int>(cts.Token);
            var go = loader.Created[1];
            Assert.AreEqual(1, nav.PopupCount);

            cts.Cancel();
            Assert.IsInstanceOf<OperationCanceledException>(await Catch(popup));
            Assert.AreEqual(0, nav.PopupCount);
            Assert.AreEqual(1, counter.Disposed);
            Assert.IsTrue(loader.WasReleased(go));
            Assert.IsTrue(screen.activeSelf);
        });

        [UnityTest]
        public IEnumerator Back_WhileOpenPending_ReturnsFalse_PopupThenOpensOverSameScreen() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            await nav.PushAsync<ITestScreenView>();
            var b = loader.Created[1];
            loader.Gate = new UniTaskCompletionSource();

            var popup = nav.ShowPopupAsync<ITestPopupView, int>();
            Assert.IsFalse(await nav.BackAsync(), "Back ignored while an open is pending");
            Assert.AreEqual(2, nav.ScreenCount);
            Assert.IsTrue(b.activeSelf);

            loader.Gate.TrySetResult();
            Assert.AreEqual(1, nav.PopupCount, "popup opened");
            Assert.IsTrue(b.activeSelf, "over the same screen");

            Assert.IsTrue(await nav.BackAsync());
            Assert.AreEqual(0, nav.PopupCount);
            Assert.AreEqual(2, nav.ScreenCount);
            Assert.AreEqual(0, await popup);
        });

        [UnityTest]
        public IEnumerator Dispose_WithScreenAndTwoPopups_DisposesAll_CancelsAwaiters_ThenThrowsObjectDisposed() => UniTask.ToCoroutine(async () =>
        {
            await nav.PushAsync<ITestScreenView>();
            var first = nav.ShowPopupAsync<ITestPopupView, int>();
            var second = nav.ShowPopupAsync<ITestPopupView, int>();
            Assert.AreEqual(2, nav.PopupCount);

            nav.Dispose();
            Assert.AreEqual(3, counter.Disposed);
            Assert.AreEqual(3, loader.Released.Count);
            Assert.AreEqual(0, nav.ScreenCount);
            Assert.AreEqual(0, nav.PopupCount);
            Assert.IsInstanceOf<OperationCanceledException>(await Catch(first));
            Assert.IsInstanceOf<OperationCanceledException>(await Catch(second));

            Assert.IsInstanceOf<ObjectDisposedException>(await Catch(nav.PushAsync<ITestScreenView>()));
        });
    }
}
