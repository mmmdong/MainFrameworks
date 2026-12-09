using System;
using System.Collections;
using System.Linq;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using R3;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UIFramework.Tests
{
    public class ListViewTests
    {
        GameObject canvas;
        RectTransform content;
        ListView<int> view;
        IDisposable binding;

        [SetUp]
        public void SetUp()
        {
            var rig = PlayModeRig.CreateScroll();
            canvas = rig.Canvas;
            content = rig.Content;
            view = new ListView<int>(rig.Scroll);
        }

        [TearDown]
        public void TearDown()
        {
            binding?.Dispose();
            binding = null;
            view.Dispose();
            Object.Destroy(canvas);
        }

        static UniTask Frames() => UniTask.DelayFrame(2);

        static ReactiveList<int> Range(int count)
        {
            var list = new ReactiveList<int>();
            for (var i = 0; i < count; i++) list.Add(i);
            return list;
        }

        ListItem[] AllItems() => content.GetComponentsInChildren<ListItem>(true);
        TestIntItemView[] ActiveItems() => content.GetComponentsInChildren<TestIntItemView>(false);
        float Height => content.rect.height;

        [UnityTest]
        public IEnumerator Bind1000_OnlyViewportItemsCreated_ContentSizedFor1000() => UniTask.ToCoroutine(async () =>
        {
            binding = view.Bind(Range(1000));
            await Frames();

            Assert.That(AllItems().Length, Is.InRange(1, 30), "only viewport items are instantiated");
            Assert.AreEqual(50000f, Height, 1f);
        });

        [UnityTest]
        public IEnumerator InsertRemoveReplace_UpdateInPlace_KeepScrollPosition() => UniTask.ToCoroutine(async () =>
        {
            var list = Range(1000);
            binding = view.Bind(list);
            await Frames();
            view.ScrollTo(500);
            await Frames();
            var y = content.anchoredPosition.y;
            var ids = AllItems().Select(i => i.GetInstanceID()).OrderBy(i => i).ToArray();

            list.Insert(10, -1);
            await Frames();
            list.RemoveAt(20);
            await Frames();
            list[500] = 9999;
            await Frames();

            Assert.Less(Mathf.Abs(content.anchoredPosition.y - y), 0.5f, "scroll position kept");
            CollectionAssert.AreEqual(ids, AllItems().Select(i => i.GetInstanceID()).OrderBy(i => i).ToArray(), "no re-instantiation");
            Assert.AreEqual(50000f, Height, 1f);
            Assert.IsTrue(ActiveItems().Any(v => v.Value == 9999), "replaced item refreshed in place");
            foreach (var item in ActiveItems())
                Assert.AreEqual(list[item.GetComponent<ListItem>().GetDataIndex()], item.Value, "active item shows list[dataIndex]");
        });

        [UnityTest]
        public IEnumerator AddAndClear_MapToInsertAndClearData() => UniTask.ToCoroutine(async () =>
        {
            var list = Range(1000);
            binding = view.Bind(list);
            await Frames();
            var before = Height;

            list.Add(1000);
            await Frames();
            Assert.AreEqual(before + 50f, Height, 1f);

            list.Clear();
            await Frames();
            Assert.AreEqual(0f, Height, 1f);
            Assert.AreEqual(0, ActiveItems().Length, "no active items after Clear");
        });

        [UnityTest]
        public IEnumerator ItemClick_EmitsIndexAndItem() => UniTask.ToCoroutine(async () =>
        {
            binding = view.Bind(Range(1000));
            await Frames();
            var target = ActiveItems().Single(v => v.Value == 3);

            (int Index, int Item)? clicked = null;
            using (view.ItemClicked.Subscribe(e => clicked = e))
                target.GetComponent<Button>().onClick.Invoke();

            Assert.AreEqual((3, 3), clicked);
        });

        [UnityTest]
        public IEnumerator ScrollTo_ShowsTargetIndex() => UniTask.ToCoroutine(async () =>
        {
            binding = view.Bind(Range(1000));
            await Frames();
            Assert.IsFalse(ActiveItems().Any(v => v.Value == 700));

            view.ScrollTo(700);
            await Frames();

            Assert.IsTrue(ActiveItems().Any(v => v.Value == 700));
        });

        [UnityTest]
        public IEnumerator Rebind_ShowsOnlyNewListContent() => UniTask.ToCoroutine(async () =>
        {
            var old = Range(1000);
            view.Bind(old); // deliberately not disposed: Bind must dispose it
            await Frames();

            binding = view.Bind(new ReactiveList<int> { 10, 20, 30 });
            await Frames();
            AssertShowsOnly10_20_30();

            old.Add(5);
            old[0] = 77;
            old.Clear();
            await Frames();
            AssertShowsOnly10_20_30();
        });

        void AssertShowsOnly10_20_30()
        {
            CollectionAssert.AreEqual(new[] { 10, 20, 30 }, ActiveItems().Select(v => v.Value).OrderBy(v => v).ToArray());
            Assert.AreEqual(150f, Height, 1f);
        }
    }
}
