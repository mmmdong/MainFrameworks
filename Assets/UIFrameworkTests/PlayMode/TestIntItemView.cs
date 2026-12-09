using UnityEngine;

namespace UIFramework.Tests
{
    public sealed class TestIntItemView : MonoBehaviour, IListItemView<int>
    {
        public int Value = -1;
        public void Bind(int item) => Value = item;
    }
}
