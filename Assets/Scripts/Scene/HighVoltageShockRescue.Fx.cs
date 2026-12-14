using System.Collections;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>高压关卡的第一人称操作动画（partial 实现）：
/// 握绝缘杆的手、胸外按压手势、手机滑入滑出。</summary>
public partial class HighVoltageShockRescue
{
    RectTransform rodHand;
    SpriteRenderer cprHandsSr;
    Vector3 cprHandsHome;
    Coroutine rodHandRoutine;
    Coroutine phoneSlideRoutine;

    // ------------------------------------------------------------------ 握杆的手
    void BuildRodHand()
    {
        if (rodHand != null) return;
        var root = UIKit.Node(wearFxLayer, "第一人称握杆手");
        rodHand = root;
        Place(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 360f));

        Sprite glove = SpriteFactory.Art("grip_glove");
        const float h = 340f;
        float w = glove != null ? h * glove.rect.width / glove.rect.height : 145f;
        var hand = Pic(root, "握杆的手", glove, Color.white);
        // 拳头中心大约在图的 30% 高度处，整张图往下挪，拳头才正好压在杆上
        Place(hand.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -h * 0.2f), new Vector2(w, h));

        root.gameObject.SetActive(false);
    }

    void ShowRodHand(bool on)
    {
        BuildRodHand();
        if (rodHand == null) return;
        if (rodHandRoutine != null) { StopCoroutine(rodHandRoutine); rodHandRoutine = null; }
        if (on) rodHandRoutine = StartCoroutine(RodHandIn());
        else rodHand.gameObject.SetActive(false);
    }

    /// <summary>手从画面下方快速伸上来握住杆子。</summary>
    IEnumerator RodHandIn()
    {
        var rt = rodHand;
        rt.gameObject.SetActive(true);
        Vector2 local = RodGripScreenLocal();
        Vector2 from = new Vector2(local.x, local.y - 240f);
        rt.anchoredPosition = from;
        float t = 0f;
        while (t < 0.16f)
        {
            t += Time.unscaledDeltaTime;
            float k = Anim.OutCubic(Mathf.Clamp01(t / 0.16f));
            local = RodGripScreenLocal();
            rt.anchoredPosition = Vector2.Lerp(from, local, k);
            rt.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, k);
            yield return null;
        }
        rt.anchoredPosition = local;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.Euler(0f, 0f, RodAngle());
        rodHandRoutine = null;
    }

    /// <summary>手套握住的位置：跟随指针，并顺着绝缘杆的倾角转动手腕。</summary>
    Vector2 RodGripScreenLocal()
    {
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, PointerCompat.Screen, null, out local);
        return local;
    }

    float RodAngle()
    {
        return rod != null ? rod.eulerAngles.z : 0f;
    }

    // ------------------------------------------------------------------ 胸外按压手势
    void BuildCprHands()
    {
        Sprite gesture = Resources.Load<Sprite>("心肺复苏手势_抠图");
        if (gesture == null) return;

        var go = new GameObject("心肺复苏手势");
        go.transform.SetParent(transform, false);
        cprHandsSr = go.AddComponent<SpriteRenderer>();
        cprHandsSr.sprite = gesture;
        cprHandsSr.sortingOrder = 24;   // 伤者 6 < 导线 8~25 < 手势 24 < 绝缘杆 30
        go.transform.localScale = Vector3.one * 0.18f;
        go.SetActive(false);
    }

    Vector3 GetCprChestWorld()
    {
        if (victim == null || victimSr == null || victimSr.sprite == null)
            return victim != null ? victim.position : Vector3.zero;

        // 工人源图胸前中心约在像素 (420, 950)，换算到本地坐标后再跟随伤者的躺姿
        const float chestPixelX = 420f;
        const float chestPixelY = 950f;
        Sprite body = victimSr.sprite;
        Vector3 localChest = new Vector3(
            (chestPixelX - body.pivot.x) / body.pixelsPerUnit,
            (body.pivot.y - chestPixelY) / body.pixelsPerUnit,
            0f);
        return victim.TransformPoint(localChest);
    }

    void SyncCprHands()
    {
        if (cprHandsSr == null || cprHandsSr.sprite == null || victim == null) return;
        Vector3 chest = GetCprChestWorld();

        Sprite gesture = cprHandsSr.sprite;
        const float contactYRatio = 0.82f;
        Vector2 contactPixel = new Vector2(gesture.pivot.x, gesture.rect.size.y * contactYRatio);
        Vector3 contactOffset = new Vector3(
            (contactPixel.x - gesture.pivot.x) / gesture.pixelsPerUnit * cprHandsSr.transform.lossyScale.x,
            (gesture.pivot.y - contactPixel.y) / gesture.pixelsPerUnit * cprHandsSr.transform.lossyScale.y,
            0f);

        cprHandsHome = chest - contactOffset;
        cprHandsHome.z = victim.position.z + 0.08f;
        cprHandsSr.transform.position = cprHandsHome;
    }

    /// <summary>按压一下：掌根下压 0.16 再弹回，和低压关一致。</summary>
    IEnumerator CprHandPressRoutine()
    {
        if (cprHandsSr == null || !cprHandsSr.gameObject.activeSelf) yield break;
        Vector3 home = cprHandsHome;
        float t = 0f;
        while (t < 0.09f)
        {
            t += Time.unscaledDeltaTime;
            cprHandsSr.transform.position = Vector3.Lerp(home,
                home + new Vector3(0f, -0.16f, 0f), Mathf.Clamp01(t / 0.09f));
            yield return null;
        }
        t = 0f;
        while (t < 0.15f)
        {
            t += Time.unscaledDeltaTime;
            cprHandsSr.transform.position = Vector3.Lerp(home + new Vector3(0f, -0.16f, 0f),
                home, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.15f)));
            yield return null;
        }
        cprHandsSr.transform.position = home;
    }

    // ------------------------------------------------------------------ 每帧刷新
    /// <summary>握杆的手跟随指针；心肺复苏阶段按步骤显示/隐藏按压手势。</summary>
    void UpdateFirstPersonFx()
    {
        if (rodHand != null && rodHand.gameObject.activeSelf)
        {
            if (!rodDragging)
            {
                ShowRodHand(false);
            }
            else
            {
                rodHand.anchoredPosition = RodGripScreenLocal() + new Vector2(6f, -10f);
                float wobble = hooked ? Mathf.Sin(Time.unscaledTime * 24f) * 2.4f : Mathf.Sin(Time.unscaledTime * 7f) * 1f;
                rodHand.localRotation = Quaternion.Euler(0f, 0f, RodAngle() + wobble);
            }
        }

        bool press = phase == Phase.Cpr && cpr.Current == CprSequence.Step.Compress;
        if (cprHandsSr != null)
        {
            if (press) SyncCprHands();
            if (cprHandsSr.gameObject.activeSelf != press) cprHandsSr.gameObject.SetActive(press);
        }
    }

    void ResetFirstPersonFx()
    {
        if (rodHandRoutine != null) { StopCoroutine(rodHandRoutine); rodHandRoutine = null; }
        if (rodHand != null) rodHand.gameObject.SetActive(false);
        if (cprHandsSr != null) cprHandsSr.gameObject.SetActive(false);
        if (phoneSlideRoutine != null) { StopCoroutine(phoneSlideRoutine); phoneSlideRoutine = null; }
    }

    // ------------------------------------------------------------------ 手机滑入 / 滑出
    /// <summary>手机弹窗：外壳从下方略微放大滑入，关闭时缩回淡出。</summary>
    void ShowPhoneModal(bool show)
    {
        if (phoneModal == null) return;
        if (phoneSlideRoutine != null) { StopCoroutine(phoneSlideRoutine); phoneSlideRoutine = null; }
        if (!phoneModal.gameObject.activeSelf)
        {
            phoneModal.gameObject.SetActive(true);
            var shell0 = phoneModal.Find("手机外壳") as RectTransform;
            if (shell0 != null)
            {
                shell0.localScale = Vector3.one * 0.92f;
                var g0 = shell0.GetComponent<CanvasGroup>();
                if (g0 == null) g0 = shell0.gameObject.AddComponent<CanvasGroup>();
                g0.alpha = 0f;
            }
        }
        phoneSlideRoutine = StartCoroutine(PhoneSlideRoutine(show));
    }

    IEnumerator PhoneSlideRoutine(bool show)
    {
        var shell = phoneModal.Find("手机外壳") as RectTransform;
        CanvasGroup group = null;
        if (shell != null)
        {
            group = shell.GetComponent<CanvasGroup>();
            if (group == null) group = shell.gameObject.AddComponent<CanvasGroup>();
        }

        float dur = show ? 0.18f : 0.13f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            k = show ? Anim.OutCubic(k) : Anim.InCubic(k);
            if (shell != null)
            {
                shell.localScale = Vector3.LerpUnclamped(Vector3.one * 0.92f, Vector3.one,
                    show ? k : 1f - k);
                if (group != null) group.alpha = show ? k : 1f - k;
            }
            yield return null;
        }

        if (show)
        {
            if (shell != null) shell.localScale = Vector3.one;
            if (group != null) group.alpha = 1f;
        }
        else
        {
            phoneModal.gameObject.SetActive(false);
        }
        phoneSlideRoutine = null;
    }
}
