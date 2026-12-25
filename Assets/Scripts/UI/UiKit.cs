using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace RaoCuu.Gameplay
{
    /// <summary>Hàm dùng chung để dựng giao diện bằng code: Canvas, EventSystem, chữ, nút, bố cục.</summary>
    public static class UiKit
    {
        public static Font ResolveFont(Font custom)
        {
            if (custom != null) return custom;

            var builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin == null) builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return builtin;
        }

        /// <summary>
        /// Đảm bảo scene có EventSystem dùng đúng module cho Input System. Gọi trong Start (không phải Awake)
        /// để EventSystem có sẵn trong scene kịp bật lên, tránh tạo thừa một cái.
        /// </summary>
        public static void EnsureEventSystem()
        {
            var eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                var go = new GameObject("EventSystem");
                eventSystem = go.AddComponent<EventSystem>();
            }

#if ENABLE_INPUT_SYSTEM
            var legacy = eventSystem.GetComponent<StandaloneInputModule>();
            if (legacy != null) Object.Destroy(legacy);

            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                var module = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
            }
#else
            if (eventSystem.GetComponent<BaseInputModule>() == null)
                eventSystem.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        public static Canvas NewCanvas(Transform parent, Vector2 referenceResolution, int sortingOrder)
        {
            var go = new GameObject("Canvas");
            go.transform.SetParent(parent, false);

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform NewRect(string objectName, Transform parent)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Stretch(RectTransform rect, Vector2 offsetMin = default, Vector2 offsetMax = default)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        /// <summary>Đặt kích thước ưu tiên cho layout group (LayoutElement).</summary>
        public static void Fixed(Component component, float width, float height)
        {
            var layout = component.GetComponent<LayoutElement>();
            if (layout == null) layout = component.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width;
            layout.preferredHeight = height;
        }

        public static Image NewImage(string objectName, Transform parent, Color color)
        {
            var rect = NewRect(objectName, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        public static Text NewText(Font font, Transform parent, string objectName, string content, int size,
                                   Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var rect = NewRect(objectName, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.supportRichText = true;
            text.raycastTarget = false; // chữ không chặn thao tác bấm
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public static Button NewButton(Font font, Transform parent, string objectName, string label,
                                       UnityAction onClick, Color color, float width, float height, int fontSize)
        {
            var image = NewImage(objectName, parent, color);
            Fixed(image, width, height);

            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            var text = NewText(font, image.transform, "Label", label, fontSize, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        /// <summary>Cột dọc căn giữa, trải kín cha. Các con nên có LayoutElement (xem <see cref="Fixed"/>).</summary>
        public static RectTransform NewColumn(Transform parent, float spacing)
        {
            var rect = NewRect("Column", parent);
            Stretch(rect);

            var column = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            column.childAlignment = TextAnchor.MiddleCenter;
            column.spacing = spacing;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = false;
            column.childForceExpandHeight = false;
            return rect;
        }

        /// <summary>Co khung vào vùng an toàn của màn hình (tai thỏ, góc bo tròn).</summary>
        public static void ApplySafeArea(RectTransform rect)
        {
            if (rect == null || Screen.width <= 0 || Screen.height <= 0) return;

            Rect safe = Screen.safeArea;
            Vector2 min = safe.position;
            Vector2 max = safe.position + safe.size;
            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;

            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
