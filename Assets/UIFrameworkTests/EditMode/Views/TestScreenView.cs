using R3;
using UnityEngine;

namespace UIFramework.Tests
{
    public interface ITestScreenView : IScreenView { Observable<Unit> Clicked { get; } }

    // Lives in a non-editor assembly: Unity refuses AddComponent for MonoBehaviours from Editor-only assemblies.
    public sealed class TestScreenView : MonoBehaviour, ITestScreenView
    {
        readonly Subject<Unit> clicked = new Subject<Unit>();
        public Observable<Unit> Clicked => clicked;
        public void Click() => clicked.OnNext(Unit.Default);
    }
}
