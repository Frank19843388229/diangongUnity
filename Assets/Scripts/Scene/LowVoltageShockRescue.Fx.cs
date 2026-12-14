using System.Collections;
using ClimbPole;
using Diangong.Hands;
using UnityEngine;
using UnityEngine.UI;

/// <summary>低压关卡的第一人称操作动画：拖棒时的手、手机滑入滑出。</summary>
public partial class LowVoltageShockRescue
{
    GameObject grabHand;                 // AI 骨骼手实例（世界层，跟木棒走）
    HandPosePlayer grabHandPose;
    SpriteRenderer[] grabHandSprites;
    Coroutine grabHandRoutine;
    Coroutine phoneSlideRoutine;

    // 手相对木棒尾端的摆放（世界单位）。木棒 sprite 枢轴在左下端，
    // transform.position 即握持端，木棒沿 local +x 指向勾衣角的一端。
    const float HandScaleMul = 3.1f;     // prefab 整手高约 0.45 → 放大到约 1.4
    const float HandBack = 0.10f;        // 沿木棒向外退，让掌根压在棒尾
    const float HandDown = 0.20f;        // 手腕下沉，掌心贴住棒
    const float HandTilt = 78f;          // 手指指向木棒并略扣住

    // ------------------------------------------------------------------ 拖棒的手（AI 骨骼手）
    void BuildGrabHand()
    {
        if (grabHand != null) return;
        var prefab = Resources.Load<GameObject>("Hand/Hand_Rig");
        if (prefab == null)
        {
            Debug.LogWarning("[低压触电] 未找到 Resources/Hand/Hand_Rig.prefab，握棒手不可用");
            return;
        }

        grabHand = Instantiate(prefab);
        grabHand.name = "第一人称握棒手(AI骨骼)";
        grabHandPose = grabHand.GetComponent<HandPosePlayer>();
        grabHandSprites = grabHand.GetComponentsInChildren<SpriteRenderer>(true);
        // 手指盖在棒尾之上（木棒拖动时 sortingOrder=40）；创建时设一次，全程有效
        if (grabHandSprites != null)
            for (int i = 0; i < grabHandSprites.Length; i++)
                if (grabHandSprites[i] != null) grabHandSprites[i].sortingOrder = 50 + i;
        grabHand.transform.localScale = prefab.transform.localScale * HandScaleMul;
        grabHand.SetActive(false);
    }

    /// <summary>握棒手的目标位姿：棒尾稍下方，随手倾斜；同时给出 Z 角。</summary>
    Vector3 GrabHandTarget(out float zAngle)
    {
        if (stick == null)
        {
            zAngle = 0f;
            return Vector3.zero;
        }
        Vector3 tail = stick.position;
        Vector3 along = stick.right;                 // 木棒 local +x = 指向伤者那端
        Vector3 p = tail - along * HandBack + Vector3.down * HandDown;
        p.z = tail.z - 0.03f;                        // 略靠镜头，盖住棒尾
        zAngle = stick.eulerAngles.z - HandTilt;
        return p;
    }

    void ShowGrabHand(bool on)
    {
        BuildGrabHand();
        if (grabHand == null) return;
        if (grabHandRoutine != null) { StopCoroutine(grabHandRoutine); grabHandRoutine = null; }
        if (on) grabHandRoutine = StartCoroutine(GrabHandIn());
        else grabHand.SetActive(false);
    }

    IEnumerator GrabHandIn()
    {
        var go = grabHand;
        go.SetActive(true);
        // 实例化时可能是非激活态，Awake 未跑；显式补建关节缓存
        if (grabHandPose != null) grabHandPose.EnsureReady();
        float z;
        Vector3 from = GrabHandTarget(out z) + Vector3.down * 1.6f;
        go.transform.position = from;
        go.transform.rotation = Quaternion.Euler(0f, 0f, z);
        if (grabHandPose != null) grabHandPose.SetGrip01(0f);   // 张开进入

        float t = 0f;
        while (t < 0.16f)
        {
            t += Time.unscaledDeltaTime;
            float k = Anim.OutCubic(Mathf.Clamp01(t / 0.16f));
            // 每帧重算木棒位置：木棒可能在入场动画期间被拖动
            Vector3 target = GrabHandTarget(out z);
            go.transform.position = Vector3.Lerp(from, target, k);
            go.transform.rotation = Quaternion.Euler(0f, 0f, z);
            if (grabHandPose != null) grabHandPose.SetGrip01(k);
            yield return null;
        }
        go.transform.position = GrabHandTarget(out z);
        go.transform.rotation = Quaternion.Euler(0f, 0f, z);
        if (grabHandPose != null) grabHandPose.SetGrip01(1f);    // 握紧棒尾
        grabHandRoutine = null;
    }

    void UpdateGrabHand()
    {
        if (grabHand == null || !grabHand.gameObject.activeSelf) return;
        if (!stickDragging) { ShowGrabHand(false); return; }
        if (grabHandRoutine != null) return;             // 入场动画自行推进

        float z;
        grabHand.transform.position = GrabHandTarget(out z);
        float shake = hooked ? Mathf.Sin(Time.unscaledTime * 24f) * 2.4f : 0f;
        grabHand.transform.rotation = Quaternion.Euler(0f, 0f, z + shake);
        if (grabHandPose != null) grabHandPose.SetGrip01(1f);

        // 手指盖在棒尾之上（木棒拖动时 sortingOrder=40）
        if (grabHandSprites != null)
            for (int i = 0; i < grabHandSprites.Length; i++)
                if (grabHandSprites[i] != null) grabHandSprites[i].sortingOrder = 50 + i;
    }

    void ResetFx()
    {
        if (grabHandRoutine != null) { StopCoroutine(grabHandRoutine); grabHandRoutine = null; }
        if (grabHand != null) grabHand.SetActive(false);
        if (phoneSlideRoutine != null) { StopCoroutine(phoneSlideRoutine); phoneSlideRoutine = null; }
    }

    // ------------------------------------------------------------------ 手机滑入 / 滑出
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
                shell.localScale = Vector3.LerpUnclamped(Vector3.one * 0.92f, Vector3.one, show ? k : 1f - k);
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
