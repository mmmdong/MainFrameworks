using System.Collections.Generic;
using NUnit.Framework;
using R3;

namespace UIFramework.Tests
{
    public class ReactiveListTests
    {
        ReactiveList<string> list;
        List<ListChange<string>> events;

        [SetUp]
        public void SetUp()
        {
            list = new ReactiveList<string>();
            events = new List<ListChange<string>>();
            list.Changes.Subscribe(events.Add);
        }

        [TearDown]
        public void TearDown() => list.Dispose();

        static void AssertChange(ListChange<string> c, ListChangeKind kind, int index, string item)
        {
            Assert.AreEqual(kind, c.Kind);
            Assert.AreEqual(index, c.Index);
            Assert.AreEqual(item, c.Item);
        }

        [Test]
        public void Add_EmitsOneAdd_WithIndexAndItem()
        {
            list.Add("a");
            list.Add("b");
            Assert.AreEqual(2, events.Count);
            AssertChange(events[0], ListChangeKind.Add, 0, "a");
            AssertChange(events[1], ListChangeKind.Add, 1, "b");
            CollectionAssert.AreEqual(new[] { "a", "b" }, list);
        }

        [Test]
        public void Insert_EmitsOneInsert()
        {
            list.Add("a");
            list.Add("c");
            events.Clear();
            list.Insert(1, "b");
            Assert.AreEqual(1, events.Count);
            AssertChange(events[0], ListChangeKind.Insert, 1, "b");
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, list);
        }

        [Test]
        public void RemoveAt_And_RemoveItem_EachEmitOneRemove_WithRemovedItem()
        {
            list.Add("a");
            list.Add("b");
            list.Add("c");
            events.Clear();

            list.RemoveAt(1);
            Assert.AreEqual(1, events.Count);
            AssertChange(events[0], ListChangeKind.Remove, 1, "b");

            Assert.IsTrue(list.Remove("c"));
            Assert.AreEqual(2, events.Count);
            AssertChange(events[1], ListChangeKind.Remove, 1, "c");

            Assert.IsFalse(list.Remove("missing"));
            Assert.AreEqual(2, events.Count);
            CollectionAssert.AreEqual(new[] { "a" }, list);
        }

        [Test]
        public void IndexerSet_EmitsOneReplace()
        {
            list.Add("a");
            list.Add("b");
            events.Clear();
            list[1] = "x";
            Assert.AreEqual(1, events.Count);
            AssertChange(events[0], ListChangeKind.Replace, 1, "x");
            Assert.AreEqual("x", list[1]);
            Assert.AreEqual(2, list.Count);
        }

        [Test]
        public void Clear_EmitsOneReset()
        {
            list.Add("a");
            list.Add("b");
            events.Clear();
            list.Clear();
            Assert.AreEqual(1, events.Count);
            AssertChange(events[0], ListChangeKind.Reset, -1, null);
            Assert.AreEqual(0, list.Count);

            list.Clear();
            Assert.AreEqual(2, events.Count, "Clear on an empty list still emits one Reset");
            AssertChange(events[1], ListChangeKind.Reset, -1, null);
        }
    }
}
