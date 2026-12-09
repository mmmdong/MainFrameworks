using R3;
using UIFramework.Samples;
using UnityEngine;

namespace UIFramework.Tests
{
    // Lives in a non-editor assembly: Unity refuses AddComponent for MonoBehaviours from Editor-only assemblies.
    public sealed class FakeConfirmPopupView : MonoBehaviour, IConfirmPopupView
    {
        readonly Subject<Unit> yes = new Subject<Unit>();
        readonly Subject<Unit> no = new Subject<Unit>();

        public string Message;
        public Observable<Unit> YesClicked => yes;
        public Observable<Unit> NoClicked => no;
        public void SetMessage(string message) => Message = message;
        public void ClickYes() => yes.OnNext(Unit.Default);
    }
}
