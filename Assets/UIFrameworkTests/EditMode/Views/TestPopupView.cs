using R3;
using UnityEngine;

namespace UIFramework.Tests
{
    public interface ITestPopupView : IPopupView { Observable<int> Submitted { get; } }

    // Lives in a non-editor assembly: Unity refuses AddComponent for MonoBehaviours from Editor-only assemblies.
    public sealed class TestPopupView : MonoBehaviour, ITestPopupView
    {
        readonly Subject<int> submitted = new Subject<int>();
        public Observable<int> Submitted => submitted;
        public void Submit(int value) => submitted.OnNext(value);
    }
}
