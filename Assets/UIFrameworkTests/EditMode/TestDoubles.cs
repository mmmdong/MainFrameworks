using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UIFramework.Samples;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

namespace UIFramework.Tests
{
    /// <summary>Plain fake: records every SetItemCount call.</summary>
    public sealed class FakeHomeScreenView : IHomeScreenView
    {
        readonly Subject<Unit> openInventory = new Subject<Unit>();
        public readonly List<int> Counts = new List<int>();

        public Observable<Unit> OpenInventoryClicked => openInventory;
        public void SetItemCount(int count) => Counts.Add(count);
        public void ClickOpenInventory() => openInventory.OnNext(Unit.Default);
    }

    /// <summary>Plain fake: Add is driven by the test; records ScrollTo/PlayAddEffect calls.</summary>
    public sealed class FakeInventoryScreenView : IInventoryScreenView
    {
        readonly Subject<Unit> add = new Subject<Unit>();
        public readonly List<int> ScrolledTo = new List<int>();
        public int AddEffects;

        public Observable<Unit> AddClicked => add;
        public Observable<Unit> RemoveClicked => Observable.Never<Unit>();
        public Observable<(int Index, ItemData Item)> ItemClicked => Observable.Never<(int Index, ItemData Item)>();
        public IDisposable BindItems(ReactiveList<ItemData> items) => Disposable.Empty;
        public void ScrollTo(int index) => ScrolledTo.Add(index);
        public void PlayAddEffect() => AddEffects++;
        public void ClickAdd() => add.OnNext(Unit.Default);
    }

    public sealed class Counter
    {
        public int Constructed, Initialized, Clicks, Disposed;
        public Presenter Last;
    }

    public sealed class CountingScreenPresenter : Presenter
    {
        public ITestScreenView View { get; }
        public Counter Counter { get; }

        public CountingScreenPresenter(ITestScreenView view, Counter counter)
        {
            View = view;
            Counter = counter;
            counter.Constructed++;
            counter.Last = this;
        }

        public override void Initialize()
        {
            Counter.Initialized++;
            Disposables.Add(View.Clicked.Subscribe(_ => Counter.Clicks++));
        }

        public override void Dispose()
        {
            Counter.Disposed++;
            base.Dispose();
        }
    }

    public sealed class CountingPopupPresenter : Presenter
    {
        readonly ITestPopupView view;
        readonly PopupResult<int> result;
        readonly Counter counter;

        public CountingPopupPresenter(ITestPopupView view, PopupResult<int> result, Counter counter)
        {
            this.view = view;
            this.result = result;
            this.counter = counter;
            counter.Constructed++;
            counter.Last = this;
        }

        public override void Initialize()
        {
            counter.Initialized++;
            Disposables.Add(view.Submitted.Subscribe(v =>
            {
                counter.Clicks++;
                result.Complete(v);
            }));
        }

        public override void Dispose()
        {
            counter.Disposed++;
            base.Dispose();
        }
    }

    /// <summary>Creates a GameObject with the mapped MonoBehaviour; an unmapped view type never completes (until ct).</summary>
    public sealed class FakeViewLoader : IViewLoader
    {
        readonly Dictionary<Type, Type> map = new Dictionary<Type, Type>();
        public readonly List<Type> Requested = new List<Type>();
        public readonly List<GameObject> Created = new List<GameObject>();
        public readonly List<GameObject> Released = new List<GameObject>();
        public UniTaskCompletionSource Gate;
        public bool IgnoreCancellation;

        public FakeViewLoader Map<TView, TBehaviour>() where TBehaviour : MonoBehaviour
        {
            map[typeof(TView)] = typeof(TBehaviour);
            return this;
        }

        public async UniTask<GameObject> LoadAsync(Type viewType, Transform parent, CancellationToken ct)
        {
            Requested.Add(viewType);
            if (!map.TryGetValue(viewType, out var behaviour)) return await UniTask.Never<GameObject>(ct);
            if (Gate != null)
            {
                if (IgnoreCancellation) await Gate.Task;
                else await Gate.Task.AttachExternalCancellation(ct);
            }
            var go = new GameObject(viewType.Name, behaviour);
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling(); // so the Navigator's SetAsLastSibling is observable
            Created.Add(go);
            return go;
        }

        public void Release(Type viewType, GameObject instance)
        {
            Released.Add(instance);
            if (instance != null) Object.DestroyImmediate(instance);
        }

        /// <summary>Reference check; destroyed UnityEngine.Objects compare equal under ==/Equals.</summary>
        public bool WasReleased(GameObject go) => Released.Exists(r => ReferenceEquals(r, go));
    }

    /// <summary>Root container: fake loader, two layer GameObjects, Navigator, Counter, plus extras.</summary>
    public sealed class TestRig : IDisposable
    {
        public readonly FakeViewLoader Loader = new FakeViewLoader();
        public readonly Counter Counter = new Counter();
        public readonly GameObject Screens = new GameObject("Screens");
        public readonly GameObject Popups = new GameObject("Popups");
        public readonly IObjectResolver Container;

        public TestRig(Action<IContainerBuilder> extra = null)
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance<IViewLoader>(Loader);
            builder.RegisterInstance(new UILayers(Screens.transform, Popups.transform));
            builder.Register<Navigator>(Lifetime.Singleton);
            builder.RegisterInstance(Counter);
            extra?.Invoke(builder);
            Container = builder.Build();
        }

        public Navigator Navigator => Container.Resolve<Navigator>();

        public void Dispose()
        {
            Container.Dispose();
            Object.DestroyImmediate(Screens);
            Object.DestroyImmediate(Popups);
        }
    }
}
