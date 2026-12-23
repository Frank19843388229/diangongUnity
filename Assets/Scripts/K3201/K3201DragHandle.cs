using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace K3201Maintenance
{
    /// <summary>
    /// K3201 小游戏通用拖拽手柄：拖拽时在特效层生成半透明幽灵图标跟随指针，回调页面坐标（1920x1080 左上角坐标系）。
    /// </summary>
    public sealed class K3201DragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RectTransform fxLayer;
        public Sprite sprite;
        public float ghostW = 110f;
        public float ghostH = 110f;
        public Action onBegin;
        public Action<Vector2> onDrag;
        public Action<Vector2> onDrop;

        RectTransform ghost;
        Image ghostImg;

        static Vector2 ToPage(RectTransform layer, Vector2 screen)
        {
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, null, out lp);
            return new Vector2(lp.x + 960f, 540f - lp.y);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (fxLayer == null) return;
            var go = new GameObject("拖拽物", typeof(RectTransform));
            ghost = (RectTransform)go.transform;
            ghost.SetParent(fxLayer, false);
            ghost.anchorMin = ghost.anchorMax = new Vector2(0f, 1f);
            ghost.pivot = new Vector2(0.5f, 0.5f);
            ghost.sizeDelta = new Vector2(ghostW, ghostH);
            ghostImg = go.AddComponent<Image>();
            ghostImg.sprite = sprite;
            ghostImg.preserveAspect = true;
            ghostImg.raycastTarget = false;
            ghostImg.color = new Color(1f, 1f, 1f, 0.9f);
            ghost.SetAsLastSibling();
            Move(e.position);
            if (onBegin != null) onBegin();
        }

        public void OnDrag(PointerEventData e)
        {
            Move(e.position);
            if (onDrag != null && fxLayer != null) onDrag(ToPage(fxLayer, e.position));
        }

        public void OnEndDrag(PointerEventData e)
        {
            Vector2 p = fxLayer != null ? ToPage(fxLayer, e.position) : Vector2.zero;
            if (ghost != null)
            {
                ghost.gameObject.SetActive(false);
                Destroy(ghost.gameObject);
                ghost = null;
            }
            if (onDrop != null) onDrop(p);
        }

        void Move(Vector2 screen)
        {
            if (ghost == null || fxLayer == null) return;
            Vector2 p = ToPage(fxLayer, screen);
            ghost.anchoredPosition = new Vector2(p.x, -p.y);
        }
    }

    /// <summary>
    /// 通用点击区域：把点击位置换算成 1920x1080 页面坐标回调（用于柜内图扫描等）。
    /// </summary>
    public sealed class K3201ClickArea : MonoBehaviour, IPointerClickHandler
    {
        public RectTransform fxLayer;
        public Action<Vector2> onTap;

        public void OnPointerClick(PointerEventData e)
        {
            if (onTap == null || fxLayer == null) return;
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(fxLayer, e.position, null, out lp);
            onTap(new Vector2(lp.x + 960f, 540f - lp.y));
        }
    }
}
