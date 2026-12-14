using System.Collections;
using ClimbPole;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 第一人称穿戴动画（partial 实现）。
/// 点底部的绝缘手套 / 绝缘靴图片时，画面下方升起自己的手臂或双脚，
/// 护具从上方套到手上、靴子从下方套到脚上，套好后闪一下再收回去。
/// 全程用屏幕坐标，不往场景里加人。
/// </summary>
public partial class HighVoltageShockRescue
{
    RectTransform wearFxLayer;
    bool wearFxBusy;
    bool gloveQueued, bootQueued;

    // ------------------------------------------------------------------ 对外入口
    IEnumerator WearGlovesRoutine()
    {
        wearFxBusy = true;
        busy = true;
        SetPillAlpha(0f);
        yield return PlayGlovesFx();

        wearFxBusy = false;
        glovesOn = true;
        busy = false;
        SetPillAlpha(1f);
        RefreshAll();
        ShowToast("绝缘手套已戴好（高压用，使用前需充气检漏）", Good, 2.6f);

        if (bootQueued && !bootsOn)
        {
            bootQueued = false;
            WearBoots();
        }
        else
        {
            CheckWearDone();
        }
    }

    IEnumerator WearBootsRoutine()
    {
        wearFxBusy = true;
        busy = true;
        SetPillAlpha(0f);
        yield return PlayBootsFx();

        wearFxBusy = false;
        bootsOn = true;
        busy = false;
        SetPillAlpha(1f);
        RefreshAll();
        ShowToast("绝缘靴已穿好（高压用，鞋底无破损）", Good, 2.6f);

        if (gloveQueued && !glovesOn)
        {
            gloveQueued = false;
            WearGloves();
        }
        else
        {
            CheckWearDone();
        }
    }

    /// <summary>重置 / 切换场景时清掉播到一半的穿戴层。</summary>
    void ResetWearFx()
    {
        wearFxBusy = false;
        gloveQueued = bootQueued = false;
        if (wearFxLayer != null)
        {
            for (int i = wearFxLayer.childCount - 1; i >= 0; i--)
            {
                var child = wearFxLayer.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }
        SetPillAlpha(1f);
    }

    // ------------------------------------------------------------------ 戴手套
    class GloveArm
    {
        public RectTransform root;
        public RectTransform glove;
        public Image flash;
        public float baseX;
        public int side;
        public float gloveY;    // 手套下沿的 y
    }

    /// <summary>整只前臂用一张卡通图（工装袖 + 袖口 + 张开的手），手套再从上方套下来。</summary>
    GloveArm BuildGloveArm(Transform parent, Sprite armSprite, Sprite gloveSprite, int side)
    {
        var a = new GloveArm { side = side, baseX = side * 250f };
        a.root = UIKit.Node(parent, side < 0 ? "左手" : "右手");
        Place(a.root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(a.baseX, -520f), new Vector2(340f, 520f));
        a.root.localRotation = Quaternion.Euler(0f, 0f, side * 8f);

        const float armH = 460f;
        float armW = armSprite != null ? armH * armSprite.rect.width / armSprite.rect.height : 125f;
        var arm = Pic(a.root, "前臂", armSprite, Color.white);
        Place(arm.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            Vector2.zero, new Vector2(armW, armH));

        const float gloveH = 232f;
        float gloveW = gloveSprite != null ? gloveH * gloveSprite.rect.width / gloveSprite.rect.height : 114f;
        // 手套 RectTransform 的轴心在底边，gloveY 就是手套下沿的 y：图顶刚好盖住指尖
        a.gloveY = armH + 6f - gloveH;

        var glove = Pic(a.root, "手套", gloveSprite, Color.white);
        a.glove = glove.rectTransform;
        Place(a.glove, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, a.gloveY + 380f), new Vector2(gloveW, gloveH));
        a.glove.localScale = SideScale(1f, side);

        a.flash = Circle(a.root, "闪光", new Color(1f, 1f, 1f, 0f), 170);
        Place(a.flash.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, armH * 0.80f), new Vector2(170f, 170f));
        a.flash.rectTransform.localScale = Vector3.one * 0.55f;

        return a;
    }

    /// <summary>右手套左右镜像，两只手的拇指方向才对称。</summary>
    static Vector3 SideScale(float s, int side)
    {
        return new Vector3(side > 0 ? -s : s, s, 1f);
    }

    IEnumerator PlayGlovesFx()
    {
        var root = UIKit.Node(wearFxLayer, "第一人称戴手套");
        UIKit.Stretch(root, 0, 0, 0, 0);
        var group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        Sprite armSprite = SpriteFactory.Art("fp_arm");
        Sprite gloveSprite = SpriteFactory.Art("fp_glove");
        if (gloveSprite == null) gloveSprite = SpriteFactory.Art("insulated_glove_single");
        if (gloveSprite == null) gloveSprite = SpriteFactory.IconGloves();

        var arms = new[] { BuildGloveArm(root, armSprite, gloveSprite, -1), BuildGloveArm(root, armSprite, gloveSprite, 1) };

        // 1. 手臂升上来，手套同时从上方套下来
        float t = 0f;
        while (t < 0.62f)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(t / 0.12f);
            float rise = Anim.OutCubic(Mathf.Clamp01(t / 0.46f));
            float pull = Anim.OutCubic(Mathf.Clamp01((t - 0.14f) / 0.46f));

            for (int i = 0; i < arms.Length; i++)
            {
                var a = arms[i];
                a.root.anchoredPosition = new Vector2(a.baseX, Mathf.Lerp(-520f, -30f, rise));
                a.glove.anchoredPosition = new Vector2(0f, Mathf.Lerp(a.gloveY + 380f, a.gloveY, pull));
                a.glove.localRotation = Quaternion.Euler(0f, 0f, a.side * Mathf.Lerp(14f, 2f, pull));
                a.glove.localScale = SideScale(Mathf.Lerp(1.05f, 1f, pull), a.side);
            }
            yield return null;
        }

        for (int i = 0; i < arms.Length; i++)
        {
            var a = arms[i];
            a.root.anchoredPosition = new Vector2(a.baseX, -30f);
            a.glove.anchoredPosition = new Vector2(0f, a.gloveY);
            a.glove.localRotation = Quaternion.Euler(0f, 0f, a.side * 2f);
            a.glove.localScale = SideScale(1f, a.side);
        }

        // 2. 套到位的一下：白色闪光 + 手臂轻轻回弹
        float ft = 0f;
        while (ft < 0.28f)
        {
            ft += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(ft / 0.28f);
            float pop = 1f + 0.045f * Mathf.Sin(k * Mathf.PI);
            for (int i = 0; i < arms.Length; i++)
            {
                var a = arms[i];
                var c = a.flash.color;
                c.a = 0.9f * (1f - k);
                a.flash.color = c;
                float s = Mathf.Lerp(0.55f, 1.75f, k);
                a.flash.rectTransform.localScale = new Vector3(s, s, 1f);
                a.root.localScale = new Vector3(pop, pop, 1f);
            }
            yield return null;
        }

        // 3. 活动一下手腕，确认戴牢
        float wt = 0f;
        while (wt < 0.22f)
        {
            wt += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(wt / 0.22f);
            float swing = Mathf.Sin(k * Mathf.PI * 2f) * 2.4f;
            for (int i = 0; i < arms.Length; i++)
            {
                var a = arms[i];
                a.root.localScale = Vector3.one;
                a.glove.localRotation = Quaternion.Euler(0f, 0f, a.side * 2f + swing * a.side);
            }
            yield return null;
        }

        // 4. 手臂收回画面下方
        float lt = 0f;
        while (lt < 0.28f)
        {
            lt += Time.unscaledDeltaTime;
            float k = Anim.InCubic(Mathf.Clamp01(lt / 0.28f));
            group.alpha = 1f - k;
            for (int i = 0; i < arms.Length; i++)
            {
                var a = arms[i];
                a.root.anchoredPosition = new Vector2(a.baseX, Mathf.Lerp(-30f, -560f, k));
            }
            yield return null;
        }

        Destroy(root.gameObject);
    }

    // ------------------------------------------------------------------ 穿绝缘靴
    class FirstPersonFoot
    {
        public RectTransform root;
        public RectTransform boot;
        public Image flash;
        public float baseX;
        public int side;
        public float bootX;
        public float bootY;
    }

    /// <summary>裤腿 + 光脚用一张卡通图，绝缘靴从下方套上来。</summary>
    FirstPersonFoot BuildFoot(Transform parent, Sprite legSprite, Sprite bootSprite, int side)
    {
        var a = new FirstPersonFoot { side = side, baseX = side * 175f, bootX = side * 4f };
        a.root = UIKit.Node(parent, side < 0 ? "左脚" : "右脚");
        Place(a.root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(a.baseX, -480f), new Vector2(340f, 480f));
        a.root.localRotation = Quaternion.Euler(0f, 0f, side * 4f);

        const float legH = 420f;
        float legW = legSprite != null ? legH * legSprite.rect.width / legSprite.rect.height : 230f;
        var leg = Pic(a.root, "裤腿和光脚", legSprite, Color.white);
        Place(leg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 40f), new Vector2(legW, legH));
        if (side > 0) leg.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

        const float bootH = 290f;
        float bootW = bootSprite != null ? bootH * bootSprite.rect.width / bootSprite.rect.height : 187f;
        a.bootY = 48f;
        var boot = Pic(a.root, "绝缘靴", bootSprite, Color.white);
        a.boot = boot.rectTransform;
        Place(a.boot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(a.bootX, a.bootY - 360f), new Vector2(bootW, bootH));
        if (side > 0) a.boot.localScale = new Vector3(-1f, 1f, 1f);

        a.flash = Circle(a.root, "闪光", new Color(1f, 1f, 1f, 0f), 170);
        Place(a.flash.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 150f), new Vector2(170f, 170f));
        a.flash.rectTransform.localScale = Vector3.one * 0.55f;

        return a;
    }

    IEnumerator PlayBootsFx()
    {
        var root = UIKit.Node(wearFxLayer, "第一人称穿绝缘靴");
        UIKit.Stretch(root, 0, 0, 0, 0);
        var group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        Sprite legSprite = SpriteFactory.Art("fp_leg");
        Sprite bootSprite = SpriteFactory.Art("fp_boot");
        if (bootSprite == null) bootSprite = SpriteFactory.Art("insulated_boot_side");
        if (bootSprite == null) bootSprite = SpriteFactory.IconShoes();

        var feet = new[] { BuildFoot(root, legSprite, bootSprite, -1), BuildFoot(root, legSprite, bootSprite, 1) };

        // 1. 双腿和光脚先进入画面
        float t = 0f;
        while (t < 0.62f)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(t / 0.12f);
            float rise = Anim.OutCubic(Mathf.Clamp01(t / 0.42f));
            float pull = Mathf.Clamp01((t - 0.16f) / 0.46f);
            float bootK = Anim.OutBack(pull);

            for (int i = 0; i < feet.Length; i++)
            {
                var a = feet[i];
                a.root.anchoredPosition = new Vector2(a.baseX, Mathf.Lerp(-480f, -40f, rise));
                a.boot.anchoredPosition = new Vector2(a.bootX, a.bootY + Mathf.LerpUnclamped(-360f, 0f, bootK));
            }
            yield return null;
        }

        for (int i = 0; i < feet.Length; i++)
        {
            var a = feet[i];
            a.root.anchoredPosition = new Vector2(a.baseX, -40f);
            a.boot.anchoredPosition = new Vector2(a.bootX, a.bootY);
        }

        // 2. 蹬进去的一下：闪光 + 轻微回弹
        float ft = 0f;
        while (ft < 0.28f)
        {
            ft += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(ft / 0.28f);
            float pop = 1f + 0.035f * Mathf.Sin(k * Mathf.PI);
            for (int i = 0; i < feet.Length; i++)
            {
                var a = feet[i];
                var c = a.flash.color;
                c.a = 0.85f * (1f - k);
                a.flash.color = c;
                float s = Mathf.Lerp(0.55f, 1.7f, k);
                a.flash.rectTransform.localScale = new Vector3(s, s, 1f);
                a.root.localScale = new Vector3(pop, pop, 1f);
            }
            yield return null;
        }

        // 3. 踩实、收回
        float lt = 0f;
        while (lt < 0.3f)
        {
            lt += Time.unscaledDeltaTime;
            float k = Anim.InCubic(Mathf.Clamp01(lt / 0.3f));
            group.alpha = 1f - k;
            for (int i = 0; i < feet.Length; i++)
            {
                var a = feet[i];
                a.root.localScale = Vector3.one;
                a.root.anchoredPosition = new Vector2(a.baseX, Mathf.Lerp(-40f, -820f, k));
            }
            yield return null;
        }

        Destroy(root.gameObject);
    }
}

