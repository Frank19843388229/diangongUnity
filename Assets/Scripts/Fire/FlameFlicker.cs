using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// 2D 火焰闪烁：按帧序列循环播放贴图，叠加轻微的缩放/透明度抖动，让静态火苗图"烧"起来。
/// 在原有帧动画 / 缩放 / 摆动的基础上，给火焰加一圈暖色光晕。
/// 由 <see cref="FireExtinguisherLevel"/> 在运行时创建，熄灭时整体淡出并隐藏（不销毁，便于下一轮复用）。
/// </summary>
[DisallowMultipleComponent]
public class FlameFlicker : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 12f;
    public float pulse = 0.05f;      // 缩放抖动幅度
    public float pulseSpeed = 7f;
    public float baseHeight = 1.2f;  // 目标世界高度（单位）

    /// <summary>火势：1 = 满火，0 = 熄灭。喷头对准火焰时持续下降，用来表现「一点一点压灭」。</summary>
    [Range(0f, 1f)] public float health = 1f;

    [Header("光晕")]
    public bool enableGlow = true;          // 火焰背后的一圈暖色光晕
    public Color glowColor = new Color(1f, 0.6f, 0.2f, 0.3f);  // 光晕颜色
    public float glowIntensity = 0.4f;      // 光晕强度

    SpriteRenderer sr;
    SpriteRenderer glowSr;                  // 光晕渲染器
    float t;
    float seed;
    bool dying;
    Coroutine dyingRoutine;
    GameObject glowObj;

    /// <summary>伴生小火苗：主火焰熄灭/复燃时联动（由 FireExtinguisherLevel 挂接）。</summary>
    readonly List<FlameFlicker> satellites = new List<FlameFlicker>();

    /// <summary>挂一个伴生小火苗。</summary>
    public void AddSatellite(FlameFlicker s)
    {
        if (s == null || s == this) return;
        if (!satellites.Contains(s)) satellites.Add(s);
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        seed = Random.Range(0f, 10f);
        ApplyHeight();

        if (enableGlow) CreateGlow();
    }

    void CreateGlow()
    {
        glowObj = new GameObject("火焰光晕");
        glowObj.transform.SetParent(transform, false);
        glowObj.transform.localPosition = new Vector3(0f, baseHeight * 0.3f, 0.1f);
        glowSr = glowObj.AddComponent<SpriteRenderer>();
        glowSr.sprite = CreateGlowSprite();
        glowSr.color = glowColor;
        glowSr.sortingOrder = sr.sortingOrder - 1;
        UpdateGlowSize();
    }

    Sprite CreateGlowSprite()
    {
        int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float r = size * 0.5f;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - r, dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                float a = Mathf.Clamp01(1f - d);
                a = Mathf.Pow(a, 2f);  // 更柔和的衰减
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    void UpdateGlowSize()
    {
        if (glowObj == null) return;
        float glowSize = baseHeight * 2.5f;
        glowObj.transform.localScale = new Vector3(glowSize, glowSize, 1f);
    }

    void ApplyHeight()
    {
        if (sr == null || sr.sprite == null) return;
        float h = sr.sprite.bounds.size.y;
        if (h <= 0.001f) return;
        float s = baseHeight / h;
        transform.localScale = new Vector3(s, s, 1f);
        UpdateGlowSize();
    }

    public void SetFrames(Sprite[] f, float height)
    {
        frames = f;
        baseHeight = height;
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (frames != null && frames.Length > 0 && sr != null) sr.sprite = frames[0];
        ApplyHeight();
    }

    public void SetSorting(int order)
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.sortingOrder = order;
        if (glowSr != null) glowSr.sortingOrder = order - 1;
    }

    /// <summary>设置火势（1 = 满火，0 = 熄灭）：火苗变矮、变暗、光晕变弱。</summary>
    public void SetHealth(float v)
    {
        health = Mathf.Clamp01(v);
        if (sr == null) sr = GetComponent<SpriteRenderer>();
    }

    /// <summary>熄灭：0.55 秒内缩小淡出，然后隐藏自己（保留对象，下一轮可复用）。</summary>
    public void Extinguish()
    {
        for (int i = 0; i < satellites.Count; i++)
            if (satellites[i] != null) satellites[i].Extinguish();
        if (dying) return;
        if (dyingRoutine != null) StopCoroutine(dyingRoutine);
        dyingRoutine = StartCoroutine(Die());
    }

    System.Collections.IEnumerator Die()
    {
        dying = true;
        float d = 0.55f, e = 0f;
        Vector3 s0 = transform.localScale;
        Color glowC0 = glowSr != null ? glowSr.color : Color.clear;

        while (e < d)
        {
            e += Time.deltaTime;
            float k = Mathf.Clamp01(e / d);
            transform.localScale = s0 * (1f - 0.45f * k);
            if (sr != null) sr.color = new Color(1f, 1f, 1f, 1f - k);
            if (glowSr != null) glowSr.color = new Color(glowC0.r, glowC0.g, glowC0.b, glowC0.a * (1f - k));
            yield return null;
        }
        dying = false;
        dyingRoutine = null;
        gameObject.SetActive(false);
        if (glowObj != null) glowObj.SetActive(false);
    }

    /// <summary>重新点着（切回本轮的火焰时调用）。</summary>
    public void Relight()
    {
        if (dyingRoutine != null) { StopCoroutine(dyingRoutine); dyingRoutine = null; }
        dying = false;
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = Color.white;
        health = 1f;
        t = 0f;
        ApplyHeight();
        gameObject.SetActive(true);
        if (glowObj != null)
        {
            glowObj.SetActive(true);
            if (glowSr != null) glowSr.color = glowColor;
        }
        for (int i = 0; i < satellites.Count; i++)
            if (satellites[i] != null) satellites[i].Relight();
    }

    void Update()
    {
        if (dying || frames == null || frames.Length == 0 || sr == null) return;

        t += Time.deltaTime;
        int idx = Mathf.FloorToInt(t * fps) % frames.Length;
        if (sr.sprite != frames[idx]) sr.sprite = frames[idx];

        float h = baseHeight;
        if (sr.sprite != null && sr.sprite.bounds.size.y > 0.001f)
            h = baseHeight / sr.sprite.bounds.size.y;

        // 更复杂的缩放脉动
        float k = 1f + Mathf.Sin((t + seed) * pulseSpeed) * pulse;
        float k2 = 1f + Mathf.Sin((t + seed) * pulseSpeed * 1.3f) * pulse * 0.5f;
        float hs = Mathf.Lerp(0.18f, 1f, health);   // 火势越小，火苗越矮
        transform.localScale = new Vector3(h * k * k2 * hs, h * (1f + (k - 1f) * 0.6f) * hs, 1f);

        // 更自然的摆动
        float sway = Mathf.Sin((t + seed) * 2.1f) * 1.6f + Mathf.Sin((t + seed) * 3.7f) * 0.8f;
        transform.localRotation = Quaternion.Euler(0f, 0f, sway);

        // 透明度闪烁
        float a = (0.86f + Mathf.Sin((t + seed) * 5.3f) * 0.14f) * Mathf.Lerp(0.35f, 1f, health);
        sr.color = new Color(1f, 1f, 1f, a);

        // 更新光晕
        if (glowSr != null && enableGlow)
        {
            float glowPulse = 1f + Mathf.Sin((t + seed) * 4.2f) * 0.15f;
            float glowAlpha = glowIntensity * (0.8f + Mathf.Sin((t + seed) * 6.1f) * 0.2f) * Mathf.Lerp(0.25f, 1f, health);
            glowSr.color = new Color(glowColor.r, glowColor.g, glowColor.b, glowAlpha);
            float gs = baseHeight * 2.5f * glowPulse * Mathf.Lerp(0.4f, 1f, health);
            glowObj.transform.localScale = new Vector3(gs, gs, 1f);
        }
    }
}
