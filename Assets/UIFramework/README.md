# UIFramework

Passive View MVP UI framework for Unity: VContainer-built presenters, R3 view streams, a UniTask navigator (screen stack + modal popup stack with awaitable results) and a `ReactiveList<T>` binding for GPM InfiniteScroll.

- **Version:** 0.1.0
- **Unity:** 6000.3.29f1

## Required packages

| Package | Version | Source |
|---|---|---|
| `com.cysharp.r3` | 1.3.1 | git `https://github.com/Cysharp/R3.git?path=src/R3.Unity/Assets/R3.Unity#1.3.1` |
| `R3` | 1.3.1 | NuGet via NuGetForUnity |
| `Microsoft.Bcl.AsyncInterfaces` | 6.0.0 | NuGet via NuGetForUnity (R3 dependency) |
| `Microsoft.Bcl.TimeProvider` | 8.0.0 | NuGet via NuGetForUnity (R3 dependency) |
| `System.ComponentModel.Annotations` | 5.0.0 | NuGet via NuGetForUnity (R3 dependency) |
| `System.Runtime.CompilerServices.Unsafe` | 6.0.0 | NuGet via NuGetForUnity (R3 dependency) |
| `System.Threading.Channels` | 8.0.0 | NuGet via NuGetForUnity (R3 dependency) |
| `com.cysharp.unitask` | 2.5.11 | git `https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11` |
| `jp.hadashikick.vcontainer` | 1.19.0 | git `https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.19.0` |
| GPM UI | 2.11.0 | NHN GPM, at `Assets/GPM` (asmdef `gpm_ui`) |
| GPM Common | 2.4.0 | NHN GPM, at `Assets/GPM` |
| GPM CacheStorage | 1.4.0 | NHN GPM, at `Assets/GPM` |
| `com.unity.inputsystem` | 1.20.1 | Unity registry |
| `com.unity.ugui` | 2.0.0 | Unity registry |

## Assemblies

| Assembly | Folder | References | Notes |
|---|---|---|---|
| `UIFramework` | `Runtime/` | `UniTask`, `VContainer`, `Unity.InputSystem`, R3 DLLs | Core: contracts, `Navigator`, `ViewRegistry`, `RegistryViewLoader`, `BackInput`, `ReactiveList<T>`. No GPM. |
| `UIFramework.InfiniteScroll` | `InfiniteScroll/` | `UIFramework`, `gpm_ui`, `UnityEngine.UI`, R3 DLLs | `ListView<T>`, `IListItemView<T>`, `ListItem`. The only assembly that references GPM. |
| `UIFramework.Samples` | `Samples/` | `UIFramework`, `UIFramework.InfiniteScroll`, `R3.Unity`, `UniTask`, `VContainer`, `Unity.InputSystem`, `UnityEngine.UI`, R3 DLLs | Inventory demo. Not auto-referenced. |

## Quick start

1. Install the packages above, then import `UIFramework.unitypackage`.
2. Open `Samples/InventoryDemo.unity` and press Play: Home → Inventory (1000 items, Add/Remove) → item detail popup (pooled) → Delete asks a confirm popup. Escape goes back at every step.
3. For your own UI:
   - Declare a view interface (`IScreenView` or `IPopupView`) that exposes input as R3 `Observable<T>` plus display methods, and implement it on a MonoBehaviour on the prefab root.
   - Write a plain C# `Presenter`. Its constructor receives the view, services and, for popups, the argument and a `PopupResult<TResult>`.
   - Create a registry (**Create > UIFramework > View Registry**) and add the prefab. Tick `pooled` and set `maxSize` to reuse instances.
   - Register everything in your `LifetimeScope`:

```csharp
protected override void Configure(IContainerBuilder builder)
{
    builder.RegisterInstance(registry);
    builder.Register<IViewLoader, RegistryViewLoader>(Lifetime.Singleton);
    builder.RegisterInstance(new UILayers(screenLayer, popupLayer));
    builder.Register<Navigator>(Lifetime.Singleton);
    builder.RegisterEntryPoint<BackInput>().WithParameter(uiInput.cancel.action); // InputSystemUIInputModule UI/Cancel
    builder.RegisterView<IHomeScreenView, HomeScreenPresenter>();
    builder.RegisterView<IConfirmPopupView, ConfirmPopupPresenter>();
}
```

```csharp
await navigator.PushAsync<IHomeScreenView>();
bool ok = await navigator.ShowPopupAsync<IConfirmPopupView, string, bool>("Delete?");
await navigator.BackAsync(); // top popup first, then the top screen; no-op on the root screen
```

   - Lists: put `ListItem` and your `IListItemView<T>` on the item prefab root, then `new ListView<T>(scrollRect).Bind(reactiveList)`. `ItemClicked` emits `(Index, Item)`; `ScrollTo(index)` scrolls.

## Rules

- `Presenter.Initialize` must set every display field, because a pooled view keeps the previous open's state.
- `IListItemView<T>.Bind` must not rely on Awake/Start state; GPM binds a fresh clone before activating it.
- View components sit on the prefab root.
- `IViewLoader.LoadAsync` must complete or honour `ct`. **A loader that never completes disables Back** (the `pendingOpens` guard).
- Back yields `default(TResult)` for an open popup. Disposing the `Navigator` cancels popup awaiters (`OperationCanceledException`).
- `PopAsync` does not close popups above the popped screen. Use `BackAsync`, which closes popups first, or close the popups before popping.
- Call `RegisterView` in the same container scope that builds the `Navigator`. The `Navigator` captures its bindings when it is constructed, so a registration in a child scope is never seen.
- Android back = Escape = the Input System `UI/Cancel` action.
- `BindItems(ReactiveList<T>)` is the one Passive View exception: a model-owned list handed to the view for binding only.
- **`SetFilter` is unsupported on a ListView-managed `InfiniteScroll`**, because `ClearData` on Bind/Reset drops it.

## Notes

- **Input:** set **Player Settings › Active Input Handling** to *Input System Package* (or *Both*), and use an `EventSystem` with `InputSystemUIInputModule`.
- **VContainer:** its ScriptTemplateModifier overwrites a newly created `*LifetimeScope.cs` (one without a `.meta`) with its template. Copy or import with `.meta` files (importing the `.unitypackage` does), or enable `DisableScriptModifier` on the `VContainerSettings` asset.
- Unity MCP (MCP for Unity) was used as a development tool only. UIFramework has no MCP dependency.

## Changelog

- **0.1.0** – initial MVP.
