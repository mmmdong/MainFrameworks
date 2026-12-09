using System;
using Gpm.Ui;
using NUnit.Framework;
using UIFramework.Samples;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using VContainer;

namespace UIFramework.Tests
{
    public static class PlayModeRig
    {
        public const string SampleRegistryPath = "Assets/UIFramework/Samples/InventoryViewRegistry.asset";

        public static ViewRegistry LoadSampleRegistry()
        {
#if UNITY_EDITOR
            var registry = UnityEditor.AssetDatabase.LoadAssetAtPath<ViewRegistry>(SampleRegistryPath);
            Assert.IsNotNull(registry, SampleRegistryPath + " is missing; rerun the US-07 snippets 01-05");
            return registry;
#else
            throw new NotSupportedException("The sample registry is loaded through the AssetDatabase (editor only).");
#endif
        }

        /// <summary>Overlay canvas with full-stretch Screens and Popups layers.</summary>
        public static (GameObject Root, UILayers Layers) CreateLayers()
        {
            var root = new GameObject("RigLayers", typeof(Canvas));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var screens = Stretch(new GameObject("Screens", typeof(RectTransform)), root.transform);
            var popups = Stretch(new GameObject("Popups", typeof(RectTransform)), root.transform);
            return (root, new UILayers(screens, popups));
        }

        /// <summary>The sample's root registrations (registry loader, Navigator, model, the four views) without the LifetimeScope.</summary>
        public static IObjectResolver BuildContainer(ViewRegistry registry, UILayers layers, Action<IContainerBuilder> extra = null)
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(registry);
            builder.Register<IViewLoader, RegistryViewLoader>(Lifetime.Singleton);
            builder.RegisterInstance(layers);
            builder.Register<Navigator>(Lifetime.Singleton);
            builder.Register<InventoryModel>(Lifetime.Singleton);
            builder.RegisterView<IHomeScreenView, HomeScreenPresenter>();
            builder.RegisterView<IInventoryScreenView, InventoryScreenPresenter>();
            builder.RegisterView<IItemDetailPopupView, ItemDetailPopupPresenter>();
            builder.RegisterView<IConfirmPopupView, ConfirmPopupPresenter>();
            extra?.Invoke(builder);
            return builder.Build();
        }

        public static T Find<T>(string name) where T : Component
        {
            var go = GameObject.Find(name);
            Assert.IsNotNull(go, "no active GameObject named " + name);
            return go.GetComponent<T>();
        }

        public static void Click(string name) => Find<Button>(name).onClick.Invoke();

        /// <summary>
        /// Overlay canvas with a 400x600 vertical ScrollRect + InfiniteScroll whose item template is 400x50
        /// (Image, Button, ListItem, TestIntItemView). Built inactive, configured, then activated so GPM's Awake sees it complete.
        /// </summary>
        public static (GameObject Canvas, InfiniteScroll Scroll, RectTransform Content) CreateScroll()
        {
            var canvas = new GameObject("ScrollRigCanvas", typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var root = new GameObject("ScrollRoot", typeof(RectTransform), typeof(ScrollRect));
            root.SetActive(false);
            root.transform.SetParent(canvas.transform, false);
            ((RectTransform)root.transform).sizeDelta = new Vector2(400, 600);

            var viewport = Stretch(new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)), root.transform);
            var content = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            content.SetParent(viewport, false);

            var scrollRect = root.GetComponent<ScrollRect>();
            scrollRect.viewport = viewport;
            scrollRect.content = content;
            scrollRect.vertical = true;
            scrollRect.horizontal = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            var template = new GameObject("ItemTemplate", typeof(RectTransform), typeof(Image), typeof(Button), typeof(ListItem), typeof(TestIntItemView));
            template.SetActive(false);
            template.transform.SetParent(root.transform, false);
            ((RectTransform)template.transform).sizeDelta = new Vector2(400, 50);

            var scroll = root.AddComponent<InfiniteScroll>();
            scroll.itemPrefab = template.GetComponent<ListItem>();
            root.SetActive(true);
            return (canvas, scroll, content);
        }

        static RectTransform Stretch(GameObject go, Transform parent)
        {
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }
    }

    /// <summary>
    /// A virtual keyboard whose events reach the game even when the Editor is unfocused.
    /// Dispose removes the device and restores both Input System settings.
    /// </summary>
    public sealed class InputOverride : IDisposable
    {
        readonly InputSettings.BackgroundBehavior background;
        readonly InputSettings.EditorInputBehaviorInPlayMode editorBehavior;
        readonly Keyboard keyboard;

        public InputOverride()
        {
            var settings = InputSystem.settings;
            background = settings.backgroundBehavior;
            editorBehavior = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
        }

        /// <summary>Press and release Escape (usage Cancel), processing each event immediately.</summary>
        public void PressEscape()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            InputSystem.Update();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
        }

        public void Dispose()
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior = background;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
        }
    }
}
